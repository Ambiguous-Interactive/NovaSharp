#!/usr/bin/env python3
"""Fast deterministic allocation-budget check for PRs and local work.

Runs the saved `PerfScenarios` runner without callgrind and compares each
scenario's deterministic `GC.GetAllocatedBytesForCurrentThread()` value with
the accepted monotonic allocation budget. Workload and runtime provenance are
fail-closed; ordinary PR runs fail on provenance changes, allocation regressions,
or missing budgeted scenarios. The reviewed `performance-budget-refresh` label
converts those findings into explicit override warnings, after which the
post-merge manual budget refresh updates the accepted branch.
"""

from __future__ import annotations

import argparse
import importlib.util
import json
import math
import os
import pathlib
import statistics
import subprocess
import sys
from typing import Any, Sequence

HERE = pathlib.Path(__file__).resolve().parent
BUDGET_PATH = HERE / "performance-budget.py"

def load_module(name: str, path: pathlib.Path) -> Any:
    spec = importlib.util.spec_from_file_location(name, path)
    if spec is None or spec.loader is None:
        raise RuntimeError(f"unable to load {path}")
    module = importlib.util.module_from_spec(spec)
    sys.modules[name] = module
    spec.loader.exec_module(module)
    return module


BUDGET = load_module("novasharp_performance_budget_for_allocations", BUDGET_PATH)


def discover_scenarios(dll: pathlib.Path) -> list[str]:
    completed = subprocess.run(
        ["dotnet", str(dll.resolve()), "--list"],
        capture_output=True,
        text=True,
        check=False,
    )
    if completed.returncode != 0:
        raise RuntimeError(
            f"scenario discovery exited {completed.returncode}: {completed.stderr}"
        )
    scenarios = [
        line.strip() for line in completed.stdout.splitlines() if line.strip()
    ]
    if not scenarios:
        raise RuntimeError("scenario discovery returned no scenarios")
    return scenarios


def measure(
    dll: pathlib.Path,
    scenario: str,
    out_dir: pathlib.Path,
    canary: str | None = None,
    sample: int = 0,
) -> dict[str, Any]:
    out_dir.mkdir(parents=True, exist_ok=True)
    suffix = "canary" if canary else "normal"
    output = out_dir / f"{scenario}-{suffix}-{sample}.json"
    command = [
        "dotnet",
        str(dll.resolve()),
        "--scenario",
        scenario,
        f"--out={output}",
    ]
    if canary:
        command.extend(["--canary", canary])
    environment = os.environ.copy()
    environment["DOTNET_TieredCompilation"] = "0"
    environment["DOTNET_TieredPGO"] = "0"
    completed = subprocess.run(
        command,
        capture_output=True,
        text=True,
        check=False,
        env=environment,
    )
    if completed.returncode != 0:
        raise RuntimeError(
            f"{scenario} runner exited {completed.returncode}:\n{completed.stdout}{completed.stderr}"
        )
    return json.loads(output.read_text(encoding="utf-8"))


def measure_median(
    dll: pathlib.Path,
    scenario: str,
    out_dir: pathlib.Path,
    samples: int = 3,
) -> dict[str, Any]:
    results = [measure(dll, scenario, out_dir, sample=index) for index in range(samples)]
    values = [result.get("allocatedBytes") for result in results]
    if all(isinstance(value, (int, float)) and not isinstance(value, bool) for value in values):
        median = statistics.median(int(value) for value in values)
        for result in results:
            if result.get("allocatedBytes") == median:
                return result
    return results[0]


def allocation_only_result(
    budget: dict[str, Any],
    scenario: str,
    allocated: int | None,
) -> tuple[str, str | None]:
    entry = (budget.get("scenarios") or {}).get(scenario)
    if entry is None:
        return "NEW", "no accepted budget for this scenario yet"
    if allocated is None:
        return "REGRESSION", "candidate allocation is missing"
    accepted = entry.get("allocatedBytes")
    if accepted is None:
        return "PASS", None
    allowance = BUDGET.allocation_tolerance(accepted)
    if allocated > accepted + allowance:
        return (
            "REGRESSION",
            f"allocated {allocated:,} B exceed budget {accepted:,} B by more than {allowance:,} B",
        )
    return "PASS", None


