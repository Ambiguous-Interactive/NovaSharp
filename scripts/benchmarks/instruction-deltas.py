#!/usr/bin/env python3
"""Compare deterministic callgrind instruction counts for saved NovaSharp scenario binaries.

Each scenario runs a saved binary (arm A baseline and arm B candidate) under
`scripts/benchmarks/count-instructions.py profile`, alternates the saved-arm runs,
strips timing keys from the scenario result JSON to verify identical outputs, and
compares the quiet instruction sum across the baseline runs. The report is written
to `artifacts/instruction-deltas.md` and can gate regressions above the measured
noise floor.

Example:

    python3 scripts/benchmarks/instruction-deltas.py \
        --arms artifacts/instruction-count/arms \
        --output artifacts/instruction-deltas.md --enforce
"""

from __future__ import annotations

import argparse
import importlib.util
import json
import math
import pathlib
import shutil
import statistics
import subprocess
import sys
from dataclasses import dataclass
from typing import Any, Mapping, Sequence

HERE = pathlib.Path(__file__).resolve().parent
COUNT_INSTRUCTIONS = HERE / "count-instructions.py"
AB_ARMS = HERE / "ab-arms.py"
PERFORMANCE_BUDGET = HERE / "performance-budget.py"
SCENARIOS = (
    "ExecIncr",
    "OneResultCall",
    "CoroutineResume",
    "TableGetSet",
    "TableIntFillIter",
    "EightQueens",
    "TowerOfHanoi",
    "NBody",
    "SpectralNorm",
    "FibonacciRecursive",
    "TableChurn",
    "ClrInterop",
)
DEFAULT_RUNS = 4
DEFAULT_CANDIDATE_RUNS = 1
DEFAULT_MAX_NOISE = 0.001
DEFAULT_MAX_REGRESSION = 0.005
TOP_METHOD_CHANGES = 5


def load_module(name: str, path: pathlib.Path) -> Any:
    spec = importlib.util.spec_from_file_location(name, path)
    if spec is None or spec.loader is None:
        raise RuntimeError(f"unable to load {path}")
    module = importlib.util.module_from_spec(spec)
    sys.modules[name] = module
    spec.loader.exec_module(module)
    return module


INSTRUCTIONS = load_module("novasharp_count_instructions", COUNT_INSTRUCTIONS)
AB = load_module("novasharp_ab_arms", AB_ARMS)
BUDGET = load_module("novasharp_performance_budget", PERFORMANCE_BUDGET)


DEFAULT_MAX_EXCLUDED_NOISE = 0.01
DEFAULT_MAX_TOTAL_SPREAD = 0.005
DEFAULT_MAX_NATIVE_SPREAD = 0.01
DEFAULT_NATIVE_NOISE = 0.005
DEFAULT_ALLOCATION_TOLERANCE_BYTES = 64


@dataclass(frozen=True)
class ScenarioOutcome:
    scenario: str
    baseline_counts: tuple[int, ...]
    candidate_counts: tuple[int, ...]
    baseline_mean: float
    baseline_median: float
    candidate_median: float
    candidate_total_median: float
    candidate_native_median: float
    delta: float
    total_delta: float
    total_high_delta: float
    native_delta: float
    baseline_spread: float
    baseline_total_spread: float
    native_baseline_spread: float
    allocation_checked: bool
    baseline_allocated: int | None
    candidate_allocated: int | None
    excluded_methods: tuple[str, ...]
    candidate_runs: tuple[dict[str, int], ...]
    null_spread: float
    excluded_noise: float
    noisy_methods: int
    total_methods: int
    outputs_equal: bool
    arms_outputs_consistent: bool
    baseline_digest: str
    candidate_digest: str
    top_changes: tuple[tuple[int, str], ...]


def strip_timing_and_digest(path: pathlib.Path) -> tuple[Any, str]:
    payload = json.loads(path.read_text(encoding="utf-8"))
    stripped = AB.strip_timing(payload)
    return stripped, AB.digest(stripped)


def read_allocated_bytes(path: pathlib.Path) -> int | None:
    payload = json.loads(path.read_text(encoding="utf-8"))
    value = payload.get("allocatedBytes")
    if isinstance(value, bool) or not isinstance(value, (int, float)):
        return None
    if not math.isfinite(value) or value < 0:
        return None
    return int(value)


def read_result_metadata(path: pathlib.Path) -> dict[str, Any]:
    payload = json.loads(path.read_text(encoding="utf-8"))
    return {
        "provenance": BUDGET.result_provenance(payload),
        "workloadHash": BUDGET.result_workload_hash(payload),
    }


def missing_budget_scenarios(
    budget: Mapping[str, Any], available_scenarios: Sequence[str]
) -> list[str]:
    accepted = set((budget.get("scenarios") or {}).keys())
    return sorted(accepted - set(available_scenarios))


