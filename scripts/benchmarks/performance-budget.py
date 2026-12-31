#!/usr/bin/env python3
"""Monotonic, provenance-checked performance budgets for saved NovaSharp scenario results.

The budget file is the accepted self-ratchet for deterministic callgrind
instructions and deterministic managed allocations. Each scenario stores its
own runtime provenance, workload hash, noise-method exclusion set, and caps.
A passing main run may lower a cap, but never raises one: regressions within
tolerance leave the accepted cap unchanged so repeated small regressions
accumulate until the gate rejects them. Changing the runtime, runner
architecture, protocol, or a scenario's workload requires an explicit reviewed
refresh; raising a cap during that refresh requires ``accept_regression``.
"""

from __future__ import annotations

import argparse
import copy
import json
import pathlib
import statistics
import sys
from collections.abc import Mapping, Sequence
from typing import Any

SCHEMA = "novasharp.performance-budget.v1"
PROTOCOL = {
    "id": "callgrind-quiet-v1",
    "scenarioResultSchema": 2,
    "jit": "tiering-off,pgo-off,optional-relocs-off",
}
PROVENANCE_KEYS = (
    "runtimeVersion",
    "frameworkDescription",
    "processArchitecture",
    "runtimeIdentifier",
)
ALLOCATION_ABSOLUTE_TOLERANCE = 64
ALLOCATION_RELATIVE_TOLERANCE = 0.001
DEFAULT_INSTRUCTION_TOLERANCE = 0.005
# Native instructions cover runtime startup and JIT-compiler work outside
# attributed JIT methods. Their absolute count shifts with host CPU features and
# fleet state even for identical binaries, so the cross-run budget allows 5%
# drift. The same-run A/B native gate keeps the tight (~1%) JIT-growth check.
DEFAULT_NATIVE_TOLERANCE = 0.05


def empty_budget(provenance: Mapping[str, Any] | None = None) -> dict[str, Any]:
    _ = provenance
    return {
        "schema": SCHEMA,
        "protocol": copy.deepcopy(PROTOCOL),
        "scenarios": {},
    }


def load_budget(path: pathlib.Path) -> dict[str, Any]:
    if not path.exists():
        return empty_budget()
    payload = json.loads(path.read_text(encoding="utf-8"))
    validate_budget(payload)
    return payload


def validate_provenance(provenance: Any, context: str) -> None:
    if not isinstance(provenance, dict):
        raise ValueError(f"{context} is missing provenance")
    for key in PROVENANCE_KEYS:
        if not isinstance(provenance.get(key), str) or not provenance[key]:
            raise ValueError(f"{context} is missing provenance.{key}")


def validate_budget(payload: Any) -> None:
    if not isinstance(payload, dict):
        raise ValueError("performance budget must be a JSON object")
    if payload.get("schema") != SCHEMA:
        raise ValueError(f"unsupported performance budget schema {payload.get('schema')!r}")
    if not isinstance(payload.get("protocol"), dict):
        raise ValueError("performance budget is missing its protocol")
    scenarios = payload.get("scenarios")
    if not isinstance(scenarios, dict):
        raise ValueError("performance budget is missing its scenarios")
    for name, entry in scenarios.items():
        if not isinstance(entry, dict):
            raise ValueError(f"scenario {name!r} budget must be an object")
        if not isinstance(entry.get("workloadHash"), str) or not entry["workloadHash"]:
            raise ValueError(f"scenario {name!r} budget is missing its workload hash")
        if not isinstance(entry.get("protocol"), dict):
            raise ValueError(f"scenario {name!r} budget is missing its protocol provenance")
        validate_provenance(entry.get("provenance"), f"scenario {name!r} budget")
        excluded = entry.get("excludedMethods")
        if not isinstance(excluded, list) or any(
            not isinstance(method, str) for method in excluded
        ):
            raise ValueError(f"scenario {name!r} budget has invalid excludedMethods")
        for metric in (
            "quietInstructions",
            "totalInstructions",
            "nativeInstructions",
        ):
            if not isinstance(entry.get(metric), int) or isinstance(entry.get(metric), bool):
                raise ValueError(f"scenario {name!r} budget is missing integer {metric}")
        allocated = entry.get("allocatedBytes")
        if (
            not isinstance(allocated, int)
            or isinstance(allocated, bool)
            or allocated < 0
        ):
            raise ValueError(
                f"scenario {name!r} budget must have a nonnegative integer allocatedBytes cap"
            )


