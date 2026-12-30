#!/usr/bin/env python3
"""Paired, randomized A/B timing with exact distribution-free median intervals for saved NovaSharp scenario binaries.

Wall clock on shared GitHub runner VMs cannot resolve small changes. This harness
therefore reports exact distribution-free simultaneous order-statistic confidence
intervals for the median paired candidate/baseline ratio and gates only slowdowns
that the interval proves exceed the configured margin. A null arm (the same saved
binary in both arms) estimates what the current host can resolve. Arms are never
rebuilt while measuring; each run gets its own output file and identical output
digests and workload hashes are verified first.

`run` executes one round of pairs. Each pair is one A run and one B run adjacent in
time; pair orientations are shuffled deterministically when `--order` is omitted.
`series` runs several scenarios, writes a markdown/JSON report, and returns nonzero
for proven regressions or provenance/output refusals. `--fail-inconclusive` also
fails when the interval cannot prove non-inferiority; CI uses that only where the
host has demonstrated the required MDE.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import math
import os
import pathlib
import random
import statistics
import subprocess
import sys
import tempfile
import time
from contextlib import nullcontext
from dataclasses import asdict, dataclass
from typing import Any, Callable, Sequence

try:
    import fcntl
except ImportError:  # Windows: the advisory cross-process lock is unavailable.
    fcntl = None

HEAVY_LOCK = pathlib.Path(tempfile.gettempdir()) / "novasharp-heavy.lock"
BENCH_DLL = "WallstopStudios.NovaSharp.PerfScenarios.dll"
DEFAULT_MAX_REGRESSION = 0.10
DEFAULT_MIN_PAIRS = 6
DEFAULT_PAIRS = 8
DEFAULT_SEED = 0xB001
DEFAULT_CONFIDENCE = 0.95
BUSY_LIMIT = 0.5
CPU_LIMIT = 1.5
TIMING_KEYS = ("millis", "seconds", "elapsed", "timing", "nanos", "ticks")
EXACT_RESULT_KEYS = (
    "allocatedBytes",
    "resultSchema",
    "workloadHash",
    "runtimeVersion",
    "frameworkDescription",
    "processArchitecture",
    "runtimeIdentifier",
)
CONTROLS = "adopt only once every correctness control is green"
# Iteration counts that put each scenario near 25-55 ms under full optimization
# while keeping a process run under a second; long enough for paired timing
# resolution, short enough for the scheduled lane.
TIMING_ITERATIONS: dict[str, int] = {
    "ExecIncr": 16384,
    "OneResultCall": 262144,
    "CoroutineResume": 262144,
    "TableGetSet": 8192,
    "TableIntFillIter": 256,
    "EightQueens": 64,
    "TowerOfHanoi": 16,
    "NBody": 32,
    "SpectralNorm": 8,
    "FibonacciRecursive": 16,
    "TableChurn": 64,
    "ClrInterop": 32768,
}


@dataclass(frozen=True)
class Run:
    index: int
    arm: str
    busy: float
    wall: float
    cpu: float
    digest: str
    scenario: float = 0.0
    workload_hash: str = ""
    runtime: str = ""


@dataclass(frozen=True)
class Round:
    order: str
    runs: tuple[Run, ...]


@dataclass(frozen=True)
class Reading:
    pairs: int
    ratio: float
    median_ratio: float
    lower: float
    upper: float
    busy_flagged: int
    cpu_flagged: int
    outputs_equal: bool
    workloads_equal: bool
    runtime_equal: bool
    workloads_present: bool
    runtimes_present: bool


def check_order(order: str) -> None:
    """Refuses an order that does not split into adjacent pairs of one A and one B."""
    if len(order) < 2 or len(order) % 2 != 0 or set(order) - {"A", "B"}:
        raise ValueError(f"order {order!r} must be an even run of A and B")
    for start in range(0, len(order), 2):
        if sorted(order[start : start + 2]) != ["A", "B"]:
            raise ValueError(f"order {order!r}: pair {start // 2 + 1} is not one A and one B")


def reversed_order(order: str) -> str:
    return order.translate(str.maketrans("AB", "BA"))


def randomized_order(pairs: int, seed: int) -> str:
    """A balanced, shuffled sequence of AB/BA pair orientations."""
    if pairs < 1:
        raise ValueError("pairs must be at least 1")
    orientations = ["AB"] * (pairs // 2) + ["BA"] * (pairs // 2)
    if pairs % 2:
        orientations.append("AB" if seed % 2 == 0 else "BA")
    random.Random(seed).shuffle(orientations)
    return "".join(orientations)


def strip_timing(
    node: Any, keys: Sequence[str] = TIMING_KEYS, top_level: bool = True
) -> Any:
    """The output with timing keys removed at any depth and top-level allocation metadata removed."""
    if isinstance(node, dict):
        stripped = {}
        for key, value in node.items():
            if any(part in key.lower() for part in keys):
                continue
            if top_level and key in EXACT_RESULT_KEYS:
                continue
            stripped[key] = strip_timing(value, keys, False)
        return stripped
    if isinstance(node, list):
        return [strip_timing(value, keys, False) for value in node]
    return node


def digest(node: Any) -> str:
    return hashlib.sha256(json.dumps(node, sort_keys=True).encode("utf-8")).hexdigest()


def pairs(runs: Sequence[Run]) -> list[tuple[Run, Run]]:
    """Each adjacent pair as (A, B)."""
    result: list[tuple[Run, Run]] = []
    for start in range(0, len(runs) - 1, 2):
        first, second = runs[start], runs[start + 1]
        result.append((first, second) if first.arm == "A" else (second, first))
    return result


def gain(baseline: float, candidate: float) -> float:
    """B's saving as a share of A's time: positive when B is faster."""
    return (baseline - candidate) / baseline


def runtime_signature(payload: dict[str, Any]) -> str:
    keys = (
        "runtimeVersion",
        "frameworkDescription",
        "processArchitecture",
        "runtimeIdentifier",
    )
    values = [payload.get(key) for key in keys]
    if not all(isinstance(value, str) and value for value in values):
        return ""
    return "|".join(values)


def scoring_time(run: Run) -> float:
    """Scenario elapsed seconds; missing scenario timing is a harness error."""
    if run.scenario <= 0.0:
        raise ValueError(
            f"run {run.index} ({run.arm}) has no positive scenario timing"
        )
    return run.scenario


def resolution(reading: Reading) -> float:
    """Largest deviation the simultaneous interval resolves at its confidence level."""
    if math.isnan(reading.lower) or math.isnan(reading.upper):
        return math.nan
    return max(reading.upper - 1.0, 1.0 - reading.lower)


def median_bounds(
    ratios: Sequence[float],
    confidence: float = DEFAULT_CONFIDENCE,
) -> tuple[float, float] | None:
    """Exact simultaneous distribution-free sign-order interval for the median ratio.

    For n sorted observations and rank k, the symmetric interval
    ``[x_(k), x_(n+1-k)]`` has joint coverage ``1 - 2 * P(Bin(n, 0.5) < k)``.
    The tightest rank meeting ``confidence`` is chosen. Splitting the error
    probability across both tails keeps the reported interval and MDE at the
    stated joint confidence. No distributional shape or bootstrap assumption is
    required.
    """
    if not 0.0 < confidence < 1.0:
        raise ValueError("confidence must be between 0 and 1")
    if not ratios or any(ratio <= 0.0 for ratio in ratios):
        return None
    ordered = sorted(ratios)
    n = len(ordered)
    if n < 1:
        return None
    total = 2**n
    rank = 0
    for candidate_rank in range(1, n + 1):
        lower_tail = sum(math.comb(n, index) for index in range(candidate_rank))
        coverage = 1.0 - (2.0 * lower_tail / total)
        if coverage >= confidence:
            rank = candidate_rank
        else:
            break
    if rank == 0:
        return None
    return ordered[rank - 1], ordered[n - rank]


def read_round(
    round_: Round,
    busy_limit: float = BUSY_LIMIT,
    confidence: float = DEFAULT_CONFIDENCE,
) -> Reading:
    pair_list = pairs(round_.runs)
    ratios = [
        scoring_time(candidate) / scoring_time(baseline)
        for baseline, candidate in pair_list
        if scoring_time(baseline) > 0.0 and scoring_time(candidate) > 0.0
    ]
    bounds = median_bounds(ratios, confidence)
    if not ratios:
        ratio = math.nan
        median_ratio = math.nan
        lower = math.nan
        upper = math.nan
    else:
        ratio = float(statistics.median(ratios))
        median_ratio = ratio
        if bounds is None:
            lower = math.nan
            upper = math.nan
        else:
            lower, upper = bounds
    workloads = [run.workload_hash for run in round_.runs]
    runtimes = [run.runtime for run in round_.runs]
    workloads_present = all(bool(value) for value in workloads)
    runtimes_present = all(bool(value) for value in runtimes)
    return Reading(
        pairs=len(ratios),
        ratio=ratio,
        median_ratio=median_ratio,
        lower=lower,
        upper=upper,
        busy_flagged=sum(1 for run in round_.runs if run.busy > busy_limit),
        cpu_flagged=sum(
            1
            for run in round_.runs
            if run.cpu
            > CPU_LIMIT
            * min(other.cpu for other in round_.runs if other.arm == run.arm)
        ),
        outputs_equal=len({run.digest for run in round_.runs}) == 1,
        workloads_equal=len(set(workloads)) == 1,
        runtime_equal=len(set(runtimes)) == 1,
        workloads_present=workloads_present,
        runtimes_present=runtimes_present,
    )


def _arm_values_stable(runs: Sequence[Run], field: str) -> bool:
    """True when both arms exist and each arm has one non-empty value for field."""
    for arm in "AB":
        values = [getattr(run, field) for run in runs if run.arm == arm]
        if not values or len(set(values)) != 1 or not values[0]:
            return False
    return True


def _verdict(
    rounds: Sequence[Round],
    margin: float,
    min_pairs: int,
    changing: bool,
    null_arm: bool,
    confidence: float,
) -> tuple[str, Reading]:
    if not rounds:
        raise ValueError("no rounds")
    if margin <= 0.0:
        raise ValueError("margin must be positive")
    runs = [run for round_ in rounds for run in round_.runs]
    combined = Round("".join(round_.order for round_ in rounds), tuple(runs))
    reading = read_round(combined, confidence=confidence)
    if changing:
        if any(
            len({run.digest for run in runs if run.arm == arm}) != 1
            for arm in "AB"
        ):
            return "refused: an arm's output differs between its own runs", reading
    elif not reading.outputs_equal:
        return "refused: outputs differ, so this is not a speed comparison", reading
    if not reading.workloads_present or not _arm_values_stable(runs, "workload_hash"):
        return "refused: workload hashes missing or inconsistent within an arm", reading
    if not reading.runtimes_present or not _arm_values_stable(runs, "runtime"):
        return "refused: runtime versions missing or inconsistent within an arm", reading
    if not reading.workloads_equal:
        return "refused: workload hashes differ between arms", reading
    if not reading.runtime_equal:
        return "refused: runtime versions differ between arms", reading
    if reading.pairs < min_pairs:
        return (
            f"inconclusive: {reading.pairs} valid pair(s) is below the {min_pairs}-pair minimum",
            reading,
        )
    flagged = []
    for index, round_ in enumerate(rounds):
        round_reading = read_round(round_, confidence=confidence)
        if round_reading.busy_flagged or round_reading.cpu_flagged:
            flagged.append(str(index + 1))
    if flagged:
        return (
            f"inconclusive: round {', '.join(flagged)} ran over the busy or CPU limit",
            reading,
        )
    if math.isnan(reading.ratio) or math.isnan(reading.lower) or math.isnan(reading.upper):
        return (
            f"inconclusive: {reading.pairs} pair(s) cannot establish {confidence:.0%} median interval",
            reading,
        )
    if null_arm:
        reading_resolution = resolution(reading)
        if reading_resolution > margin:
            return (
                f"inconclusive: null arm {confidence:.0%} interval "
                f"[{reading.lower:.3f}, {reading.upper:.3f}] has MDE "
                f"{reading_resolution:.2%}, above the {margin:.0%} margin; "
                "host cannot resolve that effect",
                reading,
            )
        return (
            f"pass: null arm {confidence:.0%} interval "
            f"[{reading.lower:.3f}, {reading.upper:.3f}] (MDE "
            f"{reading_resolution:.2%}) resolves the {margin:.0%} margin",
            reading,
        )
    if reading.lower > 1.0 + margin:
        return (
            f"regression: candidate is slower; {confidence:.0%} interval lower bound "
            f"{reading.lower - 1.0:+.2%} exceeds the {margin:.0%} margin",
            reading,
        )
    if reading.upper <= 1.0 + margin:
        if reading.upper < 1.0:
            return (
                f"improvement: candidate is faster; {confidence:.0%} interval upper bound "
                f"{reading.upper - 1.0:+.2%} is below parity",
                reading,
            )
        return (
            f"pass: {confidence:.0%} interval upper bound {reading.upper - 1.0:+.2%} "
            f"is within the {margin:.0%} margin",
            reading,
        )
    return (
        f"inconclusive: {confidence:.0%} interval [{reading.lower:.3f}, {reading.upper:.3f}] "
        f"crosses the {(1.0 + margin):.3f} margin",
        reading,
    )


def verdict(
    rounds: Sequence[Round],
    margin: float = DEFAULT_MAX_REGRESSION,
    min_pairs: int = DEFAULT_MIN_PAIRS,
    changing: bool = False,
    null_arm: bool = False,
    confidence: float = DEFAULT_CONFIDENCE,
) -> str:
    result, _ = _verdict(
        rounds, margin, min_pairs, changing, null_arm, confidence
    )
    return result


def sample_cpu_times() -> tuple[int, int, int] | None:
    """Return aggregate (total, idle, logical CPUs) jiffies from /proc/stat, or None off Linux."""
    try:
        with open("/proc/stat", encoding="ascii") as handle:
            lines = handle.read().splitlines()
    except OSError:
        return None
    if not lines:
        return None
    fields = [int(value) for value in lines[0].split()[1:]]
    if len(fields) < 5:
        return None
    cores = sum(1 for line in lines if line.startswith("cpu") and line[3:4].isdigit())
    return sum(fields), fields[3] + fields[4], max(1, cores)


def external_busy_share(
    before: tuple[int, int, int] | None,
    after: tuple[int, int, int] | None,
    child_cpu: float,
    wall: float,
) -> float:
    """Host busy fraction over the child interval with the child's own CPU share removed."""
    if before is None or after is None or wall <= 0.0:
        return 0.0
    total_delta = after[0] - before[0]
    idle_delta = after[1] - before[1]
    if total_delta <= 0:
        return 0.0
    raw_busy = 1.0 - idle_delta / total_delta
    own_share = child_cpu / max(wall * after[2], 1e-9)
    return max(0.0, min(1.0, raw_busy - own_share))