def evaluate_scenario(
    scenario: str,
    baseline_counters: Sequence[Any],
    candidate_counters: Sequence[Any],
    baseline_digests: Sequence[str],
    candidate_digests: Sequence[str],
    baseline_native: Sequence[Any] | None = None,
    candidate_native: Sequence[Any] | None = None,
    baseline_allocated: Sequence[int | None] | None = None,
    candidate_allocated: Sequence[int | None] | None = None,
) -> ScenarioOutcome:
    if not baseline_counters or not candidate_counters:
        raise ValueError("both arms need at least one profile run")
    if baseline_native is None:
        baseline_native = [{} for _ in baseline_counters]
    if candidate_native is None:
        candidate_native = [{} for _ in candidate_counters]

    noisy = INSTRUCTIONS.noisy_methods(baseline_counters)
    baseline_sums = [INSTRUCTIONS.quiet_sum(counts, noisy) for counts in baseline_counters]
    candidate_sums = [INSTRUCTIONS.quiet_sum(counts, noisy) for counts in candidate_counters]
    baseline_mean = sum(baseline_sums) / len(baseline_sums)
    baseline_median = float(statistics.median(baseline_sums))
    candidate_median = float(statistics.median(candidate_sums))
    delta = (candidate_median - baseline_median) / baseline_median if baseline_median else 0.0
    baseline_spread = (
        (max(baseline_sums) - min(baseline_sums)) / baseline_mean if baseline_mean else 0.0
    )
    null_spread = INSTRUCTIONS.held_out_spread(baseline_counters)

    baseline_totals = [sum(counts.values()) for counts in baseline_counters]
    candidate_totals = [sum(counts.values()) for counts in candidate_counters]
    baseline_total_median = float(statistics.median(baseline_totals))
    candidate_total_median = float(statistics.median(candidate_totals))
    baseline_total_mean = sum(baseline_totals) / len(baseline_totals)
    baseline_total_max = max(baseline_totals)
    total_delta = (
        (candidate_total_median - baseline_total_median) / baseline_total_median
        if baseline_total_median
        else 0.0
    )
    total_high_delta = (
        (candidate_total_median - baseline_total_max) / baseline_total_max
        if baseline_total_max
        else 0.0
    )
    baseline_total_spread = (
        (baseline_total_max - min(baseline_totals)) / baseline_total_mean
        if baseline_total_mean
        else 0.0
    )
    baseline_native_totals = [sum(counts.values()) for counts in baseline_native]
    candidate_native_totals = [sum(counts.values()) for counts in candidate_native]
    baseline_native_median = float(statistics.median(baseline_native_totals))
    candidate_native_median = float(statistics.median(candidate_native_totals))
    baseline_native_mean = sum(baseline_native_totals) / len(baseline_native_totals)
    native_delta = (
        (candidate_native_median - baseline_native_median) / baseline_native_median
        if baseline_native_median
        else 0.0
    )
    native_baseline_spread = (
        (max(baseline_native_totals) - min(baseline_native_totals))
        / baseline_native_mean
        if baseline_native_mean
        else 0.0
    )
    # Only the part of an excluded method that moves between baseline runs is
    # measurement noise. Charging its whole instruction weight made a large,
    # stable method with a tiny stub-count jitter trip the refusal gate.
    noisy_ranges = 0
    for name in noisy:
        counts = [run.get(name, 0) for run in baseline_counters]
        noisy_ranges += max(counts) - min(counts)
    baseline_total_mean = sum(baseline_totals) / len(baseline_totals)
    excluded_noise = noisy_ranges / baseline_total_mean if baseline_total_mean else 0.0

    every_name: set[str] = set().union(*baseline_counters, *candidate_counters)
    mean_counts = {
        name: sum(counts.get(name, 0) for counts in baseline_counters)
        / len(baseline_counters)
        for name in every_name
    }
    candidate_mean = {
        name: sum(counts.get(name, 0) for counts in candidate_counters)
        / len(candidate_counters)
        for name in every_name
    }
    changes: list[tuple[int, str]] = []
    for name in every_name:
        if name in noisy:
            continue
        change = candidate_mean[name] - mean_counts[name]
        if change != 0:
            changes.append((int(round(change)), name))
    changes.sort(key=lambda item: (-abs(item[0]), item[1]))

    all_baseline_digests = set(baseline_digests)
    all_candidate_digests = set(candidate_digests)
    arms_outputs_consistent = (
        len(all_baseline_digests) == 1 and len(all_candidate_digests) == 1
    )
    outputs_equal = arms_outputs_consistent and all_baseline_digests == all_candidate_digests
    baseline_digest = baseline_digests[0] if baseline_digests else ""
    candidate_digest = candidate_digests[0] if candidate_digests else ""
    allocation_checked = baseline_allocated is not None or candidate_allocated is not None
    baseline_alloc_values = [value for value in (baseline_allocated or []) if value is not None]
    candidate_alloc_values = [
        value for value in (candidate_allocated or []) if value is not None
    ]
    baseline_alloc = (
        int(statistics.median(baseline_alloc_values)) if baseline_alloc_values else None
    )
    candidate_allocation_complete = (
        allocation_checked
        and candidate_allocated is not None
        and len(candidate_allocated) > 0
        and len(candidate_alloc_values) == len(candidate_allocated)
    )
    candidate_alloc = (
        int(statistics.median(candidate_alloc_values))
        if candidate_allocation_complete
        else None
    )

    return ScenarioOutcome(
        scenario=scenario,
        baseline_counts=tuple(baseline_sums),
        candidate_counts=tuple(candidate_sums),
        baseline_mean=baseline_mean,
        baseline_median=baseline_median,
        candidate_median=candidate_median,
        candidate_total_median=candidate_total_median,
        candidate_native_median=candidate_native_median,
        delta=delta,
        total_delta=total_delta,
        total_high_delta=total_high_delta,
        native_delta=native_delta,
        baseline_spread=baseline_spread,
        baseline_total_spread=baseline_total_spread,
        native_baseline_spread=native_baseline_spread,
        allocation_checked=allocation_checked,
        baseline_allocated=baseline_alloc,
        candidate_allocated=candidate_alloc,
        excluded_methods=tuple(sorted(noisy)),
        candidate_runs=tuple(dict(counts) for counts in candidate_counters),
        null_spread=null_spread,
        excluded_noise=excluded_noise,
        noisy_methods=len(noisy),
        total_methods=len(set().union(*baseline_counters)),
        outputs_equal=outputs_equal,
        arms_outputs_consistent=arms_outputs_consistent,
        baseline_digest=baseline_digest,
        candidate_digest=candidate_digest,
        top_changes=tuple(changes[:TOP_METHOD_CHANGES]),
    )


def gate_status(
    outcome: ScenarioOutcome,
    max_noise: float,
    max_regression: float,
    max_excluded_noise: float = DEFAULT_MAX_EXCLUDED_NOISE,
    max_total_spread: float = DEFAULT_MAX_TOTAL_SPREAD,
    max_native_spread: float = DEFAULT_MAX_NATIVE_SPREAD,
    native_noise: float = DEFAULT_NATIVE_NOISE,
    check_regression: bool = True,
    accept_regression: bool = False,
    allow_output_change: bool = False,
) -> tuple[str, str | None]:
    if not outcome.outputs_equal:
        if not allow_output_change or not check_regression:
            return "DIGEST-MISMATCH", "output digests differ between runs or arms"
        if not outcome.arms_outputs_consistent:
            return "DIGEST-MISMATCH", "output digests vary within an arm"
    if outcome.excluded_noise > max_excluded_noise:
        return (
            "NOISY",
            f"excluded noisy methods vary by {outcome.excluded_noise:.3%} of baseline instructions, over the {max_excluded_noise:.3%} material-noise limit",
        )
    if outcome.baseline_total_spread > max_total_spread:
        return (
            "NOISY",
            f"total instruction spread {outcome.baseline_total_spread:.4%} exceeds the {max_total_spread:.4%} regression-scale limit",
        )
    if outcome.native_baseline_spread > max_native_spread:
        return (
            "NOISY",
            f"native instruction spread {outcome.native_baseline_spread:.4%} exceeds {max_native_spread:.4%}",
        )
    if outcome.baseline_spread > max_noise or outcome.null_spread > max_noise:
        return (
            "NOISY",
            f"baseline spread {outcome.baseline_spread:.4%} or null spread {outcome.null_spread:.4%} exceeds {max_noise:.4%}",
        )
    native_allowance = max(outcome.native_baseline_spread, native_noise)
    if not check_regression:
        if not outcome.allocation_checked:
            allocation_stable = True
        elif outcome.baseline_allocated is None and outcome.candidate_allocated is None:
            allocation_stable = True
        elif outcome.candidate_allocated is None:
            allocation_stable = False
        elif outcome.baseline_allocated is None:
            allocation_stable = True
        else:
            allocation_stable = (
                abs(outcome.candidate_allocated - outcome.baseline_allocated)
                <= DEFAULT_ALLOCATION_TOLERANCE_BYTES
            )
        if (
            abs(outcome.delta) > max_noise
            or abs(outcome.total_delta) > max_noise + outcome.baseline_total_spread
            or abs(outcome.native_delta) > max_noise + native_allowance
            or not allocation_stable
        ):
            return (
                "NOISY",
                "null-arm candidate differs from baseline beyond the allowed stable measurement spread",
            )
        return "PASS", None
    if outcome.allocation_checked and outcome.candidate_allocated is None:
        return (
            "REGRESSION",
            "candidate allocation measurement is missing or invalid",
        )
    if accept_regression:
        return "PASS", None
    if outcome.delta > max_regression and outcome.total_delta > max_regression:
        return (
            "REGRESSION",
            f"candidate is {outcome.delta:.4%} above baseline, over the {max_regression:.4%} gate",
        )
    if outcome.total_high_delta > max_regression:
        return (
            "REGRESSION",
            f"total candidate delta {outcome.total_high_delta:.4%} exceeds the {max_regression:.4%} all-method gate above the baseline total maximum",
        )
    if outcome.total_delta > max_regression:
        return (
            "NOISY",
            f"total candidate delta {outcome.total_delta:.4%} exceeds {max_regression:.4%} against the baseline median, but baseline variation prevents a confident regression decision",
        )
    allocation_tolerance = max(
        DEFAULT_ALLOCATION_TOLERANCE_BYTES,
        int((outcome.baseline_allocated or 0) * 0.001),
    )
    if (
        outcome.baseline_allocated is not None
        and outcome.candidate_allocated is not None
        and outcome.candidate_allocated > outcome.baseline_allocated + allocation_tolerance
    ):
        return (
            "REGRESSION",
            f"candidate allocated {outcome.candidate_allocated:,} B versus {outcome.baseline_allocated:,} B baseline (allowed +{allocation_tolerance:,} B)",
        )
    native_gate = max_regression + native_allowance
    if outcome.native_delta > native_gate:
        return (
            "REGRESSION",
            f"native candidate delta {outcome.native_delta:.4%} exceeds the {native_gate:.4%} native gate",
        )
    if outcome.delta < -max_regression:
        return "IMPROVEMENT", None
    return "PASS", None