def write_budget(path: pathlib.Path, budget: Mapping[str, Any]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(
        json.dumps(budget, indent=2, sort_keys=True) + "\n",
        encoding="utf-8",
    )


def result_provenance(payload: Mapping[str, Any]) -> dict[str, str] | None:
    """Extract the runtime provenance carried by a scenario result, if present."""
    provenance: dict[str, str] = {}
    for key in PROVENANCE_KEYS:
        value = payload.get(key)
        if not isinstance(value, str) or not value:
            return None
        provenance[key] = value
    if payload.get("resultSchema") != PROTOCOL["scenarioResultSchema"]:
        return None
    return provenance


def result_workload_hash(payload: Mapping[str, Any]) -> str | None:
    value = payload.get("workloadHash")
    if isinstance(value, str) and value:
        return value
    return None


def protocol_mismatches(entry: Mapping[str, Any]) -> list[str]:
    mismatches: list[str] = []
    protocol = entry.get("protocol") or {}
    for key, expected in PROTOCOL.items():
        if protocol.get(key) != expected:
            mismatches.append(f"protocol.{key} {protocol.get(key)!r} != {expected!r}")
    return mismatches


def provenance_mismatches(
    entry: Mapping[str, Any] | None, observed: Mapping[str, Any] | None
) -> list[str]:
    if observed is None:
        return ["candidate result has no runtime provenance"]
    if entry is None:
        return []
    recorded = entry.get("provenance") or {}
    mismatches: list[str] = []
    for key in PROVENANCE_KEYS:
        if recorded.get(key) != observed.get(key):
            mismatches.append(
                f"runtime.{key} {recorded.get(key)!r} != {observed.get(key)!r}"
            )
    return mismatches


def allocation_tolerance(budget_bytes: int) -> int:
    return max(
        ALLOCATION_ABSOLUTE_TOLERANCE,
        int(budget_bytes * ALLOCATION_RELATIVE_TOLERANCE),
    )


def quiet_measurement(
    observation: Mapping[str, Any], excluded_methods: Sequence[str] | None
) -> int | None:
    """Quiet instruction count using a fixed exclusion set, or fallback scalar."""
    candidate_runs = observation.get("candidateRuns")
    excluded = set(excluded_methods or ())
    if isinstance(candidate_runs, Sequence) and not isinstance(candidate_runs, (str, bytes)):
        sums = [
            sum(
                int(value)
                for name, value in run.items()
                if name not in excluded
            )
            for run in candidate_runs
            if isinstance(run, Mapping)
        ]
        if sums:
            return int(statistics.median(sums))
    quiet = observation.get("quietInstructions")
    if isinstance(quiet, (int, float)) and not isinstance(quiet, bool):
        return int(quiet)
    return None


def evaluate_budget(
    budget: Mapping[str, Any],
    scenario: str,
    observed: Mapping[str, Any],
    provenance: Mapping[str, Any] | None,
    instruction_tolerance: float = DEFAULT_INSTRUCTION_TOLERANCE,
    native_tolerance: float = DEFAULT_NATIVE_TOLERANCE,
    check_provenance: bool = True,
) -> tuple[str, str | None]:
    """Compare one scenario observation against the accepted monotonic budget.

    Native instructions use a wider tolerance than JIT-attributed quiet/total
    instructions because non-JIT runtime and JIT-compiler work shifts across
    hosts even for identical binaries.
    """
    entry = (budget.get("scenarios") or {}).get(scenario)
    if entry is None:
        return "NEW", None
    if check_provenance:
        protocol_issues = protocol_mismatches(entry)
        if protocol_issues:
            return "PROVENANCE-MISMATCH", "; ".join(protocol_issues)
        mismatches = provenance_mismatches(entry, provenance)
        if mismatches:
            return "PROVENANCE-MISMATCH", "; ".join(mismatches)
        observed_hash = observed.get("workloadHash")
        if observed_hash != entry.get("workloadHash"):
            return (
                "PROVENANCE-MISMATCH",
                f"scenario workloadHash {observed_hash!r} != accepted {entry.get('workloadHash')!r}",
            )
    total = observed.get("totalInstructions")
    if total is not None and total > entry["totalInstructions"] * (1.0 + instruction_tolerance):
        return (
            "REGRESSION",
            f"total instructions {total:,.0f} exceed budget {entry['totalInstructions']:,} by more than {instruction_tolerance:.4%}",
        )
    native = observed.get("nativeInstructions")
    if native is not None and native > entry["nativeInstructions"] * (1.0 + native_tolerance):
        return (
            "REGRESSION",
            f"native instructions {native:,.0f} exceed budget {entry['nativeInstructions']:,} by more than {native_tolerance:.4%}",
        )
    quiet = quiet_measurement(observed, entry.get("excludedMethods"))
    if (
        quiet is not None
        and quiet > entry["quietInstructions"] * (1.0 + instruction_tolerance)
    ):
        return (
            "REGRESSION",
            f"quiet instructions {quiet:,.0f} exceed budget {entry['quietInstructions']:,} using the accepted exclusion set",
        )
    accepted_allocation = entry.get("allocatedBytes")
    observed_allocation = observed.get("allocatedBytes")
    if accepted_allocation is not None and observed_allocation is not None:
        allowance = allocation_tolerance(accepted_allocation)
        if observed_allocation > accepted_allocation + allowance:
            return (
                "REGRESSION",
                f"allocated {observed_allocation:,} B exceed budget {accepted_allocation:,} B by more than {allowance:,} B",
            )
    lower = False
    for metric in ("totalInstructions", "nativeInstructions"):
        value = observed.get(metric)
        if value is not None and value < entry[metric]:
            lower = True
    if quiet is not None and quiet < entry["quietInstructions"]:
        lower = True
    if (
        observed_allocation is not None
        and accepted_allocation is not None
        and observed_allocation < accepted_allocation
    ):
        lower = True
    return ("IMPROVEMENT" if lower else "PASS"), None


def _new_entry(
    observation: Mapping[str, Any],
    provenance: Mapping[str, Any],
    workload_hash: str,
    fallback_allocation: int | None = None,
) -> dict[str, Any]:
    excluded = sorted(
        str(method) for method in (observation.get("excludedMethods") or [])
    )
    quiet = quiet_measurement(observation, excluded)
    total = observation.get("totalInstructions")
    native = observation.get("nativeInstructions")
    allocation = observation.get("allocatedBytes")
    if allocation is None:
        allocation = fallback_allocation
    if quiet is None or total is None or native is None:
        raise ValueError("cannot initialize a budget without instruction metrics")
    if allocation is None:
        raise ValueError("cannot initialize a budget without a valid allocation measurement")
    return {
        "protocol": copy.deepcopy(PROTOCOL),
        "provenance": dict(provenance),
        "workloadHash": workload_hash,
        "excludedMethods": excluded,
        "quietInstructions": int(quiet),
        "totalInstructions": int(total),
        "nativeInstructions": int(native),
        "allocatedBytes": int(allocation),
    }


def advance_budget(
    budget: Mapping[str, Any],
    observations: Mapping[str, Mapping[str, Any]],
    provenance: Mapping[str, Any] | None,
    allow_provenance_change: bool = False,
    accept_regression: bool = False,
) -> tuple[dict[str, Any], list[str]]:
    """Return a monotonic budget update and the human-readable changes.

    Budgets only tighten during normal passing runs. A first observation for a
    new scenario is added; runtime/workload changes require
    ``allow_provenance_change`` and may not raise caps unless
    ``accept_regression`` is explicitly set. Unobserved scenarios keep their
    own provenance and caps unchanged.
    """
    changes: list[str] = []
    if not provenance:
        raise ValueError("cannot advance a budget without candidate provenance")
    validate_provenance(provenance, "candidate")
    updated = copy.deepcopy(dict(budget))
    updated["schema"] = SCHEMA
    scenarios = updated.setdefault("scenarios", {})
    for scenario, observed in observations.items():
        workload_hash = observed.get("workloadHash")
        if not isinstance(workload_hash, str) or not workload_hash:
            continue
        entry = scenarios.get(scenario)
        if entry is None:
            scenarios[scenario] = _new_entry(observed, provenance, workload_hash)
            changes.append(f"{scenario}: initialized budget")
            continue
        prov_changed = entry.get("provenance") != provenance
        hash_changed = entry.get("workloadHash") != workload_hash
        protocol_changed = entry.get("protocol") != PROTOCOL
        if accept_regression:
            replacement = _new_entry(
                observed,
                provenance,
                workload_hash,
                fallback_allocation=entry.get("allocatedBytes"),
            )
            scenarios[scenario] = replacement
            changes.append(f"{scenario}: accepted refreshed budget")
            continue
        if prov_changed or hash_changed or protocol_changed:
            if not allow_provenance_change:
                raise ValueError(
                    f"{scenario}: provenance, workload hash, or protocol changed"
                )
            metric_status, reason = evaluate_budget(
                updated,
                scenario,
                observed,
                provenance,
                check_provenance=False,
            )
            if metric_status == "REGRESSION":
                raise ValueError(
                    f"{scenario}: provenance refresh would raise a cap ({reason}); "
                    "pass accept_regression to accept it"
                )
            entry["provenance"] = dict(provenance)
            entry["workloadHash"] = workload_hash
            entry["protocol"] = copy.deepcopy(PROTOCOL)
            changes.append(
                f"{scenario}: refreshed provenance or protocol without raising caps"
            )
        quiet = quiet_measurement(observed, entry.get("excludedMethods"))
        metrics: dict[str, int | None] = {
            "quietInstructions": quiet,
            "totalInstructions": (
                int(observed["totalInstructions"])
                if observed.get("totalInstructions") is not None
                else None
            ),
            "nativeInstructions": (
                int(observed["nativeInstructions"])
                if observed.get("nativeInstructions") is not None
                else None
            ),
        }
        for metric, value in metrics.items():
            if value is None:
                continue
            current = entry[metric]
            if value < current:
                entry[metric] = value
                changes.append(f"{scenario}: tightened {metric} {current:,} -> {value:,}")
        allocation = observed.get("allocatedBytes")
        current_allocation = entry.get("allocatedBytes")
        if allocation is not None and (
            current_allocation is None or allocation < current_allocation
        ):
            entry["allocatedBytes"] = int(allocation)
            changes.append(
                f"{scenario}: tightened allocatedBytes {current_allocation} -> {int(allocation):,}"
            )
    if all(entry.get("protocol") == PROTOCOL for entry in scenarios.values()):
        updated["protocol"] = copy.deepcopy(PROTOCOL)
    return updated, changes


def prune_scenarios(
    budget: Mapping[str, Any], allowed_scenarios: Sequence[str]
) -> tuple[dict[str, Any], list[str]]:
    """Remove budget entries for scenarios absent from the explicit universe."""
    updated = copy.deepcopy(dict(budget))
    scenarios = updated.setdefault("scenarios", {})
    allowed = set(allowed_scenarios)
    changes: list[str] = []
    for scenario in sorted(set(scenarios) - allowed):
        del scenarios[scenario]
        changes.append(f"{scenario}: removed retired scenario")
    return updated, changes


def self_test() -> int:
    failures: list[str] = []
    provenance = {
        "runtimeVersion": "10.0.1",
        "frameworkDescription": ".NET 10.0.1",
        "processArchitecture": "X64",
        "runtimeIdentifier": "linux-x64",
    }
    runs = [
        {"Steady": 1000, "Hot": 500},
        {"Steady": 1001, "Hot": 500},
        {"Steady": 1000, "Hot": 500},
        {"Steady": 1000, "Hot": 500},
    ]
    observation = {
        "workloadHash": "abc",
        "excludedMethods": [],
        "candidateRuns": runs,
        "totalInstructions": 1500,
        "nativeInstructions": 500,
        "allocatedBytes": 128,
    }
    budget, _ = advance_budget(empty_budget(), {"ExecIncr": observation}, provenance)
    entry = budget["scenarios"]["ExecIncr"]
    if entry["quietInstructions"] != 1500 or entry["totalInstructions"] != 1500:
        failures.append("first acceptance must initialize the budget")
    if entry.get("protocol") != PROTOCOL:
        failures.append("first acceptance must initialize per-scenario protocol provenance")
    missing_cap = copy.deepcopy(budget)
    missing_cap["scenarios"]["ExecIncr"]["allocatedBytes"] = None
    try:
        validate_budget(missing_cap)
        failures.append("budget validation must reject a missing allocation cap")
    except ValueError:
        pass
    status, _ = evaluate_budget(budget, "ExecIncr", observation, provenance)
    if status != "PASS":
        failures.append("identical observation must pass")
    worse = dict(observation, totalInstructions=1504)
    status, _ = evaluate_budget(budget, "ExecIncr", worse, provenance)
    if status != "PASS":
        failures.append("within-tolerance instruction drift must pass for now")
    updated, changes = advance_budget(budget, {"ExecIncr": worse}, provenance)
    if updated["scenarios"]["ExecIncr"]["totalInstructions"] != 1500:
        failures.append("a worse passing run must not raise the budget")
    if changes:
        failures.append("a worse passing run must not report a budget change")
    better = dict(observation, totalInstructions=1200, allocatedBytes=64)
    updated, _ = advance_budget(budget, {"ExecIncr": better}, provenance)
    if updated["scenarios"]["ExecIncr"]["totalInstructions"] != 1200:
        failures.append("a better run must tighten the budget")
    if updated["scenarios"]["ExecIncr"]["allocatedBytes"] != 64:
        failures.append("a lower allocation must tighten the allocation budget")
    regressed = dict(observation, totalInstructions=1600)
    status, reason = evaluate_budget(budget, "ExecIncr", regressed, provenance)
    if status != "REGRESSION" or "total instructions" not in (reason or ""):
        failures.append("an instruction regression above tolerance must fail")
    host_native_drift = dict(observation, nativeInstructions=520)
    status, _ = evaluate_budget(budget, "ExecIncr", host_native_drift, provenance)
    if status != "PASS":
        failures.append("native host drift inside the budget tolerance must pass")
    native_regressed = dict(
        observation,
        nativeInstructions=int(
            observation["nativeInstructions"] * (1.0 + DEFAULT_NATIVE_TOLERANCE)
        )
        + 1,
    )
    status, reason = evaluate_budget(
        budget, "ExecIncr", native_regressed, provenance
    )
    if status != "REGRESSION" or "native instructions" not in (reason or ""):
        failures.append("a native instruction regression above tolerance must fail")

    # A fixed accepted exclusion set makes the quiet cap stable across run masks.
    noisy_observation = dict(
        observation,
        excludedMethods=["Hot"],
        candidateRuns=[
            {"Steady": 1000, "Hot": 900},
            {"Steady": 1000, "Hot": 900},
            {"Steady": 1000, "Hot": 900},
            {"Steady": 1000, "Hot": 900},
        ],
    )
    quiet_budget, _ = advance_budget(
        empty_budget(), {"ExecIncr": noisy_observation}, provenance
    )
    if quiet_budget["scenarios"]["ExecIncr"]["quietInstructions"] != 1000:
        failures.append("quiet budget must use the recorded exclusion set")
    stable_now = dict(
        noisy_observation,
        excludedMethods=[],
        candidateRuns=[{"Steady": 1000, "Hot": 1100} for _ in range(4)],
    )
    status, _ = evaluate_budget(quiet_budget, "ExecIncr", stable_now, provenance)
    if status != "PASS":
        failures.append(
            "a changed run-time noise mask must not change the quiet budget comparison"
        )
    quiet_regression = dict(
        noisy_observation,
        totalInstructions=1500,
        candidateRuns=[{"Steady": 1010, "Hot": 1100} for _ in range(4)],
    )
    status, reason = evaluate_budget(
        quiet_budget, "ExecIncr", quiet_regression, provenance
    )
    if status != "REGRESSION" or "quiet instructions" not in (reason or ""):
        failures.append("a quiet regression with rising total must fail")
    quiet_transfer = dict(
        noisy_observation,
        totalInstructions=1400,
        candidateRuns=[{"Steady": 1010, "Hot": 900} for _ in range(4)],
    )
    status, _ = evaluate_budget(quiet_budget, "ExecIncr", quiet_transfer, provenance)
    if status != "REGRESSION":
        failures.append("quiet cap must be enforced independently of total instructions")
    status, _ = evaluate_budget(
        quiet_budget, "ExecIncr", stable_now, provenance, check_provenance=False
    )
    if status != "PASS":
        failures.append("check_provenance=False must skip provenance but keep caps")

    protocol_changed_budget = copy.deepcopy(budget)
    protocol_changed_budget["protocol"]["id"] = "changed-protocol"
    protocol_changed_budget["scenarios"]["ExecIncr"]["protocol"]["id"] = (
        "changed-protocol"
    )
    status, _ = evaluate_budget(
        protocol_changed_budget, "ExecIncr", observation, provenance
    )
    if status != "PROVENANCE-MISMATCH":
        failures.append("a changed protocol must fail provenance")
    status, _ = evaluate_budget(
        protocol_changed_budget,
        "ExecIncr",
        regressed,
        provenance,
        check_provenance=False,
    )
    if status != "REGRESSION":
        failures.append("protocol refresh must still enforce accepted caps")

    allocation_regressed = dict(observation, allocatedBytes=256)
    status, reason = evaluate_budget(budget, "ExecIncr", allocation_regressed, provenance)
    if status != "REGRESSION" or "allocated" not in (reason or ""):
        failures.append("an allocation regression above tolerance must fail")
    allocation_within = dict(observation, allocatedBytes=160)
    status, _ = evaluate_budget(budget, "ExecIncr", allocation_within, provenance)
    if status != "PASS":
        failures.append("an allocation delta within 64 B must pass")

    workload_changed = dict(observation, workloadHash="def")
    status, _ = evaluate_budget(budget, "ExecIncr", workload_changed, provenance)
    if status != "PROVENANCE-MISMATCH":
        failures.append("a changed workload hash must fail provenance")
    try:
        advance_budget(budget, {"ExecIncr": workload_changed}, provenance)
        failures.append("a changed workload hash must require explicit refresh")
    except ValueError:
        pass
    refreshed, _ = advance_budget(
        budget,
        {"ExecIncr": workload_changed},
        provenance,
        allow_provenance_change=True,
    )
    if refreshed["scenarios"]["ExecIncr"]["workloadHash"] != "def":
        failures.append("an explicit refresh must accept the new workload hash")
    changed_raising = dict(regressed, workloadHash="def")
    try:
        advance_budget(
            budget,
            {"ExecIncr": changed_raising},
            provenance,
            allow_provenance_change=True,
        )
        failures.append("provenance refresh must not raise a cap without accept_regression")
    except ValueError:
        pass

    raised, raised_changes = advance_budget(
        budget,
        {"ExecIncr": regressed},
        provenance,
        accept_regression=True,
    )
    if raised["scenarios"]["ExecIncr"]["totalInstructions"] != 1600 or not raised_changes:
        failures.append("an explicit reviewed regression acceptance must raise the budget")

    no_allocation = {
        key: value for key, value in observation.items() if key != "allocatedBytes"
    }
    preserved, _ = advance_budget(
        budget,
        {"ExecIncr": no_allocation},
        provenance,
        accept_regression=True,
    )
    if preserved["scenarios"]["ExecIncr"]["allocatedBytes"] != 128:
        failures.append("refresh with missing allocation must preserve the accepted cap")
    try:
        advance_budget(
            budget,
            {"NewScenario": no_allocation},
            provenance,
        )
        failures.append("a new scenario must not initialize an allocation cap without a measurement")
    except ValueError:
        pass
    pruned, pruned_changes = prune_scenarios(budget, [])
    if pruned["scenarios"] or not any(
        "removed retired scenario" in change for change in pruned_changes
    ):
        failures.append("explicit refresh must be able to retire budget scenarios")

    runtime_changed = dict(provenance, runtimeVersion="10.0.2")
    status, _ = evaluate_budget(budget, "ExecIncr", observation, runtime_changed)
    if status != "PROVENANCE-MISMATCH":
        failures.append("a runtime change must fail provenance")
    try:
        advance_budget(budget, {"ExecIncr": observation}, runtime_changed)
        failures.append("a runtime change must require explicit refresh")
    except ValueError:
        pass
    partial_budget, _ = advance_budget(
        budget,
        {"Other": dict(observation, workloadHash="other", candidateRuns=runs)},
        provenance,
    )
    changed_protocol = copy.deepcopy(partial_budget)
    changed_protocol["protocol"]["id"] = "legacy-protocol"
    for entry in changed_protocol["scenarios"].values():
        entry["protocol"]["id"] = "legacy-protocol"
    partial_protocol, _ = advance_budget(
        changed_protocol,
        {"ExecIncr": observation},
        provenance,
        allow_provenance_change=True,
    )
    if partial_protocol["scenarios"]["ExecIncr"]["protocol"] != PROTOCOL:
        failures.append("protocol refresh must update the observed scenario")
    if partial_protocol["scenarios"]["Other"]["protocol"] != changed_protocol[
        "scenarios"
    ]["Other"]["protocol"]:
        failures.append("protocol refresh must leave unobserved scenario protocol untouched")
    if partial_protocol["protocol"] != changed_protocol["protocol"]:
        failures.append("partial protocol refresh must not relabel the global protocol")
    protocol_refreshed, _ = advance_budget(
        partial_protocol,
        {
            "Other": dict(observation, workloadHash="other", candidateRuns=runs),
        },
        provenance,
        allow_provenance_change=True,
    )
    if protocol_refreshed["protocol"] != PROTOCOL:
        failures.append("a full observation refresh must update the global protocol")
    reset, _ = advance_budget(
        partial_budget,
        {"ExecIncr": observation},
        runtime_changed,
        allow_provenance_change=True,
    )
    if reset["scenarios"]["ExecIncr"]["provenance"]["runtimeVersion"] != "10.0.2":
        failures.append("explicit refresh must record new per-scenario provenance")
    if reset["scenarios"]["Other"]["provenance"]["runtimeVersion"] != "10.0.1":
        failures.append("partial provenance refresh must leave unobserved provenance untouched")
    new_status, _ = evaluate_budget(budget, "NewScenario", observation, provenance)
    if new_status != "NEW":
        failures.append("a new scenario must be reported as unbudgeted")
    for failure in failures:
        print(f"FAIL {failure}", file=sys.stderr)
    print(f"performance-budget self-test: {len(failures)} failures")
    return 1 if failures else 0


def main(argv: Sequence[str]) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--self-test", action="store_true")
    args = parser.parse_args(argv)
    if args.self_test:
        return self_test()
    parser.error("only --self-test is supported; instruction-deltas.py owns integration")
    return 2


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