def evaluate(
    budget_path: pathlib.Path,
    results: dict[str, dict[str, Any]],
    require_complete_scenarios: bool = True,
) -> tuple[list[str], dict[str, tuple[str, str | None]], int]:
    budget_exists = budget_path.exists()
    budget = (
        BUDGET.load_budget(budget_path)
        if budget_exists
        else BUDGET.empty_budget()
    )
    statuses: dict[str, tuple[str, str | None]] = {}
    failures: list[str] = []
    warnings = 0
    for scenario, payload in results.items():
        result_provenance = BUDGET.result_provenance(payload)
        workload_hash = BUDGET.result_workload_hash(payload)
        allocated_value = payload.get("allocatedBytes")
        allocated = None
        if (
            isinstance(allocated_value, (int, float))
            and not isinstance(allocated_value, bool)
            and math.isfinite(allocated_value)
            and allocated_value >= 0
        ):
            allocated = int(allocated_value)
        observation = {
            "workloadHash": workload_hash,
            "allocatedBytes": allocated,
        }
        if not budget_exists:
            accepted_entry = None
        else:
            accepted_entry = (budget.get("scenarios") or {}).get(scenario)
        if allocated is None:
            if accepted_entry is not None:
                status, message = "REGRESSION", "candidate allocation is missing"
            elif budget_exists:
                status, message = (
                    "MISSING-ALLOCATION",
                    "new scenario lacks a valid allocation measurement",
                )
            else:
                status, message = (
                    "MISSING-ALLOCATION",
                    "candidate allocation is missing during budget bootstrap",
                )
            statuses[scenario] = (status, message)
            failures.append(f"{scenario}: {message}")
            continue
        if result_provenance is None or workload_hash is None:
            warnings += 1
            if budget_exists:
                fallback_status, fallback_reason = allocation_only_result(
                    budget, scenario, allocated
                )
            else:
                fallback_status, fallback_reason = "NEW", None
            if fallback_status == "REGRESSION":
                message = (
                    f"{fallback_reason}; result also lacks runtime provenance or workload hash"
                )
                failures.append(f"{scenario}: {message}")
                statuses[scenario] = ("REGRESSION", message)
            else:
                message = "result lacks runtime provenance or workload hash"
                failures.append(f"{scenario}: {message}")
                statuses[scenario] = ("PROVENANCE-MISMATCH", message)
            continue
        if not budget_exists:
            statuses[scenario] = ("BOOTSTRAP", "accepted budget branch is not available")
            continue
        status, reason = BUDGET.evaluate_budget(
            budget, scenario, observation, result_provenance
        )
        if status == "NEW":
            statuses[scenario] = ("NEW", "no accepted budget for this scenario yet")
            continue
        if status == "PROVENANCE-MISMATCH":
            warnings += 1
            fallback_status, fallback_reason = allocation_only_result(
                budget, scenario, allocated
            )
            if fallback_status == "REGRESSION":
                message = f"{fallback_reason} ({reason})"
                failures.append(f"{scenario}: {message}")
                statuses[scenario] = ("REGRESSION", message)
            else:
                failures.append(f"{scenario}: {reason}")
                statuses[scenario] = (status, reason)
            continue
        if status == "REGRESSION":
            failures.append(f"{scenario}: {reason}")
        statuses[scenario] = (status, reason)
    if budget_exists and require_complete_scenarios:
        accepted_scenarios = set((budget.get("scenarios") or {}).keys())
        measured_scenarios = set(results.keys())
        for scenario in sorted(accepted_scenarios - measured_scenarios):
            failures.append(
                f"{scenario}: accepted budget scenario was not present in measured results"
            )
            statuses[scenario] = (
                "MISSING",
                "accepted budget scenario was not measured",
            )
    return failures, statuses, warnings