def format_report(
    outcomes: Sequence[ScenarioOutcome],
    arms: pathlib.Path,
    baseline_runs: int,
    candidate_runs: int,
    max_noise: float,
    max_regression: float,
    failures: Sequence[str],
    null_arm: bool = False,
    budget_statuses: dict[str, str] | None = None,
    accept_regression: bool = False,
    allow_output_change: bool = False,
) -> str:
    lines = [
        "# Instruction-count deltas",
        "",
        "Deterministic callgrind counts for the NovaSharp hot-path scenarios.",
        "Tiering, PGO, and optional JIT relocations are disabled; the JIT summary is",
        "checked for MinOpts fallback. Values are quiet sums of JIT method self",
        "instructions after dropping methods that vary across baseline runs. The",
        "total-delta gate compares the candidate total with the baseline total maximum plus",
        "the regression threshold; unresolved median deltas or excessive baseline range fail as noisy.",
        "A separate native-instruction gate covers code outside JIT attribution.",
        "",
        f"- Arms: `{arms}` (A baseline, B candidate)",
        f"- Runs per scenario: A={baseline_runs}, B={candidate_runs}",
        f"- Noise gate: {max_noise:.4%}; regression gate: {max_regression:.4%}",
    ]
    if null_arm:
        lines.append(
            "- Baseline mode: **null arm** (A is a copy of B; regression gates are report-only, stability gates still apply)"
        )
    if budget_statuses is not None:
        lines.append(
            "- Budget mode: accepted monotonic budgets are enforced; main may only tighten them"
        )
        lines.extend(
            [
                "",
                "| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Allocation delta | Baseline spread | Null-arm spread | Excluded noise | Outputs | Budget | Gate |",
                "| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- | --- |",
            ]
        )
    else:
        lines.extend(
            [
                "",
                "| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Allocation delta | Baseline spread | Null-arm spread | Excluded noise | Outputs | Gate |",
                "| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |",
            ]
        )
    statuses: list[tuple[ScenarioOutcome, str]] = []
    for outcome in outcomes:
        status, _ = gate_status(
            outcome,
            max_noise,
            max_regression,
            check_regression=not null_arm,
            accept_regression=accept_regression,
            allow_output_change=allow_output_change,
        )
        statuses.append((outcome, status))
        outputs = "equal" if outcome.outputs_equal else "DIFFER"
        if (
            outcome.baseline_allocated is None
            or outcome.candidate_allocated is None
        ):
            allocation_display = "n/a"
        else:
            allocation_delta = outcome.candidate_allocated - outcome.baseline_allocated
            allocation_display = f"{allocation_delta:+,} B"
        budget_cell = ""
        if budget_statuses is not None:
            budget_cell = f" {budget_statuses.get(outcome.scenario, 'n/a')} |"
        lines.append(
            f"| `{outcome.scenario}` | {outcome.baseline_median:,.0f} | "
            f"{outcome.candidate_median:,.0f} | {outcome.delta:+.3%} | "
            f"{outcome.total_delta:+.3%} | {outcome.native_delta:+.3%} | "
            f"{allocation_display} | "
            f"{outcome.baseline_spread:.4%} | {outcome.null_spread:.4%} | "
            f"{outcome.excluded_noise:.3%} | {outputs} |{budget_cell} **{status}** |"
        )
    for outcome, _ in statuses:
        if outcome.top_changes:
            lines.extend(["", f"## `{outcome.scenario}` largest quiet method changes", ""])
            for change, name in outcome.top_changes:
                lines.append(f"- {change:+,}  `{name}`")
    if failures:
        lines.extend(["", "## Gate failures", ""])
        lines.extend(f"- {failure}" for failure in failures)
    else:
        lines.extend(["", "All scenarios passed the instruction-count gates."])
    lines.append("")
    return "\n".join(lines)


def validate_run_counts(baseline_runs: int, candidate_runs: int) -> None:
    minimum = INSTRUCTIONS.QUIET_BASELINE_RUNS
    if baseline_runs < minimum:
        raise ValueError(
            f"--runs must be at least {minimum} so bimodal methods are filtered as noisy"
        )
    if candidate_runs < 1:
        raise ValueError("--candidate-runs must be at least 1")


def validate_scenarios(scenarios: Sequence[str]) -> list[str]:
    validated: list[str] = []
    for scenario in scenarios:
        if scenario not in SCENARIOS:
            raise ValueError(
                f"unknown scenario {scenario!r}; expected one of {', '.join(SCENARIOS)}"
            )
        if scenario not in validated:
            validated.append(scenario)
    if not validated:
        raise ValueError("at least one scenario is required")
    return validated


def paths_overlap(left: pathlib.Path, right: pathlib.Path) -> bool:
    return left == right or left in right.parents or right in left.parents


def validate_profile_paths(
    work_dir: pathlib.Path, scenarios: Sequence[str], arms: pathlib.Path
) -> None:
    arm_dirs = [(arms / "A").resolve(), (arms / "B").resolve()]
    for scenario in scenarios:
        scenario_dir = (work_dir / scenario).resolve()
        for arm_dir in arm_dirs:
            if paths_overlap(scenario_dir, arm_dir):
                raise ValueError(
                    f"scenario profile directory {scenario_dir} overlaps saved arm directory {arm_dir}"
                )


def build_run_order(baseline_runs: int, candidate_runs: int) -> list[tuple[str, int]]:
    result: list[tuple[str, int]] = []
    a_index = 0
    b_index = 0
    while a_index < baseline_runs or b_index < candidate_runs:
        if a_index < baseline_runs:
            a_index += 1
            result.append(("A", a_index))
        if b_index < candidate_runs:
            b_index += 1
            result.append(("B", b_index))
    return result


def arm_dll(arms: pathlib.Path, arm: str) -> pathlib.Path:
    dll = arms / arm / AB.BENCH_DLL
    if not dll.is_file():
        raise FileNotFoundError(f"missing saved scenario binary: {dll}")
    return dll


def precomputed_workload_hash(
    dll: pathlib.Path,
    scenario: str,
    iterations: int | None,
) -> str | None:
    """Ask a runner that supports it for the workload hash outside callgrind."""
    command = [
        "dotnet",
        str(dll.resolve()),
        "--scenario",
        scenario,
        "--print-workload-hash",
    ]
    if iterations is not None:
        command.extend(["--iterations", str(iterations)])
    completed = subprocess.run(command, capture_output=True, text=True, check=False)
    if completed.returncode != 0:
        return None
    value = completed.stdout.strip()
    if len(value) == 64 and all(
        character in "0123456789abcdefABCDEF" for character in value
    ):
        return value
    return None