def jit_summary_is_optimized(summary: str) -> bool:
    """True when the JIT summary shows FullOpts compiles and no bare MinOpts fallback."""
    return "JIT compiled" in summary and "[FullOpts," in summary and "[MinOpts," not in summary


def find_root(start: pathlib.Path) -> pathlib.Path:
    """The bench finds its repository by PLAN.md above the binary; runs start there too."""
    for directory in (start, *start.parents):
        if (directory / "PLAN.md").is_file():
            return directory
    raise FileNotFoundError(f"no PLAN.md above {start}: the arms must live inside the repository")


def run_round(
    arms: pathlib.Path,
    order: str,
    tag: str,
    out_dir: pathlib.Path,
    verb: Sequence[str],
    lock: bool,
    keys: Sequence[str],
) -> Round:
    check_order(order)
    root = find_root(arms.resolve())
    # The child runs from the repository root, so a relative path must not mean two places.
    out_dir = out_dir.resolve()
    out_dir.mkdir(parents=True, exist_ok=True)
    for arm in "AB":
        if not (arms / arm / BENCH_DLL).is_file():
            raise FileNotFoundError(f"arm {arm} has no {BENCH_DLL} under {arms / arm}")
    runs: list[Run] = []
    lock_context = (
        open(HEAVY_LOCK, "a", encoding="ascii") if lock else nullcontext()
    )
    runner_environment = os.environ.copy()
    if not runner_environment.get("DOTNET_ROLL_FORWARD"):
        runner_environment["DOTNET_ROLL_FORWARD"] = "Major"
    runner_environment["DOTNET_TieredCompilation"] = "0"
    runner_environment["DOTNET_TieredPGO"] = "0"
    runner_environment["DOTNET_JitDisasmSummary"] = "1"
    with lock_context as handle:
        if lock and fcntl is not None:
            fcntl.flock(handle, fcntl.LOCK_EX)
        for index, arm in enumerate(order):
            out = out_dir / f"{tag}-{index}-{arm}.json"
            if out.exists():
                raise FileExistsError(f"{out} exists; use a new tag")
            command = ["dotnet", str((arms / arm / BENCH_DLL).resolve()), *verb]
            if "--warmup" not in verb:
                command.append("--warmup")
            command.append(f"--out={out}")
            summary_path = out_dir / f"{tag}-{index}-{arm}-jit-summary.txt"
            run_environment = runner_environment.copy()
            run_environment["DOTNET_JitStdOutFile"] = str(summary_path.resolve())
            cpu_before = sample_cpu_times()
            before = os.times()
            start = time.perf_counter()
            completed = subprocess.run(
                command,
                cwd=root,
                env=run_environment,
                capture_output=True,
                text=True,
                check=False,
            )
            wall = time.perf_counter() - start
            after = os.times()
            cpu_after = sample_cpu_times()
            if completed.returncode != 0:
                raise RuntimeError(f"run {index} ({arm}) exited {completed.returncode}:\n{completed.stdout}{completed.stderr}")
            if not summary_path.exists():
                raise RuntimeError(f"run {index} ({arm}) wrote no JIT summary")
            summary_text = summary_path.read_text(encoding="utf-8")
            summary_path.unlink(missing_ok=True)
            if not jit_summary_is_optimized(summary_text):
                raise RuntimeError(f"run {index} ({arm}) did not compile optimized FullOpts code")
            cpu = (after.children_user - before.children_user) + (after.children_system - before.children_system)
            busy = external_busy_share(cpu_before, cpu_after, cpu, wall)
            payload = json.loads(out.read_text(encoding="utf-8"))
            scenario_ms = payload.get("elapsedMilliseconds")
            if (
                isinstance(scenario_ms, bool)
                or not isinstance(scenario_ms, (int, float))
                or not math.isfinite(scenario_ms)
                or scenario_ms <= 0
            ):
                raise RuntimeError(
                    f"run {index} ({arm}) reported invalid elapsedMilliseconds: {scenario_ms!r}"
                )
            scenario = scenario_ms / 1000.0
            output = strip_timing(payload, keys)
            workload_hash = payload.get("workloadHash")
            runtime = runtime_signature(payload)
            runs.append(
                Run(
                    index,
                    arm,
                    round(busy, 3),
                    round(wall, 3),
                    round(cpu, 3),
                    digest(output),
                    scenario,
                    workload_hash if isinstance(workload_hash, str) else "",
                    runtime if isinstance(runtime, str) else "",
                )
            )
            print(
                f"{index} {arm} busy={busy:.3f} wall={wall:.2f}s scenario={scenario:.4f}s cpu={cpu:.2f}s",
                flush=True,
            )
    return Round(order, tuple(runs))