def is_hard_measurement_failure(status: str, reason: str | None) -> bool:
    """Missing or invalid measurements are never waived by an approved refresh."""
    if status == "MISSING-ALLOCATION":
        return True
    if not reason:
        return False
    return (
        "candidate allocation is missing" in reason
        or "new scenario lacks a valid allocation measurement" in reason
        or "result lacks runtime provenance or workload hash" in reason
        or "result also lacks runtime provenance or workload hash" in reason
    )


def partition_refresh_failures(
    failures: Sequence[str],
    statuses: dict[str, tuple[str, str | None]],
) -> tuple[list[str], list[str]]:
    hard: list[str] = []
    overrides: list[str] = []
    for failure in failures:
        scenario = failure.split(":", 1)[0]
        status, reason = statuses.get(scenario, ("UNKNOWN", None))
        if is_hard_measurement_failure(status, reason):
            hard.append(failure)
        else:
            overrides.append(failure)
    return hard, overrides


def write_report(
    output: pathlib.Path,
    budget_path: pathlib.Path,
    results: dict[str, dict[str, Any]],
    statuses: dict[str, tuple[str, str | None]],
    failures: Sequence[str],
    overrides: Sequence[str] = (),
) -> None:
    budget_report = {
        scenario: entry.get("allocatedBytes")
        for scenario, entry in (
            (BUDGET.load_budget(budget_path).get("scenarios") or {}).items()
            if budget_path.exists()
            else []
        )
    }
    lines = [
        "# Deterministic allocation ratchet",
        "",
        f"- Budget: `{budget_path}` ({'loaded' if budget_path.exists() else 'not available'})",
        "- Allocation values are exact `GC.GetAllocatedBytesForCurrentThread()` deltas; tolerance is `max(64 B, 0.1%)`.",
        "",
        "| Scenario | Budget B | Observed B | Delta B | Status |",
        "| --- | ---: | ---: | ---: | --- |",
    ]
    for scenario in sorted(results):
        observed = results[scenario].get("allocatedBytes")
        accepted = budget_report.get(scenario)
        if isinstance(accepted, int) and isinstance(observed, (int, float)):
            delta = f"{int(observed) - accepted:+,}"
        else:
            delta = "n/a"
        status, reason = statuses.get(scenario, ("UNKNOWN", None))
        detail = f"{status} ({reason})" if reason else status
        lines.append(
            f"| `{scenario}` | {accepted if accepted is not None else 'n/a'} | "
            f"{observed if observed is not None else 'n/a'} | {delta} | {detail} |"
        )
    if failures:
        lines.extend(["", "## Gate failures", ""])
        lines.extend(f"- {failure}" for failure in failures)
    if overrides:
        lines.extend(["", "## Approved refresh overrides (warnings)", ""])
        lines.extend(f"- {failure}" for failure in overrides)
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text("\n".join(lines) + "\n", encoding="utf-8")


def valid_allocation_measurement(value: Any) -> bool:
    return (
        isinstance(value, (int, float))
        and not isinstance(value, bool)
        and math.isfinite(value)
        and value >= 0
    )