def run_profile(
    profile_dir: pathlib.Path,
    dll: pathlib.Path,
    scenario: str,
    iterations: int | None,
    workload_hash: str | None = None,
) -> None:
    if profile_dir.exists():
        shutil.rmtree(profile_dir)
    profile_dir.mkdir(parents=True, exist_ok=True)
    result_path = profile_dir / "result.json"
    command = [
        sys.executable,
        str(COUNT_INSTRUCTIONS),
        "profile",
        "--out",
        str(profile_dir),
        "--top",
        "0",
        "--",
        "dotnet",
        str(dll.resolve()),
        "--scenario",
        scenario,
        "--out",
        str(result_path),
    ]
    if iterations is not None:
        command.extend(["--iterations", str(iterations)])
    if workload_hash is not None:
        command.extend(["--workload-hash", workload_hash])
    completed = subprocess.run(command, capture_output=True, text=True, check=False)
    if completed.returncode != 0:
        raise RuntimeError(
            f"profile failed for {dll} {scenario}:\n{completed.stdout}\n{completed.stderr}"
        )


def prune_profile(profile_dir: pathlib.Path) -> None:
    for pattern in ("callgrind.out", "perf-*.map", "jit-*.dump", "jit-summary.txt"):
        for path in profile_dir.glob(pattern):
            path.unlink(missing_ok=True)