def save(round_: Round, path: pathlib.Path) -> None:
    path.write_text(
        json.dumps({"order": round_.order, "runs": [asdict(run) for run in round_.runs]}, indent=1)
        + "\n",
        encoding="utf-8",
    )


def load(path: pathlib.Path) -> Round:
    raw = json.loads(path.read_text(encoding="utf-8"))
    return Round(raw["order"], tuple(Run(**run) for run in raw["runs"]))


def describe(round_: Round, reading: Reading, verdict_text: str) -> list[str]:
    lines = [
        f"pair {a.index}-{b.index}: A {scoring_time(a):.4f} B {scoring_time(b):.4f} "
        f"({gain(scoring_time(a), scoring_time(b)) * 100:+.1f} %; wall {a.wall:.2f}/{b.wall:.2f}s)"
        for a, b in pairs(round_.runs)
    ]
    lines.append(
        f"{round_.order}: {reading.pairs} pair(s); ratio B/A {reading.ratio:.3f} "
        f"[{reading.lower:.3f}, {reading.upper:.3f}] simultaneous; "
        f"outputs {'equal' if reading.outputs_equal else 'DIFFER'}; "
        f"workloads {'equal' if reading.workloads_equal else 'DIFFER'}; "
        f"{reading.busy_flagged} run(s) over the busy limit, {reading.cpu_flagged} over {CPU_LIMIT} times their arm's fastest CPU"
    )
    lines.append(f"verdict: {verdict_text}")
    return lines