def run_canary(dll: pathlib.Path, out_dir: pathlib.Path) -> int:
    import tempfile

    with tempfile.TemporaryDirectory() as directory:
        budget_path = pathlib.Path(directory) / "canary-budget.json"
        available_scenarios = discover_scenarios(dll)
        if not available_scenarios:
            print(
                "canary check FAILED: runner reports no scenarios for the positive control",
                file=sys.stderr,
            )
            return 1
        scenario = (
            "ExecIncr" if "ExecIncr" in available_scenarios else available_scenarios[0]
        )
        normal = measure(dll, scenario, out_dir)
        normal_bytes = normal.get("allocatedBytes")
        normal_provenance = BUDGET.result_provenance(normal)
        normal_workload = BUDGET.result_workload_hash(normal)
        if (
            not valid_allocation_measurement(normal_bytes)
            or normal_provenance is None
            or normal_workload is None
        ):
            print(
                "canary check FAILED: normal run lacks allocations or provenance",
                file=sys.stderr,
            )
            return 1
        budget, _ = BUDGET.advance_budget(
            BUDGET.empty_budget(),
            {
                scenario: {
                    "workloadHash": normal_workload,
                    "excludedMethods": [],
                    "quietInstructions": 0,
                    "totalInstructions": 1,
                    "nativeInstructions": 1,
                    "allocatedBytes": int(normal_bytes),
                }
            },
            normal_provenance,
        )
        BUDGET.write_budget(budget_path, budget)
        normal_failures, normal_statuses, _ = evaluate(
            budget_path, {scenario: normal}
        )
        if normal_failures or normal_statuses[scenario][0] not in ("PASS", "IMPROVEMENT"):
            print(
                f"canary check FAILED: normal run does not pass its own budget ({normal_statuses[scenario]})",
                file=sys.stderr,
            )
            return 1
        canary = measure(dll, scenario, out_dir, canary="allocations")
        canary_bytes = canary.get("allocatedBytes")
        canary_provenance = BUDGET.result_provenance(canary)
        canary_workload = BUDGET.result_workload_hash(canary)
        if (
            not valid_allocation_measurement(canary_bytes)
            or canary_provenance is None
            or canary_workload is None
            or canary_provenance != normal_provenance
            or canary_workload != normal_workload
        ):
            print(
                "canary check FAILED: deliberate run lacks valid matching allocations or provenance",
                file=sys.stderr,
            )
            return 1
        failures, statuses, _ = evaluate(budget_path, {scenario: canary})
        detected = (
            statuses[scenario][0] == "REGRESSION"
            and bool(failures)
            and int(canary_bytes) > int(normal_bytes)
        )
        tolerance = BUDGET.allocation_tolerance(int(normal_bytes))
        print(
            f"allocation canary ({scenario}): normal {normal_bytes} B, canary {canary_bytes} B, "
            f"tolerance {tolerance} B, budget status {statuses[scenario][0]} -> "
            f"{'DETECTED' if detected else 'MISSED'}"
        )
        return 0 if detected else 1


def main(argv: Sequence[str]) -> int:
    if list(argv) == ["--self-test"]:
        return self_test()
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dll", type=pathlib.Path, required=True)
    parser.add_argument(
        "--budget-file",
        type=pathlib.Path,
        default=pathlib.Path("artifacts/instruction-count/performance-budget.json"),
    )
    parser.add_argument("--out-dir", type=pathlib.Path, default=pathlib.Path("artifacts/allocation-ratchet/runs"))
    parser.add_argument("--output", type=pathlib.Path, default=pathlib.Path("artifacts/allocation-ratchet.md"))
    parser.add_argument(
        "--scenarios",
        nargs="+",
        default=None,
        help="override the scenarios discovered from the runner (default: all)",
    )
    parser.add_argument(
        "--canary-test",
        action="store_true",
        help="run the deliberate allocation canary and return nonzero if the gate misses it",
    )
    parser.add_argument(
        "--approved-refresh",
        action="store_true",
        help="reviewed PR override: report regressions/missing scenarios as escalating warnings",
    )
    args = parser.parse_args(argv)
    if args.canary_test:
        return run_canary(args.dll, args.out_dir)
    try:
        scenarios = args.scenarios or discover_scenarios(args.dll)
        results = {
            scenario: measure(args.dll, scenario, args.out_dir)
            for scenario in scenarios
        }
        failures, statuses, warnings = evaluate(
            args.budget_file,
            results,
            require_complete_scenarios=args.scenarios is None,
        )
        retry_scenarios = {
            scenario
            for scenario, (status, _) in statuses.items()
            if status == "REGRESSION"
        }
        for scenario in sorted(retry_scenarios):
            # A one-off runtime allocation on a busy host must not fail a
            # deterministic gate; a real regression reproduces and the median
            # remains above budget.
            results[scenario] = measure_median(args.dll, scenario, args.out_dir)
        if retry_scenarios:
            failures, statuses, warnings = evaluate(
                args.budget_file,
                results,
                require_complete_scenarios=args.scenarios is None,
            )
    except Exception as error:  # noqa: BLE001 - surface runner failures clearly
        print(f"allocation measurement failed: {error}", file=sys.stderr)
        return 1
    overrides: list[str] = []
    if args.approved_refresh and failures:
        failures, overrides = partition_refresh_failures(failures, statuses)
        for failure in overrides:
            print(
                f"::warning::Approved performance-budget refresh override: {failure}"
            )
    write_report(
        args.output,
        args.budget_file,
        results,
        statuses,
        failures,
        overrides,
    )
    print(args.output.read_text(encoding="utf-8"), end="")
    if warnings:
        print(
            f"::warning::{warnings} scenario(s) have changed runtime or workload provenance; "
            "the accepted main instruction-count run must refresh the budget explicitly."
        )
    print(f"Wrote {args.output}")
    return 1 if failures else 0