def main(argv: Sequence[str]) -> int:
    parser = argparse.ArgumentParser(
        description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter
    )
    parser.add_argument(
        "--arms",
        type=pathlib.Path,
        default=pathlib.Path("artifacts/instruction-count/arms"),
        help="folder containing saved A/ and B/ scenario build output",
    )
    parser.add_argument(
        "--scenarios",
        nargs="+",
        default=list(SCENARIOS),
        help="scenario names to compare (defaults to all deterministic scenarios)",
    )
    parser.add_argument(
        "--runs",
        type=int,
        default=DEFAULT_RUNS,
        help=f"baseline A profile runs per scenario (default {DEFAULT_RUNS})",
    )
    parser.add_argument(
        "--candidate-runs",
        type=int,
        default=DEFAULT_CANDIDATE_RUNS,
        help=f"candidate B profile runs per scenario (default {DEFAULT_CANDIDATE_RUNS})",
    )
    parser.add_argument(
        "--iterations",
        type=int,
        default=None,
        help="override the scenario runner's default outer iteration count",
    )
    parser.add_argument(
        "--work-dir",
        type=pathlib.Path,
        default=pathlib.Path("artifacts/instruction-count/profiles"),
    )
    parser.add_argument(
        "--output",
        type=pathlib.Path,
        default=pathlib.Path("artifacts/instruction-deltas.md"),
    )
    parser.add_argument(
        "--max-noise",
        type=float,
        default=DEFAULT_MAX_NOISE,
        help="maximum allowed baseline or leave-one-out null-arm spread",
    )
    parser.add_argument(
        "--max-regression",
        type=float,
        default=DEFAULT_MAX_REGRESSION,
        help="maximum allowed positive candidate instruction delta",
    )
    parser.add_argument(
        "--keep-profiles",
        action="store_true",
        help="keep raw callgrind outputs and jitdumps after extracting counts",
    )
    parser.add_argument(
        "--enforce",
        action="store_true",
        help="exit nonzero when a scenario fails a gate or output digest check",
    )
    parser.add_argument(
        "--null-arm",
        action="store_true",
        help="record that arm A is the same build as B; suppress regression gates",
    )
    parser.add_argument(
        "--budget-file",
        type=pathlib.Path,
        default=None,
        help="accepted monotonic performance budget JSON to enforce (missing file bootstraps)",
    )
    parser.add_argument(
        "--candidate-scenarios-file",
        type=pathlib.Path,
        default=None,
        help=(
            "newline-delimited candidate runner scenario names; accepted budget "
            "entries absent from this list fail unless reviewed retirement is enabled"
        ),
    )
    parser.add_argument(
        "--write-budget-proposal",
        type=pathlib.Path,
        default=None,
        help="write the monotonic budget proposal for accepted main runs",
    )
    parser.add_argument(
        "--allow-provenance-change",
        action="store_true",
        help="explicitly refresh a changed runtime or workload provenance instead of failing",
    )
    parser.add_argument(
        "--accept-regression",
        action="store_true",
        help=(
            "explicit reviewed re-baseline: record the current measured values even "
            "when higher than the accepted budget and suppress regression gates"
        ),
    )
    parser.add_argument(
        "--accept-output-change",
        action="store_true",
        help="explicitly permit a reviewed, arm-consistent output change",
    )
    parser.add_argument(
        "--prune-scenarios-not-in",
        type=pathlib.Path,
        default=None,
        help=(
            "with --accept-regression, retire budget entries whose scenarios are "
            "absent from this newline-delimited scenario list"
        ),
    )
    args = parser.parse_args(argv)

    try:
        validate_run_counts(args.runs, args.candidate_runs)
    except ValueError as error:
        parser.error(str(error))
    if args.max_noise < 0 or args.max_regression < 0:
        parser.error("noise and regression thresholds must be non-negative")
    try:
        scenarios = validate_scenarios(args.scenarios)
    except ValueError as error:
        parser.error(str(error))

    arms = args.arms.resolve()
    baseline_dll = arm_dll(arms, "A")
    candidate_dll = arm_dll(arms, "B")
    work_dir = args.work_dir.resolve()
    try:
        validate_profile_paths(work_dir, scenarios, arms)
    except ValueError as error:
        parser.error(str(error))
    work_dir.mkdir(parents=True, exist_ok=True)
    order = build_run_order(args.runs, args.candidate_runs)

    outcomes: list[ScenarioOutcome] = []
    failures: list[str] = []
    candidate_provenances: list[dict[str, str] | None] = []
    candidate_workloads: dict[str, list[str | None]] = {}
    workload_hashes: dict[tuple[pathlib.Path, str, int | None], str | None] = {}
    work_dir_resolved = work_dir.resolve()
    for scenario in scenarios:
        scenario_dir = (work_dir_resolved / scenario).resolve()
        if scenario_dir.parent != work_dir_resolved:
            raise ValueError(f"scenario path escaped the work directory: {scenario}")
        if scenario_dir.exists() and not args.keep_profiles:
            shutil.rmtree(scenario_dir)
        baseline_counters: list[Any] = []
        candidate_counters: list[Any] = []
        baseline_native: list[Any] = []
        candidate_native: list[Any] = []
        baseline_digests: list[str] = []
        candidate_digests: list[str] = []
        baseline_allocated: list[int | None] = []
        candidate_allocated: list[int | None] = []
        for arm, index in order:
            dll = baseline_dll if arm == "A" else candidate_dll
            profile_dir = scenario_dir / f"{arm}-{index}"
            hash_key = (dll.resolve(), scenario, args.iterations)
            if hash_key not in workload_hashes:
                workload_hashes[hash_key] = precomputed_workload_hash(
                    dll, scenario, args.iterations
                )
            try:
                run_profile(
                    profile_dir,
                    dll,
                    scenario,
                    args.iterations,
                    workload_hashes[hash_key],
                )
                counts, native_counts = INSTRUCTIONS.profile_counts(profile_dir)
                result_path = profile_dir / "result.json"
                _, result_digest = strip_timing_and_digest(result_path)
                allocated_bytes = read_allocated_bytes(result_path)
                metadata = read_result_metadata(result_path)
            except Exception as error:  # noqa: BLE001 - surface the failed scenario clearly
                print(f"{scenario} {arm}-{index}: {error}", file=sys.stderr)
                return 1
            if arm == "A":
                baseline_counters.append(counts)
                baseline_native.append(native_counts)
                baseline_digests.append(result_digest)
                baseline_allocated.append(allocated_bytes)
            else:
                candidate_counters.append(counts)
                candidate_native.append(native_counts)
                candidate_digests.append(result_digest)
                candidate_allocated.append(allocated_bytes)
                candidate_provenances.append(metadata["provenance"])
                candidate_workloads.setdefault(scenario, []).append(
                    metadata["workloadHash"]
                )
            print(
                f"{scenario} {arm}-{index} quiet-count ready ({result_digest[:12]})",
                flush=True,
            )
            if not args.keep_profiles:
                prune_profile(profile_dir)

        outcome = evaluate_scenario(
            scenario,
            baseline_counters,
            candidate_counters,
            baseline_digests,
            candidate_digests,
            baseline_native,
            candidate_native,
            baseline_allocated,
            candidate_allocated,
        )
        outcomes.append(outcome)
        _, reason = gate_status(
            outcome,
            args.max_noise,
            args.max_regression,
            check_regression=not args.null_arm,
            accept_regression=args.accept_regression,
            allow_output_change=args.accept_output_change,
        )
        if reason is not None:
            failures.append(f"{scenario}: {reason}")

    candidate_provenance: dict[str, str] | None = None
    provenance_consistent = False
    if candidate_provenances and all(item is not None for item in candidate_provenances):
        unique_provenance = {
            tuple(sorted(item.items())) for item in candidate_provenances if item is not None
        }
        if len(unique_provenance) == 1:
            candidate_provenance = next(item for item in candidate_provenances if item is not None)
            provenance_consistent = True

    budget_exists = args.budget_file is not None and args.budget_file.exists()
    budget: dict[str, Any] | None = None
    budget_load_failed = False
    if args.budget_file is not None:
        if budget_exists:
            try:
                budget = BUDGET.load_budget(args.budget_file)
            except Exception as error:  # noqa: BLE001 - fail closed with a useful message
                failures.append(f"budget: unable to load {args.budget_file}: {error}")
                budget_load_failed = True
        else:
            budget = BUDGET.empty_budget(candidate_provenance)

    if args.candidate_scenarios_file is not None:
        try:
            available_scenarios = [
                line.strip()
                for line in args.candidate_scenarios_file.read_text(
                    encoding="utf-8"
                ).splitlines()
                if line.strip()
            ]
        except OSError as error:
            failures.append(
                f"budget: unable to read candidate scenario list: {error}"
            )
        else:
            if budget_exists and budget is not None:
                retired_scenarios = missing_budget_scenarios(
                    budget, available_scenarios
                )
                if retired_scenarios and not args.accept_regression:
                    failures.append(
                        "budget: accepted scenarios absent from candidate runner: "
                        + ", ".join(retired_scenarios)
                        + "; pass accept_regression to retire them"
                    )
                elif (
                    retired_scenarios
                    and args.accept_regression
                    and args.prune_scenarios_not_in is None
                ):
                    failures.append(
                        "budget: pass --prune-scenarios-not-in to retire accepted "
                        "scenarios absent from the candidate runner"
                    )

    budget_statuses: dict[str, str] = {}
    observations: dict[str, dict[str, Any]] = {}
    if args.budget_file is not None or args.write_budget_proposal is not None:
        for outcome in outcomes:
            workload_entries = candidate_workloads.get(outcome.scenario, [])
            hashes = {
                value
                for value in workload_entries
                if isinstance(value, str) and value
            }
            workload_hash = (
                next(iter(hashes))
                if len(hashes) == 1
                and len(workload_entries) > 0
                and all(isinstance(value, str) and value for value in workload_entries)
                else None
            )
            observation = {
                "workloadHash": workload_hash,
                "excludedMethods": list(outcome.excluded_methods),
                "candidateRuns": [dict(counts) for counts in outcome.candidate_runs],
                "totalInstructions": outcome.candidate_total_median,
                "nativeInstructions": outcome.candidate_native_median,
                "allocatedBytes": outcome.candidate_allocated,
            }
            observations[outcome.scenario] = observation
            if args.budget_file is None:
                continue
            if budget_load_failed or budget is None:
                budget_statuses[outcome.scenario] = "INVALID"
                continue
            if not budget_exists:
                budget_statuses[outcome.scenario] = "BOOTSTRAP"
                continue
            if not provenance_consistent or candidate_provenance is None:
                budget_statuses[outcome.scenario] = "PROVENANCE-MISMATCH"
                failures.append(
                    f"{outcome.scenario}: budget: candidate results lack consistent runtime provenance"
                )
                continue
            if workload_hash is None:
                budget_statuses[outcome.scenario] = "PROVENANCE-MISMATCH"
                failures.append(
                    f"{outcome.scenario}: budget: candidate results lack a consistent workload hash"
                )
                continue
            status, reason = BUDGET.evaluate_budget(
                budget,
                outcome.scenario,
                observation,
                candidate_provenance,
                instruction_tolerance=args.max_regression,
                native_tolerance=args.max_regression + DEFAULT_NATIVE_NOISE,
            )
            budget_statuses[outcome.scenario] = status
            if args.accept_regression:
                budget_statuses[outcome.scenario] = "ACCEPTED (reviewed refresh)"
                continue
            if status == "PROVENANCE-MISMATCH":
                if args.allow_provenance_change:
                    metric_status, metric_reason = BUDGET.evaluate_budget(
                        budget,
                        outcome.scenario,
                        observation,
                        candidate_provenance,
                        instruction_tolerance=args.max_regression,
                        native_tolerance=args.max_regression + DEFAULT_NATIVE_NOISE,
                        check_provenance=False,
                    )
                    if metric_status == "REGRESSION":
                        failures.append(
                            f"{outcome.scenario}: budget refresh would raise a cap: {metric_reason}; use accept_regression=true to accept it"
                        )
                        budget_statuses[outcome.scenario] = "REFRESH-REJECTED"
                    else:
                        budget_statuses[outcome.scenario] = "REFRESHED"
                    continue
                failures.append(f"{outcome.scenario}: budget: {reason}")
                continue
            if status == "REGRESSION":
                failures.append(f"{outcome.scenario}: budget: {reason}")

    budget_changes: list[str] = []
    if args.write_budget_proposal is not None:
        proposal_path = args.write_budget_proposal
        try:
            if budget_load_failed:
                raise ValueError("proposal skipped because the accepted budget failed to load")
            if proposal_path.exists():
                proposal_base = BUDGET.load_budget(proposal_path)
            elif budget is not None:
                proposal_base = budget
            else:
                proposal_base = BUDGET.empty_budget(candidate_provenance)
            if not provenance_consistent or candidate_provenance is None:
                failures.append(
                    "budget: cannot write a proposal without consistent candidate runtime provenance"
                )
            elif any(
                observation.get("workloadHash") is None
                for observation in observations.values()
            ):
                failures.append(
                    "budget: cannot write a proposal without a workload hash for every scenario"
                )
            elif any(
                observation.get("allocatedBytes") is None
                for observation in observations.values()
            ):
                failures.append(
                    "budget: cannot write a proposal without a candidate allocation measurement for every scenario"
                )
            else:
                allowed: list[str] | None = None
                prune_changes: list[str] = []
                if args.prune_scenarios_not_in is not None:
                    if not args.accept_regression:
                        raise ValueError(
                            "--prune-scenarios-not-in requires --accept-regression"
                        )
                    allowed = [
                        line.strip()
                        for line in args.prune_scenarios_not_in.read_text(
                            encoding="utf-8"
                        )
                        .splitlines()
                        if line.strip()
                    ]
                    proposal_base, prune_changes = BUDGET.prune_scenarios(
                        proposal_base, allowed
                    )
                proposal, budget_changes = BUDGET.advance_budget(
                    proposal_base,
                    observations,
                    candidate_provenance,
                    allow_provenance_change=(
                        args.allow_provenance_change or args.accept_regression
                    ),
                    accept_regression=args.accept_regression,
                )
                if allowed is not None:
                    proposal, post_prune_changes = BUDGET.prune_scenarios(
                        proposal, allowed
                    )
                    prune_changes.extend(post_prune_changes)
                budget_changes = [*prune_changes, *budget_changes]
                BUDGET.write_budget(proposal_path, proposal)
                print(f"Wrote budget proposal {proposal_path}")
        except ValueError as error:
            failures.append(f"budget: {error}")

    report = format_report(
        outcomes,
        arms,
        args.runs,
        args.candidate_runs,
        args.max_noise,
        args.max_regression,
        failures,
        null_arm=args.null_arm,
        budget_statuses=budget_statuses if args.budget_file is not None else None,
        accept_regression=args.accept_regression,
        allow_output_change=args.accept_output_change,
    )
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(report, encoding="utf-8")
    print(report, end="")
    for change in budget_changes:
        print(f"budget: {change}")
    print(f"Wrote {args.output}")

    if args.enforce and failures:
        return 1
    return 0