def fixture(
    order: str,
    walls: Sequence[float],
    digests: Sequence[str] | None = None,
    busy: float = 0.1,
    cpus: Sequence[float] | None = None,
    workloads: Sequence[str] | None = None,
    runtimes: Sequence[str] | None = None,
) -> Round:
    return Round(
        order,
        tuple(
            Run(
                index,
                arm,
                busy,
                wall,
                cpu,
                (digests or ["same"] * len(order))[index],
                wall,
                (workloads or ["workload"] * len(order))[index],
                (runtimes or ["runtime"] * len(order))[index],
            )
            for index, (arm, wall, cpu) in enumerate(
                zip(order, walls, cpus or walls, strict=True)
            )
        ),
    )


def ratio_fixture(ratio: float, pairs: int = 8, spread: float = 0.0, busy: float = 0.1) -> Round:
    """Build a valid alternating fixture with varying per-pair ratios and stable CPUs."""
    walls: list[float] = []
    cpus: list[float] = []
    order = ""
    for index in range(pairs):
        pair_ratio = ratio * (1.0 + spread * (1 if index % 2 == 0 else -1))
        order += "AB" if index % 2 == 0 else "BA"
        a_time = 10.0
        b_time = 10.0 * pair_ratio
        walls.extend([a_time, b_time] if order[-2:] == "AB" else [b_time, a_time])
        cpus.extend([10.0, 10.0])
    return fixture(order, walls, busy=busy, cpus=cpus)


