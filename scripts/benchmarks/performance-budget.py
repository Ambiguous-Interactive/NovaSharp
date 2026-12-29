#!/usr/bin/env python3
"""Monotonic, provenance-checked performance budgets for saved NovaSharp scenario results.

The budget file is the accepted self-ratchet for deterministic callgrind
instructions and deterministic managed allocations. A passing main run may
lower a budget, but never raises one: regressions within tolerance leave the
accepted budget unchanged so repeated small regressions accumulate until the
gate rejects them. Changing the runtime, runner architecture, protocol, or a
scenario's workload hash requires an explicit reviewed refresh.
"""

from __future__ import annotations

import argparse
import copy
import json
import pathlib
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
DEFAULT_NATIVE_TOLERANCE = 0.01
METRIC_KEYS = (
    "quietInstructions",
    "totalInstructions",
    "nativeInstructions",
    "allocatedBytes",
)


def empty_budget(provenance: Mapping[str, Any] | None = None) -> dict[str, Any]:
    return {
        "schema": SCHEMA,
        "protocol": copy.deepcopy(PROTOCOL),
        "provenance": dict(provenance or {}),
        "scenarios": {},
    }


def load_budget(path: pathlib.Path) -> dict[str, Any]:
    if not path.exists():
        return empty_budget()
    payload = json.loads(path.read_text(encoding="utf-8"))
    validate_budget(payload)
    return payload


def validate_budget(payload: Any) -> None:
    if not isinstance(payload, dict):
        raise ValueError("performance budget must be a JSON object")
    if payload.get("schema") != SCHEMA:
        raise ValueError(f"unsupported performance budget schema {payload.get('schema')!r}")
    if not isinstance(payload.get("protocol"), dict):
        raise ValueError("performance budget is missing its protocol")
    if not isinstance(payload.get("provenance"), dict):
        raise ValueError("performance budget is missing its provenance")
    scenarios = payload.get("scenarios")
    if not isinstance(scenarios, dict):
        raise ValueError("performance budget is missing its scenarios")
    for name, entry in scenarios.items():
        if not isinstance(entry, dict):
            raise ValueError(f"scenario {name!r} budget must be an object")
        if not isinstance(entry.get("workloadHash"), str) or not entry["workloadHash"]:
            raise ValueError(f"scenario {name!r} budget is missing its workload hash")
        for metric in METRIC_KEYS[:3]:
            if not isinstance(entry.get(metric), int) or isinstance(entry.get(metric), bool):
                raise ValueError(f"scenario {name!r} budget is missing integer {metric}")
        allocated = entry.get("allocatedBytes")
        if allocated is not None and (
            not isinstance(allocated, int) or isinstance(allocated, bool)
        ):
            raise ValueError(f"scenario {name!r} budget has invalid allocatedBytes")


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


def protocol_mismatches(budget: Mapping[str, Any]) -> list[str]:
    mismatches: list[str] = []
    protocol = budget.get("protocol") or {}
    for key, expected in PROTOCOL.items():
        if protocol.get(key) != expected:
            mismatches.append(f"protocol.{key} {protocol.get(key)!r} != {expected!r}")
    return mismatches


def provenance_mismatches(
    budget: Mapping[str, Any], observed: Mapping[str, Any] | None
) -> list[str]:
    mismatches = protocol_mismatches(budget)
    if observed is None:
        return mismatches + ["candidate result has no runtime provenance"]
    recorded = budget.get("provenance") or {}
    if not recorded:
        # An empty accepted budget is a bootstrap; the first accepted run fills it.
        return mismatches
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