def self_test() -> int:
    failures: list[str] = []
    provenance = {
        "runtimeVersion": "10.0.1",
        "frameworkDescription": ".NET 10.0.1",
        "processArchitecture": "X64",
        "runtimeIdentifier": "linux-x64",
    }
    budget, _ = BUDGET.advance_budget(
        BUDGET.empty_budget(),
        {
            "ExecIncr": {
                "workloadHash": "work",
                "excludedMethods": [],
                "quietInstructions": 1500,
                "totalInstructions": 1500,
                "nativeInstructions": 500,
                "allocatedBytes": 128,
            }
        },
        provenance,
    )
    payload = {
        "workloadHash": "work",
        "allocatedBytes": 128,
        **provenance,
        "resultSchema": 2,
    }
    import tempfile

    with tempfile.TemporaryDirectory() as directory:
        path = pathlib.Path(directory) / "budget.json"
        BUDGET.write_budget(path, budget)
        failures_list, statuses, warnings = evaluate(path, {"ExecIncr": payload})
        if failures_list or warnings or statuses["ExecIncr"][0] != "PASS":
            failures.append("matching allocation must pass")
        canary = dict(payload, allocatedBytes=256)
        failures_list, statuses, _ = evaluate(path, {"ExecIncr": canary})
        if not failures_list or statuses["ExecIncr"][0] != "REGRESSION":
            failures.append("canary allocation must be rejected")
        payload_within = dict(payload, allocatedBytes=160)
        failures_list, statuses, _ = evaluate(path, {"ExecIncr": payload_within})
        if failures_list or statuses["ExecIncr"][0] != "PASS":
            failures.append("allocation within 64 B must pass")
        changed_workload = dict(payload, workloadHash="different")
        failures_list, statuses, warnings = evaluate(path, {"ExecIncr": changed_workload})
        if not failures_list or statuses["ExecIncr"][0] != "PROVENANCE-MISMATCH":
            failures.append("changed workload provenance must fail closed")
        changed_workload_regression = dict(
            payload, workloadHash="different", allocatedBytes=256
        )
        failures_list, statuses, _ = evaluate(
            path, {"ExecIncr": changed_workload_regression}
        )
        if not failures_list or statuses["ExecIncr"][0] != "REGRESSION":
            failures.append("changed workload must still fail a real allocation regression")
        missing_provenance = {
            key: value
            for key, value in payload.items()
            if key
            not in (
                "runtimeVersion",
                "frameworkDescription",
                "processArchitecture",
                "runtimeIdentifier",
                "resultSchema",
            )
        }
        failures_list, statuses, warnings = evaluate(
            path, {"ExecIncr": missing_provenance}
        )
        if not failures_list or statuses["ExecIncr"][0] != "PROVENANCE-MISMATCH":
            failures.append("missing provenance must fail closed")
        changed_runtime = dict(payload, runtimeVersion="10.0.2")
        failures_list, statuses, warnings = evaluate(path, {"ExecIncr": changed_runtime})
        if not failures_list or statuses["ExecIncr"][0] != "PROVENANCE-MISMATCH":
            failures.append("changed runtime provenance must fail closed")
        failures_list, statuses, _ = evaluate(path, {"Other": payload})
        if not failures_list or statuses["ExecIncr"][0] != "MISSING":
            failures.append("accepted budget scenarios omitted from results must fail")
        new_missing_allocation = {
            "workloadHash": "new-work",
            **provenance,
            "resultSchema": 2,
        }
        failures_list, statuses, _ = evaluate(
            path,
            {"NewScenario": new_missing_allocation},
            require_complete_scenarios=False,
        )
        if (
            not failures_list
            or statuses["NewScenario"][0] != "MISSING-ALLOCATION"
        ):
            failures.append("new scenarios without an allocation measurement must fail")
        failures_list, statuses, _ = evaluate(
            path,
            {"ExecIncr": payload},
            require_complete_scenarios=False,
        )
        if failures_list or statuses["ExecIncr"][0] not in ("PASS", "IMPROVEMENT"):
            failures.append("explicitly selected scenarios must not require omitted budget rows")
        invalid_allocation = dict(payload, allocatedBytes=-1)
        failures_list, statuses, _ = evaluate(path, {"ExecIncr": invalid_allocation})
        if not failures_list or statuses["ExecIncr"][0] != "REGRESSION":
            failures.append("negative allocation measurements must fail")
        missing_measurement = dict(payload, allocatedBytes=None)
        failures_list, statuses, _ = evaluate(path, {"ExecIncr": missing_measurement})
        hard, overrides = partition_refresh_failures(failures_list, statuses)
        if len(hard) != 1 or overrides:
            failures.append("approved refreshes must not waive missing measurements")
        changed = dict(payload, workloadHash="different")
        failures_list, statuses, _ = evaluate(path, {"ExecIncr": changed})
        hard, overrides = partition_refresh_failures(failures_list, statuses)
        if hard or len(overrides) != 1:
            failures.append("approved refreshes may override stable provenance changes")
        missing = pathlib.Path(directory) / "missing.json"
        failures_list, statuses, _ = evaluate(missing, {"ExecIncr": payload})
        if failures_list or statuses["ExecIncr"][0] != "BOOTSTRAP":
            failures.append("missing budget branch must bootstrap")
        bootstrap_missing = {
            key: value
            for key, value in payload.items()
            if key != "allocatedBytes"
        }
        failures_list, statuses, _ = evaluate(
            missing, {"ExecIncr": bootstrap_missing}
        )
        if (
            not failures_list
            or statuses["ExecIncr"][0] != "MISSING-ALLOCATION"
        ):
            failures.append("bootstrap measurements must validate allocations first")
        bootstrap_no_provenance = {
            key: value
            for key, value in payload.items()
            if key
            not in (
                "runtimeVersion",
                "frameworkDescription",
                "processArchitecture",
                "runtimeIdentifier",
                "resultSchema",
            )
        }
        failures_list, statuses, _ = evaluate(
            missing, {"ExecIncr": bootstrap_no_provenance}
        )
        if (
            not failures_list
            or statuses["ExecIncr"][0] != "PROVENANCE-MISMATCH"
        ):
            failures.append("bootstrap measurements must validate provenance first")
    for failure in failures:
        print(f"FAIL {failure}", file=sys.stderr)
    print(f"allocation-ratchet self-test: {len(failures)} failures")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