def _coverage_check() -> bool:
    rng = random.Random(20261229)
    samples = 3000
    covered = 0
    for _ in range(samples):
        ratios = [
            math.exp(rng.gauss(0.0, 0.35)) for _ in range(12)
        ]
        bounds = median_bounds(ratios, 0.99)
        if bounds is not None and bounds[0] <= 1.0 <= bounds[1]:
            covered += 1
    return covered / samples >= 0.985


def self_test() -> int:
    """Hand cases for each answer; each must be able to fail."""
    cases: list[tuple[str, Callable[[], object], object]] = [
        ("a split pair is refused", lambda: _raises(lambda: check_order("AABB")), True),
        (
            "missing scenario timing is a harness error",
            lambda: _raises(
                lambda: scoring_time(Run(0, "A", 0.1, 1.0, 0.1, "same"))
            ),
            True,
        ),
        ("an odd order is refused", lambda: _raises(lambda: check_order("ABA")), True),
        ("the reverse swaps every arm", lambda: reversed_order("ABABBABA"), "BABAABAB"),
        (
            "randomized order is valid and balanced",
            lambda: (
                check_order(randomized_order(8, 42)) is None,
                sum(
                    1
                    for index in range(0, len(randomized_order(8, 42)), 2)
                    if randomized_order(8, 42)[index : index + 2] == "AB"
                ),
                sum(
                    1
                    for index in range(0, len(randomized_order(8, 42)), 2)
                    if randomized_order(8, 42)[index : index + 2] == "BA"
                ),
            ),
            (True, 4, 4),
        ),
        ("randomized order is reproducible", lambda: randomized_order(9, 7), randomized_order(9, 7)),
        (
            "timing keys go at any depth",
            lambda: strip_timing({"a": 1, "serveMilliseconds": 2, "x": [{"elapsedSeconds": 3, "b": 4}]}),
            {"a": 1, "x": [{"b": 4}]},
        ),
        ("a timing key matches in any case", lambda: strip_timing({"WallTicks": 1, "b": 2}), {"b": 2}),
        (
            "a scenario timing key is stripped",
            lambda: strip_timing({"scenario": "ExecIncr", "result": 7, "elapsedMilliseconds": 1.2}),
            {"scenario": "ExecIncr", "result": 7},
        ),
        (
            "deterministic allocation counters are stripped from output digests",
            lambda: strip_timing({"scenario": "ExecIncr", "result": 7, "allocatedBytes": 96}),
            {"scenario": "ExecIncr", "result": 7},
        ),
        (
            "schema and provenance metadata are stripped from output digests",
            lambda: strip_timing(
                {
                    "scenario": "ExecIncr",
                    "result": 7,
                    "resultSchema": 2,
                    "workloadHash": "abc",
                    "runtimeVersion": "10.0",
                    "frameworkDescription": ".NET 10.0",
                    "processArchitecture": "X64",
                    "runtimeIdentifier": "linux-x64",
                }
            ),
            {"scenario": "ExecIncr", "result": 7},
        ),
        (
            "only top-level allocation metadata is stripped",
            lambda: strip_timing(
                {"result": {"allocatedCount": 1, "allocatedBytes": 7}, "allocatedBytes": 96}
            ),
            {"result": {"allocatedCount": 1, "allocatedBytes": 7}},
        ),
        (
            "child CPU is removed from host busy share",
            lambda: round(external_busy_share((1000, 600, 4), (1100, 650, 4), 1.0, 10.0), 4),
            0.475,
        ),
        ("external load clamps at zero", lambda: external_busy_share((1000, 900, 4), (1100, 1000, 4), 2.0, 10.0), 0.0),
        ("missing proc stat is neutral", lambda: external_busy_share(None, (1100, 650, 4), 1.0, 10.0), 0.0),
        ("FullOpts JIT summary passes", lambda: jit_summary_is_optimized("JIT compiled Hot::Loop() [FullOpts, IL size=1]\n"), True),
        (
            "MinOpts or empty JIT summary fails",
            lambda: [
                jit_summary_is_optimized("JIT compiled Hot::Loop() [MinOpts, IL size=1]\n"),
                jit_summary_is_optimized(""),
            ],
            [False, False],
        ),
        (
            "scenario time outranks faster startup",
            lambda: round(
                read_round(
                    Round(
                        "AB",
                        (
                            Run(0, "A", 0.1, 0.08, 0.08, "same", 0.02, "w", "r"),
                            Run(1, "B", 0.1, 0.06, 0.06, "same", 0.03, "w", "r"),
                        ),
                    )
                ).ratio,
                3,
            ),
            1.5,
        ),
        (
            "uniform 2% slowdown passes a 10% margin",
            lambda: verdict([ratio_fixture(1.02)]).split(":")[0],
            "pass",
        ),
        (
            "uniform 20% slowdown is a proven regression",
            lambda: verdict([ratio_fixture(1.20)]).split(":")[0],
            "regression",
        ),
        (
            "uniform 10% speedup is an improvement",
            lambda: verdict([ratio_fixture(0.90)]).split(":")[0],
            "improvement",
        ),
        (
            "wide noisy spread crosses the margin without a run flag",
            lambda: (
                lambda round_: (
                    verdict([round_]).split(":")[0],
                    read_round(round_).cpu_flagged,
                    read_round(round_).busy_flagged,
                    read_round(round_).lower < 1.10 < read_round(round_).upper,
                )
            )(ratio_fixture(1.02, spread=0.35)),
            ("inconclusive", 0, 0, True),
        ),
        (
            "family confidence is conservatively adjusted",
            lambda: (
                family_confidence(0.99, 12) > 0.99
                and family_confidence(0.99, 1) == 0.99
                and minimum_pairs(0.99) == 8
                and minimum_pairs(family_confidence(0.99, 12)) == 12
                and minimum_pairs(family_confidence(0.99, 42)) == 14
            ),
            True,
        ),
        (
            "explicit acceptance excuses only proven regressions",
            lambda: (
                series_exit_status("regression: slower", True, False),
                series_exit_status("regression: slower", False, False),
                series_exit_status("refused: outputs differ", True, False),
            ),
            (0, 1, 1),
        ),
        (
            "too few pairs are inconclusive",
            lambda: verdict([ratio_fixture(1.02, pairs=4)]).split(":")[0],
            "inconclusive",
        ),
        (
            "null arm passes when the host resolves the margin",
            lambda: verdict([ratio_fixture(1.0, spread=0.01)], null_arm=True).split(":")[0],
            "pass",
        ),
        (
            "null arm reports an unresolved margin",
            lambda: verdict([ratio_fixture(1.0, spread=0.25)], null_arm=True).split(":")[0],
            "inconclusive",
        ),
        (
            "biased-fast null arm is still unresolved",
            lambda: verdict([ratio_fixture(0.8)], null_arm=True).split(":")[0],
            "inconclusive",
        ),
        (
            "zero scenario timing is refused",
            lambda: _raises(
                lambda: verdict(
                    [
                        fixture(
                            "ABABBABA",
                            [0, 10, 10, 10, 10, 10, 10, 10],
                            cpus=[10] * 8,
                        )
                    ],
                    min_pairs=6,
                )
            ),
            True,
        ),
        (
            "busy run is inconclusive",
            lambda: verdict([ratio_fixture(1.02, busy=0.9)]).split(":")[0],
            "inconclusive",
        ),
        (
            "doubled train run trips the CPU guard",
            lambda: read_round(
                fixture("ABAB", [10, 11, 47, 11], cpus=[10, 11, 47, 11])
            ).cpu_flagged,
            1,
        ),
        ("a P and E core spread is no flag", lambda: read_round(fixture("ABAB", [10, 10, 13, 13], cpus=[10, 10, 13.5, 13.5])).cpu_flagged, 0),
        (
            "a changed output refuses",
            lambda: verdict([fixture("ABABABABABAB", [10] * 12, digests=["x", "y"] * 6)]).split(":")[0],
            "refused",
        ),
        (
            "a declared change that varies across rounds refuses",
            lambda: verdict(
                [
                    fixture("ABABABABABAB", [10, 9.5] * 6, digests=["x", "y"] * 6),
                    fixture("ABABABABABAB", [10, 9.5] * 6, digests=["z", "y"] * 6),
                ],
                changing=True,
            ).split(":")[0],
            "refused",
        ),
        (
            "a declared output change with stable arms is accepted",
            lambda: verdict(
                [fixture("ABABABABABAB", [10, 9.5] * 6, digests=["x", "y"] * 6)],
                changing=True,
            ).split(":")[0],
            "improvement",
        ),
        (
            "low pairs still refuse mismatched workloads before timing",
            lambda: verdict(
                [
                    fixture(
                        "ABAB",
                        [10, 10, 10, 10],
                        workloads=["old", "new", "old", "new"],
                    )
                ],
                min_pairs=6,
            ).split(":")[0],
            "refused",
        ),
        (
            "a changed workload hash refuses",
            lambda: verdict(
                [fixture("ABABABABABAB", [10] * 12, workloads=["old", "new"] * 6)]
            ),
            "refused: workload hashes differ between arms",
        ),
        (
            "missing workloads are not treated as a reviewed arm difference",
            lambda: verdict(
                [fixture("ABABABABABAB", [10] * 12, workloads=["workload", ""] * 6)]
            ),
            "refused: workload hashes missing or inconsistent within an arm",
        ),
        (
            "inconsistent workloads within an arm are refused",
            lambda: verdict(
                [fixture("ABABABABABAB", [10] * 12, workloads=["old"] + ["new"] * 11)]
            ),
            "refused: workload hashes missing or inconsistent within an arm",
        ),
        (
            "missing runtime provenance is refused before workload differences",
            lambda: verdict(
                [
                    fixture(
                        "ABABABABABAB",
                        [10] * 12,
                        workloads=["old", "new"] * 6,
                        runtimes=["", "10.0"] * 6,
                    )
                ]
            ),
            "refused: runtime versions missing or inconsistent within an arm",
        ),
        (
            "mixed runtime versions or architectures refuse",
            lambda: (
                verdict(
                    [fixture("ABABABABABAB", [10] * 12, runtimes=["9.0", "10.0"] * 6)]
                ),
                runtime_signature(
                    {
                        "runtimeVersion": "10.0",
                        "frameworkDescription": ".NET 10.0",
                        "processArchitecture": "X64",
                        "runtimeIdentifier": "linux-x64",
                    }
                )
                != runtime_signature(
                    {
                        "runtimeVersion": "10.0",
                        "frameworkDescription": ".NET 10.0",
                        "processArchitecture": "Arm64",
                        "runtimeIdentifier": "linux-arm64",
                    }
                ),
            ),
            ("refused: runtime versions differ between arms", True),
        ),
        (
            "median bounds are exact and deterministic",
            lambda: median_bounds([1.0, 1.1, 0.9, 1.05] * 2, 0.9),
            (0.9, 1.1),
        ),
        (
            "median bounds use simultaneous interval coverage",
            lambda: median_bounds([1.0, 1.1, 1.2, 1.3, 1.4, 1.5, 1.6, 1.7], 0.95),
            (1.0, 1.7),
        ),
        (
            "median bounds refuse impossible confidence for tiny samples",
            lambda: median_bounds([1.0, 1.1], 0.99),
            None,
        ),
        (
            "median bounds achieve nominal coverage on variable timing distributions",
            lambda: _coverage_check(),
            True,
        ),
    ]
    failures = 0
    for name, act, expected in cases:
        actual = act()
        if actual != expected:
            failures += 1
            print(f"FAIL {name}: expected {expected!r}, got {actual!r}")
    print(f"ab-arms self-test: {len(cases) - failures} of {len(cases)} cases pass")
    return 1 if failures else 0