def evaluate_budget(
    budget: Mapping[str, Any],
    scenario: str,
    observed: Mapping[str, Any],
    provenance: Mapping[str, Any] | None,
    instruction_tolerance: float = DEFAULT_INSTRUCTION_TOLERANCE,
    native_tolerance: float = DEFAULT_NATIVE_TOLERANCE,
) -> tuple[str, str | None]:
    """Compare one scenario observation against the accepted monotonic budget."""
    mismatches = provenance_mismatches(budget, provenance)
    if mismatches:
        return "PROVENANCE-MISMATCH", "; ".join(mismatches)
    entry = (budget.get("scenarios") or {}).get(scenario)
    if entry is None:
        return "NEW", None
    observed_hash = observed.get("workloadHash")
    if observed_hash != entry.get("workloadHash"):
        return (
            "PROVENANCE-MISMATCH",
            f"scenario workloadHash {observed_hash!r} != accepted {entry.get('workloadHash')!r}",
        )
    quiet = observed.get("quietInstructions")
    if quiet is not None and quiet > entry["quietInstructions"] * (1.0 + instruction_tolerance):
        return (
            "REGRESSION",
            f"quiet instructions {quiet:,.0f} exceed budget {entry['quietInstructions']:,} by more than {instruction_tolerance:.4%}",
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
    accepted_allocation = entry.get("allocatedBytes")
    observed_allocation = observed.get("allocatedBytes")
    if accepted_allocation is not None and observed_allocation is not None:
        allowance = allocation_tolerance(accepted_allocation)
        if observed_allocation > accepted_allocation + allowance:
            return (
                "REGRESSION",
                f"allocated {observed_allocation:,} B exceed budget {accepted_allocation:,} B by more than {allowance:,} B",
            )
    if observed_allocation is not None and accepted_allocation is None:
        return "PASS", None
    if (
        observed.get("quietInstructions") is not None
        and observed["quietInstructions"] < entry["quietInstructions"]
    ):
        return "IMPROVEMENT", None
    return "PASS", None


def advance_budget(
    budget: Mapping[str, Any],
    observations: Mapping[str, Mapping[str, Any]],
    provenance: Mapping[str, Any] | None,
    allow_provenance_change: bool = False,
    accept_regression: bool = False,
) -> tuple[dict[str, Any], list[str]]:
    """Return a budget update and the human-readable changes.

    Budgets only tighten during normal passing runs. A first observation for a
    new scenario is added; workload/runtime changes require
    ``allow_provenance_change`` and reset the affected entries. An explicit
    reviewed ``accept_regression`` replaces observed metrics even when higher,
    which is the only audited path that can raise a budget.
    """
    changes: list[str] = []
    if not provenance:
        raise ValueError("cannot advance a budget without candidate provenance")
    mismatches = provenance_mismatches(budget, provenance)
    reset = False
    if mismatches:
        if not allow_provenance_change:
            raise ValueError("provenance changed: " + "; ".join(mismatches))
        reset = True
        changes.append("reset changed provenance: " + "; ".join(mismatches))
        updated = empty_budget(provenance)
        # Preserve caps for scenarios absent from a partial refresh until their
        # own observation replaces them, rather than silently dropping coverage.
        updated["scenarios"] = copy.deepcopy(budget.get("scenarios") or {})
    else:
        updated = copy.deepcopy(dict(budget))
        updated["provenance"] = dict(provenance)
    updated["schema"] = SCHEMA
    updated["protocol"] = copy.deepcopy(PROTOCOL)
    scenarios = updated.setdefault("scenarios", {})
    for scenario, observed in observations.items():
        workload_hash = observed.get("workloadHash")
        if not isinstance(workload_hash, str) or not workload_hash:
            continue
        entry = scenarios.get(scenario)
        hash_changed = entry is not None and entry.get("workloadHash") != workload_hash
        if reset or entry is None or hash_changed:
            if hash_changed and not (allow_provenance_change or accept_regression):
                raise ValueError(f"{scenario}: workload hash changed")
            if hash_changed:
                changes.append(f"{scenario}: reset changed workload hash")
            quiet = observed.get("quietInstructions")
            total = observed.get("totalInstructions")
            native = observed.get("nativeInstructions")
            if quiet is None or total is None or native is None:
                continue
            scenarios[scenario] = {
                "workloadHash": workload_hash,
                "quietInstructions": int(quiet),
                "totalInstructions": int(total),
                "nativeInstructions": int(native),
                "allocatedBytes": (
                    int(observed["allocatedBytes"])
                    if observed.get("allocatedBytes") is not None
                    else None
                ),
            }
            changes.append(f"{scenario}: initialized budget")
            continue
        if accept_regression:
            entry["workloadHash"] = workload_hash
            for metric in ("quietInstructions", "totalInstructions", "nativeInstructions"):
                value = observed.get(metric)
                if value is None:
                    continue
                current = entry[metric]
                if int(value) != current:
                    entry[metric] = int(value)
                    changes.append(
                        f"{scenario}: accepted {metric} {current:,} -> {int(value):,}"
                    )
            allocation = observed.get("allocatedBytes")
            current_allocation = entry.get("allocatedBytes")
            if allocation is not None and int(allocation) != current_allocation:
                entry["allocatedBytes"] = int(allocation)
                changes.append(
                    f"{scenario}: accepted allocatedBytes {current_allocation} -> {int(allocation):,}"
                )
            continue
        for metric in ("quietInstructions", "totalInstructions", "nativeInstructions"):
            value = observed.get(metric)
            if value is None:
                continue
            current = entry[metric]
            if value < current:
                entry[metric] = int(value)
                changes.append(f"{scenario}: tightened {metric} {current:,} -> {int(value):,}")
        allocation = observed.get("allocatedBytes")
        current_allocation = entry.get("allocatedBytes")
        if allocation is not None and (
            current_allocation is None or allocation < current_allocation
        ):
            entry["allocatedBytes"] = int(allocation)
            changes.append(
                f"{scenario}: tightened allocatedBytes {current_allocation} -> {int(allocation):,}"
            )
    return updated, changes


def self_test() -> int:
    failures: list[str] = []
    provenance = {
        "runtimeVersion": "10.0.1",
        "frameworkDescription": ".NET 10.0.1",
        "processArchitecture": "X64",
        "runtimeIdentifier": "linux-x64",
    }
    observation = {
        "workloadHash": "abc",
        "quietInstructions": 1000,
        "totalInstructions": 1500,
        "nativeInstructions": 500,
        "allocatedBytes": 128,
    }
    budget, _ = advance_budget(empty_budget(), {"ExecIncr": observation}, provenance)
    if budget["scenarios"]["ExecIncr"]["quietInstructions"] != 1000:
        failures.append("first acceptance must initialize the budget")
    status, _ = evaluate_budget(budget, "ExecIncr", observation, provenance)
    if status != "PASS":
        failures.append("identical observation must pass")
    worse = dict(observation, quietInstructions=1004)
    status, _ = evaluate_budget(budget, "ExecIncr", worse, provenance)
    if status != "PASS":
        failures.append("within-tolerance instruction drift must pass for now")
    updated, changes = advance_budget(budget, {"ExecIncr": worse}, provenance)
    if updated["scenarios"]["ExecIncr"]["quietInstructions"] != 1000:
        failures.append("a worse passing run must not raise the budget")
    if changes:
        failures.append("a worse passing run must not report a budget change")
    better = dict(observation, quietInstructions=900, allocatedBytes=64)
    updated, _ = advance_budget(budget, {"ExecIncr": better}, provenance)
    if updated["scenarios"]["ExecIncr"]["quietInstructions"] != 900:
        failures.append("a better run must tighten the budget")
    if updated["scenarios"]["ExecIncr"]["allocatedBytes"] != 64:
        failures.append("a lower allocation must tighten the allocation budget")
    regressed = dict(observation, quietInstructions=1100)
    status, reason = evaluate_budget(budget, "ExecIncr", regressed, provenance)
    if status != "REGRESSION" or "quiet instructions" not in (reason or ""):
        failures.append("an instruction regression above tolerance must fail")
    allocation_regressed = dict(observation, allocatedBytes=256)
    status, reason = evaluate_budget(budget, "ExecIncr", allocation_regressed, provenance)
    if status != "REGRESSION" or "allocated" not in (reason or ""):
        failures.append("an allocation regression above tolerance must fail")
    allocation_within = dict(observation, allocatedBytes=160)
    status, _ = evaluate_budget(budget, "ExecIncr", allocation_within, provenance)
    if status != "PASS":
        failures.append("an allocation delta within 64 B must pass")
    raised, raised_changes = advance_budget(
        budget,
        {"ExecIncr": regressed},
        provenance,
        accept_regression=True,
    )
    if raised["scenarios"]["ExecIncr"]["quietInstructions"] != 1100 or not raised_changes:
        failures.append("an explicit reviewed regression acceptance must raise the budget")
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
        {"Other": dict(observation, workloadHash="other")},
        provenance,
    )
    reset, _ = advance_budget(
        partial_budget,
        {"ExecIncr": observation},
        runtime_changed,
        allow_provenance_change=True,
    )
    if reset["provenance"]["runtimeVersion"] != "10.0.2":
        failures.append("explicit refresh must record new provenance")
    if "Other" not in reset["scenarios"]:
        failures.append("partial provenance refresh must preserve unobserved scenario caps")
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