def self_test() -> int:
    baseline = [
        {"Hot": 100_000, "Steady": 10_000, "Noise": 50},
        {"Hot": 100_001, "Steady": 10_000, "Noise": 120},
        {"Hot": 99_999, "Steady": 10_000, "Noise": 20},
        {"Hot": 100_000, "Steady": 10_000, "Noise": 80},
    ]
    candidate = [{"Hot": 99_000, "Steady": 10_000, "Noise": 70}]
    outcome = evaluate_scenario(
        "ExecIncr", baseline, candidate, ["abc"], ["abc"]
    )
    failures: list[str] = []
    if outcome.delta > -0.009 or outcome.delta < -0.011:
        failures.append(f"unexpected delta {outcome.delta}")
    if not outcome.outputs_equal:
        failures.append("equal digests should pass")
    old_payload = {
        "scenario": "ExecIncr",
        "iterations": 64,
        "result": 7,
        "elapsedMilliseconds": 1.2,
    }
    new_payload = {
        **old_payload,
        "allocatedBytes": 216,
        "resultSchema": 2,
        "workloadHash": "work",
        "runtimeVersion": "10.0",
        "frameworkDescription": ".NET 10.0",
        "processArchitecture": "X64",
        "runtimeIdentifier": "linux-x64",
    }
    if AB.digest(AB.strip_timing(old_payload)) != AB.digest(AB.strip_timing(new_payload)):
        failures.append("old and new result schemas must share a functional output digest")
    if missing_budget_scenarios(
        {"scenarios": {"ExecIncr": {}, "Retired": {}}}, ["ExecIncr"]
    ) != ["Retired"]:
        failures.append("budget scenarios absent from the candidate runner must be reported")
    allocation_regression = evaluate_scenario(
        "ExecIncr",
        baseline,
        candidate,
        ["abc"],
        ["abc"],
        baseline_allocated=[1000, 1000, 1000, 1000],
        candidate_allocated=[1200],
    )
    if gate_status(allocation_regression, 0.001, 0.005)[0] != "REGRESSION":
        failures.append("a deterministic allocation increase must be a regression")
    allocation_bootstrap = evaluate_scenario(
        "ExecIncr",
        baseline,
        candidate,
        ["abc"],
        ["abc"],
        baseline_allocated=[None, None, None, None],
        candidate_allocated=[1200],
    )
    if gate_status(allocation_bootstrap, 0.001, 0.005)[0] not in ("PASS", "IMPROVEMENT"):
        failures.append("a missing baseline allocation must skip the allocation gate")
    allocation_within_tolerance = evaluate_scenario(
        "ExecIncr",
        baseline,
        candidate,
        ["abc"],
        ["abc"],
        baseline_allocated=[1000, 1000, 1000, 1000],
        candidate_allocated=[1040],
    )
    if gate_status(allocation_within_tolerance, 0.001, 0.005)[0] not in (
        "PASS",
        "IMPROVEMENT",
    ):
        failures.append("an allocation delta within the absolute tolerance must pass")
    unchanged = [{"Hot": 100_000, "Steady": 10_000} for _ in range(4)]
    relative_allowed = evaluate_scenario(
        "ExecIncr",
        unchanged,
        [{"Hot": 100_000, "Steady": 10_000}],
        ["abc"],
        ["abc"],
        baseline_allocated=[1_000_000, 1_000_000, 1_000_000, 1_000_000],
        candidate_allocated=[1_001_000],
    )
    if gate_status(relative_allowed, 0.001, 0.005)[0] != "PASS":
        failures.append("the 0.1% allocation allowance must permit +1,000 B at 1 MB")
    relative_rejected = evaluate_scenario(
        "ExecIncr",
        unchanged,
        [{"Hot": 100_000, "Steady": 10_000}],
        ["abc"],
        ["abc"],
        baseline_allocated=[1_000_000, 1_000_000, 1_000_000, 1_000_000],
        candidate_allocated=[1_001_008],
    )
    if gate_status(relative_rejected, 0.001, 0.005)[0] != "REGRESSION":
        failures.append("an allocation above the 0.1% allowance must regress")
    candidate_missing = evaluate_scenario(
        "ExecIncr",
        unchanged,
        [{"Hot": 100_000, "Steady": 10_000}],
        ["abc"],
        ["abc"],
        baseline_allocated=[1_000_000, 1_000_000, 1_000_000, 1_000_000],
        candidate_allocated=[None],
    )
    if gate_status(candidate_missing, 0.001, 0.005)[0] != "REGRESSION":
        failures.append("a missing candidate allocation must fail when the baseline reports one")
    if (
        gate_status(candidate_missing, 0.001, 0.005, accept_regression=True)[0]
        != "REGRESSION"
    ):
        failures.append("regression acceptance must not waive a missing allocation measurement")
    candidate_missing_bootstrap = evaluate_scenario(
        "ExecIncr",
        unchanged,
        [{"Hot": 100_000, "Steady": 10_000}],
        ["abc"],
        ["abc"],
        baseline_allocated=[None, None, None, None],
        candidate_allocated=[None],
    )
    if gate_status(candidate_missing_bootstrap, 0.001, 0.005)[0] != "REGRESSION":
        failures.append("a missing candidate allocation must fail during baseline bootstrap")
    multiline_missing = evaluate_scenario(
        "ExecIncr",
        unchanged,
        [{"Hot": 100_000, "Steady": 10_000}],
        ["abc"],
        ["abc"],
        baseline_allocated=[1000, 1000, 1000, 1000],
        candidate_allocated=[1000, None],
    )
    if gate_status(multiline_missing, 0.001, 0.005)[0] != "REGRESSION":
        failures.append("a missing allocation in any candidate run must fail")
    null_allowed = evaluate_scenario(
        "ExecIncr",
        unchanged,
        [{"Hot": 100_000, "Steady": 10_000}],
        ["abc"],
        ["abc"],
        baseline_allocated=[1_000_000, 1_000_000, 1_000_000, 1_000_000],
        candidate_allocated=[1_000_064],
    )
    if gate_status(null_allowed, 0.001, 0.005, check_regression=False)[0] != "PASS":
        failures.append("a null arm within the absolute allocation tolerance must pass")
    null_noisy = evaluate_scenario(
        "ExecIncr",
        unchanged,
        [{"Hot": 100_000, "Steady": 10_000}],
        ["abc"],
        ["abc"],
        baseline_allocated=[1_000_000, 1_000_000, 1_000_000, 1_000_000],
        candidate_allocated=[1_000_072],
    )
    if gate_status(null_noisy, 0.001, 0.005, check_regression=False)[0] != "NOISY":
        failures.append("a null arm outside the absolute allocation tolerance must be noisy")
    if (
        gate_status(
            null_noisy,
            0.001,
            0.005,
            check_regression=False,
            accept_regression=True,
        )[0]
        != "NOISY"
    ):
        failures.append("regression acceptance must not waive null-arm stability")
    legacy_null = evaluate_scenario(
        "ExecIncr",
        unchanged,
        [{"Hot": 100_000, "Steady": 10_000}],
        ["abc"],
        ["abc"],
        baseline_allocated=[None, None, None, None],
        candidate_allocated=[None],
    )
    if gate_status(legacy_null, 0.001, 0.005, check_regression=False)[0] != "PASS":
        failures.append("a legacy null arm with no allocation data must pass")
    legacy_mixed_null = evaluate_scenario(
        "ExecIncr",
        unchanged,
        [{"Hot": 100_000, "Steady": 10_000}],
        ["abc"],
        ["abc"],
        baseline_allocated=[None, None, None, None],
        candidate_allocated=[1200],
    )
    if gate_status(legacy_mixed_null, 0.001, 0.005, check_regression=False)[0] != "PASS":
        failures.append("a null arm with only the candidate allocation counter must pass")
    digest_outcome = evaluate_scenario(
        "ExecIncr", baseline, candidate, ["abc"], ["def"]
    )
    if gate_status(digest_outcome, 0.001, 0.005)[0] != "DIGEST-MISMATCH":
        failures.append("different digests must fail")
    regression = evaluate_scenario(
        "ExecIncr",
        baseline,
        [{"Hot": 119_000, "Steady": 10_000, "Noise": 70}],
        ["abc"],
        ["abc"],
    )
    if gate_status(regression, 0.001, 0.005)[0] != "REGRESSION":
        failures.append("a 19% candidate increase must be a regression")
    if gate_status(regression, 0.001, 0.005, accept_regression=True)[0] != "PASS":
        failures.append("an explicit reviewed regression acceptance must bypass the gate")
    reviewed_change = evaluate_scenario(
        "ExecIncr",
        [{"Hot": 100_000, "Steady": 10_000}] * 4,
        [{"Hot": 100_000, "Steady": 10_000}],
        ["old"] * 4,
        ["new"],
    )
    if gate_status(reviewed_change, 0.001, 0.005)[0] != "DIGEST-MISMATCH":
        failures.append("ordinary comparisons must refuse changed outputs")
    if (
        gate_status(
            reviewed_change,
            0.001,
            0.005,
            accept_regression=True,
            allow_output_change=True,
        )[0]
        != "PASS"
    ):
        failures.append("reviewed refresh must accept a consistent changed output")
    if (
        gate_status(
            reviewed_change,
            0.001,
            0.005,
            accept_regression=True,
        )[0]
        != "DIGEST-MISMATCH"
    ):
        failures.append("regression acceptance alone must not waive output changes")
    if (
        gate_status(
            reviewed_change,
            0.001,
            0.005,
            check_regression=False,
            allow_output_change=True,
        )[0]
        != "DIGEST-MISMATCH"
    ):
        failures.append("output-change acceptance must not waive a null-arm mismatch")
    inconsistent_change = evaluate_scenario(
        "ExecIncr",
        [{"Hot": 100_000, "Steady": 10_000}] * 4,
        [{"Hot": 100_000, "Steady": 10_000}],
        ["old", "old", "old", "old"],
        ["new"],
    )
    inconsistent_candidate = evaluate_scenario(
        "ExecIncr",
        [{"Hot": 100_000, "Steady": 10_000}] * 4,
        [{"Hot": 100_000, "Steady": 10_000}] * 2,
        ["old"] * 4,
        ["new", "other"],
    )
    if (
        gate_status(
            inconsistent_candidate,
            0.001,
            0.005,
            accept_regression=True,
            allow_output_change=True,
        )[0]
        != "DIGEST-MISMATCH"
    ):
        failures.append("reviewed refresh must still refuse non-repeating arm outputs")
    budget_report = format_report(
        [regression],
        pathlib.Path("arms"),
        4,
        1,
        0.001,
        0.005,
        [],
        budget_statuses={"ExecIncr": "REGRESSION"},
    )
    if "| Budget |" not in budget_report or "REGRESSION" not in budget_report:
        failures.append("budget report must show the per-scenario budget status")
    reviewed_report = format_report(
        [regression],
        pathlib.Path("arms"),
        4,
        1,
        0.001,
        0.005,
        [],
        accept_regression=True,
    )
    if "REGRESSION" in reviewed_report.split("| --- |")[-1]:
        failures.append("reviewed report must reflect accepted regression status")
    noisy_baseline = [
        {"Hot": 100_000, "Steady": 5_000_000},
        {"Hot": 111_000, "Steady": 5_000_000},
        {"Hot": 100_300, "Steady": 5_000_000},
        {"Hot": 100_100, "Steady": 5_000_000},
    ]
    noisy_outcome = evaluate_scenario(
        "ExecIncr",
        noisy_baseline,
        [{"Hot": 100_000, "Steady": 5_000_000}],
        ["abc"],
        ["abc"],
    )
    if gate_status(noisy_outcome, 0.001, 0.005)[0] != "PASS":
        failures.append("natural noisy-method variation inside the envelope must pass")
    sparse_baseline = [
        {"Hot": 100_000, "Steady": 5_000_000},
        {"Hot": 100_100, "Steady": 5_000_000},
        {"Hot": 100_200, "Steady": 5_000_000, "Rare": 50},
        {"Hot": 100_300, "Steady": 5_000_000},
    ]
    sparse_outcome = evaluate_scenario(
        "ExecIncr",
        sparse_baseline,
        [{"Hot": 100_250, "Steady": 5_000_050}],
        ["abc"],
        ["abc"],
    )
    if gate_status(sparse_outcome, 0.001, 0.005)[0] != "PASS":
        failures.append("methods missing from a baseline run must count as zero")
    noisy_regression = evaluate_scenario(
        "ExecIncr",
        noisy_baseline,
        [{"Hot": 220_000, "Steady": 5_000_000}],
        ["abc"],
        ["abc"],
    )
    if gate_status(noisy_regression, 0.001, 0.005)[0] != "REGRESSION":
        failures.append("a doubled excluded hot method must still be a regression")
    if noisy_regression.delta != 0.0:
        failures.append("the noisy-method regression must be caught outside the quiet sum")
    material_noise = evaluate_scenario(
        "ExecIncr",
        noisy_baseline,
        [{"Hot": 100_000, "Steady": 5_000_000}],
        ["abc"],
        ["abc"],
    )
    if gate_status(material_noise, 0.001, 0.005, max_excluded_noise=0.001)[0] != "NOISY":
        failures.append("excluded methods above the material-noise limit must fail noisy")
    material_baseline_spread = evaluate_scenario(
        "ExecIncr",
        [
            {"Steady": 100_000_000, "Noisy": 100_000_000},
            {"Steady": 100_000_000, "Noisy": 100_000_000},
            {"Steady": 100_000_000, "Noisy": 101_200_000},
            {"Steady": 100_000_000, "Noisy": 101_200_000},
        ],
        [{"Steady": 100_000_000, "Noisy": 100_000_000}],
        ["abc"],
        ["abc"],
    )
    material_spread_status, material_spread_reason = gate_status(
        material_baseline_spread, 0.001, 0.005
    )
    if (
        material_spread_status != "NOISY"
        or "total instruction spread" not in material_spread_reason
    ):
        failures.append("a baseline spread near the regression limit must fail noisy")
    high_mode_baseline = [
        {"Steady": 100_000_000, "Noisy": 100_000_000},
        {"Steady": 100_000_000, "Noisy": 100_020_000},
        {"Steady": 100_000_000, "Noisy": 100_010_000},
        {"Steady": 100_000_000, "Noisy": 100_800_000},
    ]
    high_mode_candidate = evaluate_scenario(
        "ExecIncr",
        high_mode_baseline,
        [{"Steady": 100_100_000, "Noisy": 100_800_000}],
        ["abc"],
        ["abc"],
    )
    if gate_status(high_mode_candidate, 0.001, 0.005)[0] != "PASS":
        failures.append("baseline variation must not turn a sub-threshold change into a regression")
    ambiguous_spread_baseline = [
        {"Steady": 100_000_000, "Noisy": 0},
        {"Steady": 100_000_000, "Noisy": 0},
        {"Steady": 100_000_000, "Noisy": 490_000},
        {"Steady": 100_000_000, "Noisy": 490_000},
    ]
    ambiguous_spread = evaluate_scenario(
        "ExecIncr",
        ambiguous_spread_baseline,
        [{"Steady": 100_000_000, "Noisy": 990_000}],
        ["abc"],
        ["abc"],
    )
    if gate_status(ambiguous_spread, 0.001, 0.005)[0] != "NOISY":
        failures.append("a median delta above threshold with unresolved baseline spread must fail noisy")
    # A large stable method with a tiny startup jitter and a smaller method with
    # a moderate hash-seed spread must pass: their combined weight is over the
    # old material-share limit, but their actual baseline ranges are tiny.
    stable_jitter_baseline = [
        {"Steady": 6_000_000, "StartupStub": 4_000_000, "FindStringHashed": 300_000},
        {"Steady": 6_000_000, "StartupStub": 4_002_000, "FindStringHashed": 330_000},
        {"Steady": 6_000_000, "StartupStub": 4_001_000, "FindStringHashed": 310_000},
        {"Steady": 6_000_000, "StartupStub": 4_003_000, "FindStringHashed": 320_000},
    ]
    stable_jitter = evaluate_scenario(
        "ExecIncr",
        stable_jitter_baseline,
        [
            {
                "Steady": 6_000_000,
                "StartupStub": 4_001_000,
                "FindStringHashed": 315_000,
            }
        ],
        ["abc"],
        ["abc"],
    )
    if stable_jitter.excluded_noise > 0.05:
        failures.append("stable jitter fixture should keep excluded noise under the gate")
    if gate_status(stable_jitter, 0.001, 0.005)[0] != "PASS":
        failures.append("tiny baseline jitter in large stable methods must not fail noisy")
    report = format_report(
        [noisy_regression],
        pathlib.Path("arms"),
        4,
        1,
        0.001,
        0.005,
        ["ExecIncr: noisy regression"],
    )
    if (
        "Excluded noise" not in report
        or "Total delta" not in report
        or "Native delta" not in report
        or "Allocation delta" not in report
    ):
        failures.append(
            "report must show the excluded noise, total delta, native delta, and allocation delta"
        )
    if gate_status(noisy_outcome, 0.001, 0.005, check_regression=False)[0] != "PASS":
        failures.append("a stable marked null arm must pass")
    if gate_status(noisy_regression, 0.001, 0.005, check_regression=False)[0] != "NOISY":
        failures.append("an unstable null-arm candidate must fail noisy")
    native_baseline = [{"libc": 1_000_000} for _ in range(4)]
    native_regression = evaluate_scenario(
        "ExecIncr",
        baseline,
        candidate,
        ["abc"],
        ["abc"],
        native_baseline,
        [{"libc": 1_100_000}],
    )
    if gate_status(native_regression, 0.001, 0.005)[0] != "REGRESSION":
        failures.append("a 10% native instruction regression must be detected")
    if native_regression.delta != outcome.delta:
        failures.append("native regression must be reported separately from quiet delta")
    transfer_baseline = [
        {"Steady": 5_000_000, "Hot": 100_000},
        {"Steady": 5_000_000, "Hot": 110_000},
        {"Steady": 5_000_000, "Hot": 105_000},
        {"Steady": 5_000_000, "Hot": 100_000},
    ]
    transfer = evaluate_scenario(
        "ExecIncr",
        transfer_baseline,
        [{"Steady": 5_030_000, "Hot": 70_000}],
        ["abc"],
        ["abc"],
    )
    if transfer.delta <= 0.005:
        failures.append("transfer fixture quiet delta must exceed the quiet gate")
    if gate_status(transfer, 0.001, 0.005)[0] != "PASS":
        failures.append("instruction transfer from an excluded method must not read as a regression")
    noisy_native_baseline = [
        {"libc": 1_000_000},
        {"libc": 2_000_000},
        {"libc": 1_000_000},
        {"libc": 1_000_000},
    ]
    noisy_native = evaluate_scenario(
        "ExecIncr",
        baseline,
        candidate,
        ["abc"],
        ["abc"],
        noisy_native_baseline,
        [{"libc": 1_500_000}],
    )
    if gate_status(noisy_native, 0.001, 0.005)[0] != "NOISY":
        failures.append("an excessively noisy native baseline must fail as noisy")
    all_noisy = [
        {"Hot": 1_000_000},
        {"Hot": 1_100_000},
        {"Hot": 1_050_000},
        {"Hot": 900_000},
    ]
    empty_quiet = evaluate_scenario(
        "ExecIncr", all_noisy, [{"Hot": 1_000_000}], ["abc"], ["abc"]
    )
    if not math.isinf(empty_quiet.null_spread):
        failures.append("an empty held-out quiet sum must be noisy infinity")
    if gate_status(empty_quiet, 0.001, 0.005)[0] != "NOISY":
        failures.append("an empty quiet sum must be refused as noisy")
    null_report = format_report(
        [noisy_regression],
        pathlib.Path("arms"),
        4,
        1,
        0.001,
        0.005,
        [],
        null_arm=True,
    )
    if "Baseline mode: **null arm**" not in null_report:
        failures.append("null-arm report must identify itself as a null arm")
    if build_run_order(2, 1) != [("A", 1), ("B", 1), ("A", 2)]:
        failures.append("run order must alternate arms")
    try:
        validate_scenarios(["../arms"])
        failures.append("path-like scenario names must be refused")
    except ValueError:
        pass
    try:
        validate_scenarios(["/tmp/arms"])
        failures.append("absolute scenario names must be refused")
    except ValueError:
        pass
    if validate_scenarios(["ExecIncr", "ExecIncr", "TableGetSet"]) != [
        "ExecIncr",
        "TableGetSet",
    ]:
        failures.append("valid scenario names must be deduplicated in order")
    try:
        validate_run_counts(2, 1)
        failures.append("--runs below the four-run quiet baseline floor must fail")
    except ValueError:
        pass
    validate_run_counts(INSTRUCTIONS.QUIET_BASELINE_RUNS, 1)
    if not paths_overlap(
        pathlib.Path("/tmp/example/ExecIncr"), pathlib.Path("/tmp/example/ExecIncr/A")
    ):
        failures.append("path overlap must recognize an arm nested in a scenario directory")
    try:
        validate_profile_paths(
            pathlib.Path("/tmp/example"),
            ["ExecIncr"],
            pathlib.Path("/tmp/example/ExecIncr"),
        )
        failures.append("profile cleanup overlapping saved arms must be rejected")
    except ValueError:
        pass
    for failure in failures:
        print(f"self-test: {failure}", file=sys.stderr)
    print(f"instruction-deltas self-test: {'FAILED' if failures else 'passed'}")
    return 1 if failures else 0


if __name__ == "__main__":
    if "--self-test" in sys.argv[1:]:
        sys.exit(self_test())
    sys.exit(main(sys.argv[1:]))