def _raises(action: Callable[[], object]) -> bool:
    try:
        action()
    except ValueError:
        return True
    return False


def _verdict_exit(text: str, strict: bool) -> int:
    if text.startswith(("regression", "refused")):
        return 1
    if strict and text.startswith("inconclusive"):
        return 1
    return 0


def family_confidence(confidence: float, scenario_count: int) -> float:
    """Bonferroni-adjust interval confidence across correlated scenario comparisons."""
    if not 0.0 < confidence < 1.0:
        raise ValueError("confidence must be between 0 and 1")
    if scenario_count <= 1:
        return confidence
    return 1.0 - ((1.0 - confidence) / scenario_count)


def minimum_pairs(confidence: float) -> int:
    """Smallest even pair count that can support the requested median confidence."""
    pairs = 2
    while pairs <= 256:
        if median_bounds([1.0] * pairs, confidence) is not None:
            return pairs
        pairs += 2
    raise ValueError(f"cannot establish {confidence:.6f} median confidence within 256 pairs")


def series_exit_status(text: str, accept_regression: bool, strict: bool) -> int:
    """Exit status for one series verdict; acceptance never excuses refusals."""
    if text.startswith("refused"):
        return 1
    if text.startswith("regression"):
        return 0 if accept_regression else 1
    if strict and text.startswith("inconclusive"):
        return 1
    return 0


def run_series(
    arms: pathlib.Path,
    scenarios: Sequence[str],
    pairs_count: int,
    seed: int,
    out_dir: pathlib.Path,
    output: pathlib.Path,
    margin: float,
    min_pairs: int,
    confidence: float,
    lock: bool,
    changing: bool,
    null_arm: bool,
    strict: bool,
    accept_regression: bool,
    timing_iterations: bool,
    keys: Sequence[str],
    extra_verb: Sequence[str],
) -> int:
    out_dir = out_dir.resolve()
    out_dir.mkdir(parents=True, exist_ok=True)
    rows: list[dict[str, Any]] = []
    scenario_confidence = family_confidence(confidence, len(scenarios))
    effective_pairs = max(pairs_count, minimum_pairs(scenario_confidence))
    if effective_pairs % 2:
        effective_pairs += 1
    lines = [
        "# Paired timing ratchet",
        "",
        f"Arms: `{arms}`; pairs per scenario: {effective_pairs}; margin: {margin:.2%}; "
        f"family-wise confidence: {confidence:.0%} simultaneous "
        f"(per-scenario {scenario_confidence:.3%}) distribution-free median intervals.",
        "A passing deterministic instruction/allocation gate is authoritative; "
        "this lane gates only proven slowdowns beyond its measured resolution.",
        "",
        f"| Scenario | Pairs | B/A ratio | {confidence:.0%} CI | Resolution (MDE) | Verdict |",
        "| --- | ---: | ---: | ---: | ---: | --- |",
    ]
    worst_exit = 0
    for index, scenario in enumerate(scenarios):
        scenario_seed = seed + index * 1009
        order = randomized_order(effective_pairs, scenario_seed)
        tag = f"{scenario}-s{scenario_seed}"
        verb = ["--scenario", scenario, *extra_verb]
        if timing_iterations:
            overview = TIMING_ITERATIONS.get(scenario)
            if overview is not None:
                verb.extend(["--iterations", str(overview)])
            # New scenarios fall back to the runner's own default iterations so
            # adding a scenario cannot break the first timing run.
        try:
            round_ = run_round(arms, order, tag, out_dir, verb, lock, keys)
        except Exception as error:  # noqa: BLE001 - surface the failed scenario clearly
            lines.append(f"| `{scenario}` | 0 | n/a | n/a | n/a | **ERROR**: {error} |")
            rows.append({"scenario": scenario, "error": str(error), "verdict": "error"})
            worst_exit = max(worst_exit, 1)
            continue
        save(round_, out_dir / f"{tag}.json")
        text, reading = _verdict(
            [round_],
            margin,
            min_pairs,
            changing,
            null_arm,
            scenario_confidence,
        )
        rows.append(
            {
                "scenario": scenario,
                "order": order,
                "pairs": reading.pairs,
                "ratio": reading.ratio,
                "lower": reading.lower,
                "upper": reading.upper,
                "mde": resolution(reading),
                "verdict": text.split(":", 1)[0],
                "accepted": bool(accept_regression and text.startswith("regression")),
                "detail": text,
            }
        )
        lines.append(
            f"| `{scenario}` | {reading.pairs} | {reading.ratio:.3f} | "
            f"[{reading.lower:.3f}, {reading.upper:.3f}] | "
            f"{resolution(reading):.2%} | **{text}** |"
        )
        print(f"{scenario}: {text}")
        worst_exit = max(
            worst_exit, series_exit_status(text, accept_regression, strict)
        )
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text("\n".join(lines) + "\n", encoding="utf-8")
    output.with_suffix(".json").write_text(
        json.dumps(
            {
                "margin": margin,
                "confidence": confidence,
                "scenarioConfidence": scenario_confidence,
                "pairs": effective_pairs,
                "scenarios": rows,
            },
            indent=2,
        )
        + "\n",
        encoding="utf-8",
    )
    print("\n".join(lines))
    print(f"Wrote {output}")
    return worst_exit


def main(argv: Sequence[str]) -> int:
    if list(argv) == ["--self-test"]:
        return self_test()
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = parser.add_subparsers(dest="command", required=True)
    run = commands.add_parser("run", help="time one round")
    run.add_argument("--arms", type=pathlib.Path, required=True, help="folder holding A/ and B/ saved bench builds")
    run.add_argument("--order", help="e.g. ABABBABA; adjacent letters pair; defaults to shuffled pairs")
    run.add_argument("--pairs", type=int, default=DEFAULT_PAIRS, help="number of adjacent pairs when --order is omitted")
    run.add_argument("--seed", type=int, default=DEFAULT_SEED, help="seed for shuffled pair orientations")
    run.add_argument("--tag", required=True, help="names this round's outputs and summary")
    run.add_argument("--out-dir", type=pathlib.Path, default=pathlib.Path("artifacts/ab"))
    run.add_argument("--ignore-key", action="append", default=[], help="another key substring to strip before comparing")
    run.add_argument("--no-lock", action="store_true", help=f"do not take {HEAVY_LOCK}")
    run.add_argument("--changing", action="store_true", help="the arms declare an output change")
    run.add_argument("--max-regression", type=float, default=DEFAULT_MAX_REGRESSION)
    run.add_argument("--min-pairs", type=int, default=DEFAULT_MIN_PAIRS)
    run.add_argument("verb", nargs=argparse.REMAINDER, help="-- then the bench verb and its options")
    series = commands.add_parser("series", help="time several scenarios and write a report")
    series.add_argument("--arms", type=pathlib.Path, required=True)
    series.add_argument("--scenarios", nargs="+", required=True)
    series.add_argument("--pairs", type=int, default=DEFAULT_PAIRS)
    series.add_argument("--seed", type=int, default=DEFAULT_SEED)
    series.add_argument("--out-dir", type=pathlib.Path, default=pathlib.Path("artifacts/ab-series"))
    series.add_argument("--output", type=pathlib.Path, default=pathlib.Path("artifacts/timing-ratchet.md"))
    series.add_argument("--max-regression", type=float, default=DEFAULT_MAX_REGRESSION)
    series.add_argument("--min-pairs", type=int, default=DEFAULT_MIN_PAIRS)
    series.add_argument("--confidence", type=float, default=DEFAULT_CONFIDENCE)
    series.add_argument("--no-lock", action="store_true")
    series.add_argument("--changing", action="store_true")
    series.add_argument("--null-arm", action="store_true")
    series.add_argument("--fail-inconclusive", action="store_true")
    series.add_argument(
        "--accept-regression",
        action="store_true",
        help="treat a proven regression as an accepted reviewed refresh",
    )
    series.add_argument("--ignore-key", action="append", default=[])
    series.add_argument(
        "--timing-iterations",
        action="store_true",
        help="use the built-in ~30-50 ms iteration profile for each known scenario",
    )
    judge = commands.add_parser("verdict", help="apply the rule to saved rounds, in order")
    judge.add_argument("rounds", nargs="+", type=pathlib.Path)
    judge.add_argument("--changing", action="store_true", help="the arms declare an output change")
    judge.add_argument("--null-arm", action="store_true")
    judge.add_argument("--max-regression", type=float, default=DEFAULT_MAX_REGRESSION)
    judge.add_argument("--min-pairs", type=int, default=DEFAULT_MIN_PAIRS)
    judge.add_argument("--confidence", type=float, default=DEFAULT_CONFIDENCE)
    judge.add_argument("--fail-inconclusive", action="store_true")
    judge.add_argument("--enforce", action="store_true")
    arguments = parser.parse_args(argv)
    if arguments.command == "run":
        verb = arguments.verb[1:] if arguments.verb[:1] == ["--"] else arguments.verb
        if not verb:
            parser.error("name the bench verb after --")
        order = arguments.order or randomized_order(arguments.pairs, arguments.seed)
        keys = (*TIMING_KEYS, *(key.lower() for key in arguments.ignore_key))
        round_ = run_round(
            arguments.arms,
            order,
            arguments.tag,
            arguments.out_dir,
            verb,
            not arguments.no_lock,
            keys,
        )
        summary = arguments.out_dir / f"{arguments.tag}.json"
        save(round_, summary)
        text, reading = _verdict(
            [round_],
            arguments.max_regression,
            arguments.min_pairs,
            arguments.changing,
            False,
            DEFAULT_CONFIDENCE,
        )
        print("\n".join(describe(round_, reading, text)))
        print(f"saved {summary}")
        return _verdict_exit(text, False) if arguments.changing else 0
    if arguments.command == "series":
        return run_series(
            arguments.arms,
            arguments.scenarios,
            arguments.pairs,
            arguments.seed,
            arguments.out_dir,
            arguments.output,
            arguments.max_regression,
            arguments.min_pairs,
            arguments.confidence,
            not arguments.no_lock,
            arguments.changing,
            arguments.null_arm,
            arguments.fail_inconclusive,
            arguments.accept_regression,
            arguments.timing_iterations,
            (*TIMING_KEYS, *(key.lower() for key in arguments.ignore_key)),
            (),
        )
    rounds = [load(path) for path in arguments.rounds]
    text, reading = _verdict(
        rounds,
        arguments.max_regression,
        arguments.min_pairs,
        arguments.changing,
        arguments.null_arm,
        arguments.confidence,
    )
    print("\n".join(describe(Round("".join(r.order for r in rounds), tuple(run for r in rounds for run in r.runs)), reading, text)))
    print(f"verdict: {text}")
    if arguments.enforce:
        return _verdict_exit(text, arguments.fail_inconclusive)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
