#!/usr/bin/env python3
"""Measure the A6 string-heavy and cold-load exit gates.

The runner compiles the same workloads with NovaSharp and reference Lua, compares
per-operation CPU time, and reports the A6 exit criteria:

- string-heavy workloads within 3x of native Lua (2-3x target)
- cold LoadString within 10x of native load (5-10x target)
- cold-load allocations at least 5x below the archived compile baseline

Run from any directory:

    python3 scripts/benchmarks/measure-a6-exit.py

Use --enforce to return a non-zero exit code when a gate misses.
"""

from __future__ import annotations

import argparse
import json
import os
import platform
import re
import shutil
import subprocess
import sys
import time
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
COMPARISON_PROJECT = (
    ROOT / "src/tooling/WallstopStudios.NovaSharp.Comparison/"
    "WallstopStudios.NovaSharp.Comparison.csproj"
)
ARTIFACT_ROOT = ROOT / "artifacts/a6-exit"
WORKLOAD_ROOT = ARTIFACT_ROOT / "workloads"
DRIVER_ROOT = ARTIFACT_ROOT / "drivers"

STRING_LIMIT = 3.0
COLD_LIMIT = 10.0
ALLOCATION_REDUCTION = 5.0
# docs/performance-history/container-baseline-2025-12-06:
# ScriptLoadingBenchmarks.CompileOnly, Complexity=Large.
COLD_ALLOCATION_BASELINE = 3_179_074
COLD_GATE_SIZE = "Large"
FIRST_RUN_SIZES = ("Medium", "Large")

STRING_DRIVER = """\
local path = assert(arg[1])
local target = tonumber(arg[2]) or 0.5
local chunk = assert(loadfile(path))

local result = tostring(chunk())
chunk()

local calibrateStart = os.clock()
local calibrateCount = 0
repeat
    chunk()
    calibrateCount = calibrateCount + 1
until calibrateCount >= 3 and os.clock() - calibrateStart >= 0.05

local perCall = (os.clock() - calibrateStart) / calibrateCount
local iterations = math.max(10, math.ceil(target / perCall))
local best = math.huge
for round = 1, 5 do
    local start = os.clock()
    for _ = 1, iterations do
        chunk()
    end
    local elapsed = os.clock() - start
    best = math.min(best, elapsed * 1e6 / iterations)
end

print(string.format("%.3f %d %s", best, iterations, result))
"""

FIRST_RUN_DRIVER = """\
local path = assert(arg[1])
local file = assert(io.open(path, "rb"))
local source = file:read("*a")
file:close()

local loadChunk = loadstring or load
local chunk = assert(loadChunk(source, path))
local start = os.clock()
chunk()
print(string.format("%.3f 1", (os.clock() - start) * 1e6))
"""

COLD_DRIVER = """\
local path = assert(arg[1])
local target = tonumber(arg[2]) or 0.5
local file = assert(io.open(path, "rb"))
local source = file:read("*a")
file:close()

local loadChunk = loadstring or load
for _ = 1, 20 do
    assert(loadChunk(source, path))
end

local calibrateStart = os.clock()
local calibrateCount = 0
repeat
    assert(loadChunk(source, path))
    calibrateCount = calibrateCount + 1
until calibrateCount >= 3 and os.clock() - calibrateStart >= 0.05

local perLoad = (os.clock() - calibrateStart) / calibrateCount
local iterations = math.max(10, math.ceil(target / perLoad))
local best = math.huge
for round = 1, 5 do
    local start = os.clock()
    for _ = 1, iterations do
        assert(loadChunk(source, path))
    end
    local elapsed = os.clock() - start
    best = math.min(best, elapsed * 1e6 / iterations)
end

print(string.format("%.3f %d", best, iterations))
"""


def parse_args(argv: list[str]) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--lua-cmd",
        action="append",
        default=[],
        help="Reference lua executable. Repeatable. Defaults to lua5.1-lua5.5.",
    )
    parser.add_argument(
        "--native-versions",
        default="",
        help="Comma-separated version filter, for example 5.1,5.4,5.5.",
    )
    parser.add_argument(
        "--target-seconds",
        type=float,
        default=1.0,
        help="Target duration of one measured round (default 1.0).",
    )
    parser.add_argument(
        "--skip-build",
        action="store_true",
        help="Reuse the existing Release comparison build.",
    )
    parser.add_argument(
        "--no-pgo",
        action="store_true",
        help="Run NovaSharp with DOTNET_TieredCompilation=0 for a deterministic A/B.",
    )
    parser.add_argument(
        "--passes",
        type=int,
        default=2,
        help="Whole-suite passes; cells report medians of paired per-pass values (default 2).",
    )
    parser.add_argument(
        "--no-cpu-pin",
        action="store_true",
        help="Do not wrap measured processes in taskset.",
    )
    parser.add_argument(
        "--output",
        type=Path,
        default=ARTIFACT_ROOT / "a6-exit-report.md",
        help="Markdown report path (default artifacts/a6-exit/a6-exit-report.md).",
    )
    parser.add_argument(
        "--enforce",
        action="store_true",
        help="Return a non-zero exit code when a gate misses.",
    )
    return parser.parse_args(argv)


def main(argv: list[str]) -> int:
    args = parse_args(argv)
    if args.target_seconds < 0.1:
        raise ValueError("--target-seconds must be at least 0.1 for clock resolution.")
    if args.passes <= 0:
        raise ValueError("--passes must be positive.")

    engines = resolve_engines(args.lua_cmd, args.native_versions)
    if not engines:
        print("No reference lua executable found.", file=sys.stderr)
        return 2

    requested_versions = [
        part.strip() for part in args.native_versions.split(",") if part.strip()
    ]
    if requested_versions:
        missing_requested = [
            version for version in requested_versions if version not in engines
        ]
        if missing_requested:
            print(
                "Requested reference Lua version(s) not found: "
                + ", ".join(missing_requested)
                + ".",
                file=sys.stderr,
            )
            return 2

    if args.enforce and not requested_versions and not args.lua_cmd:
        required = ["5.1", "5.2", "5.3", "5.4", "5.5"]
        missing = [version for version in required if version not in engines]
        if missing:
            print(
                "--enforce requires reference Lua 5.1-5.5; missing: "
                + ", ".join(missing)
                + ".",
                file=sys.stderr,
            )
            return 2

    if not args.skip_build:
        build_comparison()

    export_workloads()
    DRIVER_ROOT.mkdir(parents=True, exist_ok=True)
    string_driver = DRIVER_ROOT / "string-driver.lua"
    cold_driver = DRIVER_ROOT / "cold-driver.lua"
    first_run_driver = DRIVER_ROOT / "first-run-driver.lua"
    string_driver.write_text(STRING_DRIVER, encoding="utf-8")
    cold_driver.write_text(COLD_DRIVER, encoding="utf-8")
    first_run_driver.write_text(FIRST_RUN_DRIVER, encoding="utf-8")

    pin = cpu_pin_prefix(args.no_cpu_pin)
    native = {}
    nova = {}
    pass_records = []
    versions = list(engines)
    for pass_index in range(args.passes):
        order = versions if pass_index % 2 == 0 else list(reversed(versions))
        for label in order:
            executable = engines[label]
            if pass_index % 2 == 0:
                native_pass = measure_native(
                    label,
                    executable,
                    pin=pin,
                    target=args.target_seconds,
                    string_driver=string_driver,
                    cold_driver=cold_driver,
                    first_run_driver=first_run_driver,
                )
                nova_pass = measure_nova(
                    label, pin=pin, target=args.target_seconds, no_pgo=args.no_pgo
                )
            else:
                nova_pass = measure_nova(
                    label, pin=pin, target=args.target_seconds, no_pgo=args.no_pgo
                )
                native_pass = measure_native(
                    label,
                    executable,
                    pin=pin,
                    target=args.target_seconds,
                    string_driver=string_driver,
                    cold_driver=cold_driver,
                    first_run_driver=first_run_driver,
                )

            collect_passes(native, label, native_pass)
            collect_passes(nova, label, nova_pass)
            pass_records.append(
                {
                    "pass": pass_index + 1,
                    "version": label,
                    "engineOrder": ["native", "nova"]
                    if pass_index % 2 == 0
                    else ["nova", "native"],
                    "native": flatten_measurements(native_pass),
                    "nova": flatten_measurements(nova_pass),
                }
            )

    for label in engines:
        for workload in string_workload_names():
            key = ("string", workload)
            native_result = native[label][key][0].get("result")
            nova_result = nova[label][key][0].get("result")
            try:
                same_result = float(native_result) == float(nova_result)
            except (TypeError, ValueError):
                same_result = native_result == nova_result
            if not same_result:
                raise RuntimeError(
                    f"NovaSharp and reference Lua disagree for {label} {workload}: "
                    f"{nova_result!r} vs {native_result!r}"
                )

    passes_path = args.output.with_suffix(".passes.json")
    passes_path.parent.mkdir(parents=True, exist_ok=True)
    passes_path.write_text(json.dumps(pass_records, indent=2), encoding="utf-8")

    native_medians, nova_medians, ratios = summarize_passes(native, nova)
    report, failures = build_report(
        native_medians,
        nova_medians,
        ratios,
        engines,
        no_pgo=args.no_pgo,
        pinned=bool(pin),
        target_seconds=args.target_seconds,
        passes=args.passes,
        explicit_filter=bool(args.native_versions or args.lua_cmd),
    )
    print(report)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(report, encoding="utf-8")
    print(f"\nReport written to {relative(args.output)}")

    if failures and args.enforce:
        print(f"\n{len(failures)} A6 gate check(s) failed.", file=sys.stderr)
        return 1

    if args.enforce and len(engines) < 5:
        print(
            "\nPartial coverage cannot satisfy --enforce; measured "
            f"{len(engines)} of 5 reference Lua versions.",
            file=sys.stderr,
        )
        return 1

    return 0


def build_comparison() -> None:
    run_checked(
        [
            "dotnet",
            "build",
            str(COMPARISON_PROJECT),
            "-c",
            "Release",
            "-v",
            "quiet",
            "--nologo",
        ],
        "build the comparison benchmark project",
    )


def export_workloads() -> None:
    run_checked(
        [
            "dotnet",
            "run",
            "--project",
            str(COMPARISON_PROJECT),
            "-c",
            "Release",
            "--no-build",
            "--",
            "--a6-exit",
            "export",
            str(WORKLOAD_ROOT),
        ],
        "export the A6 workloads",
    )


def measure_nova(
    version: str, pin: list[str], target: float, no_pgo: bool
) -> dict[str, dict]:
    command = [
        *pin,
        "dotnet",
        "run",
        "--project",
        str(COMPARISON_PROJECT),
        "-c",
        "Release",
        "--no-build",
        "--",
        "--a6-exit",
        "run",
        version,
        f"{target:.3f}",
    ]
    env = os.environ.copy()
    # Pin the intended runtime configuration so inherited DOTNET_* settings do
    # not silently change the protocol the report claims.
    env["DOTNET_TieredCompilation"] = "0" if no_pgo else "1"
    env["DOTNET_TieredPGO"] = "0" if no_pgo else "1"
    result = run_checked(command, f"measure NovaSharp {version}", env=env, capture=True)
    try:
        measurements = json.loads(result.stdout)
    except json.JSONDecodeError as error:
        raise RuntimeError(
            f"Could not parse NovaSharp measurements for {version}:\n{result.stdout}"
        ) from error

    results = {(item["kind"], item["workload"]): item for item in measurements}
    for item in measurements:
        if item.get("firstRunMicroseconds") is not None:
            results[("first-run", item["workload"])] = {
                "microseconds": item["firstRunMicroseconds"],
                "iterations": 1,
            }
    return results


def measure_native(
    label: str,
    executable: str,
    pin: list[str],
    target: float,
    string_driver: Path,
    cold_driver: Path,
    first_run_driver: Path,
) -> dict[str, dict]:
    results = {}
    for workload in string_workload_names():
        path = WORKLOAD_ROOT / "string" / f"{workload}.lua"
        results[("string", workload)] = run_native_driver(
            executable, string_driver, path, target, pin
        )
    for size in cold_load_names():
        path = WORKLOAD_ROOT / "cold-load" / f"{size}.lua"
        results[("cold", size)] = run_native_driver(
            executable, cold_driver, path, target, pin
        )
        if size in FIRST_RUN_SIZES:
            results[("first-run", size)] = run_native_first_run(
                executable, first_run_driver, path, pin
            )
    return results


def run_native_first_run(
    executable: str, driver: Path, workload: Path, pin: list[str]
) -> dict:
    runs = [
        run_native_driver(executable, driver, workload, 0.0, pin) for _ in range(3)
    ]
    return {
        "microseconds": min(run["microseconds"] for run in runs),
        "iterations": 1,
    }


def run_native_driver(
    executable: str, driver: Path, workload: Path, target: float, pin: list[str]
) -> dict:
    command = [*pin, executable, str(driver), str(workload), f"{target:.3f}"]
    result = run_checked(command, f"run reference lua on {workload}", capture=True)
    parts = result.stdout.strip().split(maxsplit=2)
    if len(parts) < 2:
        raise RuntimeError(f"Unexpected lua driver output: {result.stdout!r}")
    microseconds = float(parts[0])
    if microseconds <= 0:
        raise RuntimeError(
            f"Reference lua measured a non-positive round for {workload}."
        )
    measurement = {"microseconds": microseconds, "iterations": int(parts[1])}
    if len(parts) == 3:
        measurement["result"] = parts[2].strip()
    return measurement


def flatten_measurements(measurements: dict[tuple[str, str], dict]) -> list[dict]:
    return [
        {"kind": kind, "workload": workload, **measurement}
        for (kind, workload), measurement in measurements.items()
    ]


def collect_passes(
    destination: dict[str, dict], label: str, measurements: dict[tuple[str, str], dict]
) -> None:
    current = destination.setdefault(label, {})
    for key, measurement in measurements.items():
        current.setdefault(key, []).append(measurement)


def summarize_passes(
    native: dict[str, dict], nova: dict[str, dict]
) -> tuple[dict[str, dict], dict[str, dict], dict[str, dict]]:
    native_medians: dict[str, dict] = {}
    nova_medians: dict[str, dict] = {}
    ratios: dict[str, dict] = {}
    for label in native:
        native_medians[label] = {}
        nova_medians[label] = {}
        ratios[label] = {}
        for key, native_runs in native[label].items():
            nova_runs = nova[label][key]
            native_medians[label][key] = {
                "microseconds": median(
                    [measurement["microseconds"] for measurement in native_runs]
                )
            }
            nova_medians[label][key] = {
                "microseconds": median(
                    [measurement["microseconds"] for measurement in nova_runs]
                ),
                "iterations": nova_runs[-1]["iterations"],
                "hostAllocatedBytes": int(
                    median(
                        [
                            measurement["hostAllocatedBytes"]
                            for measurement in nova_runs
                            if measurement.get("hostAllocatedBytes") is not None
                        ]
                    )
                )
                if key[0] == "cold"
                else None,
            }
            paired = [
                nova_run["microseconds"] / native_run["microseconds"]
                for native_run, nova_run in zip(native_runs, nova_runs)
            ]
            ratios[label][key] = median(paired)
    return native_medians, nova_medians, ratios


def median(values: list[float]) -> float:
    if not values:
        return 0.0
    ordered = sorted(values)
    middle = len(ordered) // 2
    if len(ordered) % 2 == 1:
        return ordered[middle]
    return (ordered[middle - 1] + ordered[middle]) / 2.0


def build_report(
    native: dict[str, dict],
    nova: dict[str, dict],
    ratios: dict[str, dict],
    engines: dict[str, str],
    no_pgo: bool,
    pinned: bool,
    target_seconds: float,
    passes: int,
    explicit_filter: bool,
) -> tuple[str, list[str]]:
    failures: list[str] = []
    lines: list[str] = []
    host = host_description()
    now = utc_now()
    lines.append(f"# A6 exit evidence ({now.date().isoformat()})")
    lines.append("")
    lines.append(f"- Measured: {now.strftime('%Y-%m-%d %H:%M:%S UTC')}")
    lines.append(f"- Host: {host} ({os.cpu_count()} logical CPUs)")
    lines.append(
        f"- Protocol: {passes} full-suite pass(es), alternating version and "
        f"engine order; best of five {target_seconds:g} s rounds per pass; "
        "`Process.TotalProcessorTime` for NovaSharp, `os.clock()` inside the "
        "reference Lua process; ratios are medians of paired per-pass values and "
        "displayed times are medians; "
        + (
            "processes pinned to the two least-busy CPUs at start."
            if pinned
            else "no CPU pinning."
        )
    )
    lines.append(
        "- NovaSharp: "
        + (
            "DOTNET_TieredCompilation=0"
            if no_pgo
            else "default tiered/PGO runtime"
        )
    )
    lines.append(
        "- Reference Lua: "
        + ", ".join(f"{label} (`{path}`)" for label, path in engines.items())
    )
    partial = len(engines) < 5
    if partial:
        reason = "explicit filter" if explicit_filter else "missing reference versions"
        lines.append(
            f"- Coverage: {len(engines)} of 5 reference Lua versions "
            f"(partial run; {reason})"
        )
    else:
        lines.append("- Coverage: 5 of 5 reference Lua versions")
    lines.append("")
    lines.append("Workloads:")
    lines.append(
        "- `StringPatternOps`: 64 `gsub`/`find` passes over a 384-byte key/value source."
    )
    lines.append(
        "- `StringFormat`: 512 `string.format` calls with integer, float, and string specifiers."
    )
    lines.append(
        "- `StringConcatChains`: 256 scalar `..` chain steps building one string."
    )
    lines.append(
        "- `StringMixed`: `gmatch` captures, `string.format`, `table.concat`, and "
        "`gsub` over 48 entries for 32 passes."
    )
    lines.append(
        "- Cold load: the `LuaScriptCorpus` Tiny/Small/Medium/Large chunks shared "
        "with `ScriptLoadingBenchmarks`; `Large` is gated."
    )
    lines.append("")

    lines.append("## String-heavy workloads")
    lines.append("")
    lines.append(
        "| Version | Workload | Reference Lua us/op | NovaSharp us/op | Ratio | Gate (<=3x) |"
    )
    lines.append("| --- | --- | ---: | ---: | ---: | --- |")
    for version in engines:
        for workload in string_workload_names():
            ref = native[version][("string", workload)]["microseconds"]
            ours = nova[version][("string", workload)]["microseconds"]
            ratio = ratios[version][("string", workload)]
            passed = ratio <= STRING_LIMIT
            if not passed:
                failures.append(f"string {version} {workload}: {ratio:.2f}x")
            lines.append(
                f"| {version} | {workload} | {ref:.2f} | {ours:.2f} | "
                f"{ratio:.2f}x | {'PASS' if passed else 'MISS'} |"
            )
    lines.append("")

    lines.append("## Cold load")
    lines.append("")
    lines.append(
        "Cache-disabled `LuaEngine.Compile` with a fresh engine every 64 compiles "
        "against reference `load`/`loadstring`; `Large` is the gated corpus."
    )
    lines.append("")
    lines.append(
        "| Version | Corpus | Reference Lua us/load | NovaSharp us/load | Ratio | Gate (<=10x) |"
    )
    lines.append("| --- | --- | ---: | ---: | ---: | --- |")
    for version in engines:
        for size in cold_load_names():
            ref = native[version][("cold", size)]["microseconds"]
            ours = nova[version][("cold", size)]["microseconds"]
            ratio = ratios[version][("cold", size)]
            gated = size == COLD_GATE_SIZE
            passed = ratio <= COLD_LIMIT
            if gated and not passed:
                failures.append(f"cold {version} {size}: {ratio:.2f}x")
            gate = "PASS" if passed else "MISS"
            lines.append(
                f"| {version} | {size} | {ref:.2f} | {ours:.2f} | {ratio:.2f}x | "
                f"{gate + ('' if gated else ' (context)')} |"
            )
    lines.append("")

    lines.append("## Cold-load first run (report only)")
    lines.append("")
    lines.append(
        "CPU time of the first execution after a fresh cache-disabled compile; "
        "engine construction and compilation are outside the timed region. Both "
        "engines use a fresh state per round."
    )
    lines.append("")
    lines.append("| Version | Corpus | Reference Lua us | NovaSharp us | Ratio |")
    lines.append("| --- | --- | ---: | ---: | ---: |")
    for version in engines:
        for size in FIRST_RUN_SIZES:
            ref = native[version][("first-run", size)]["microseconds"]
            ours = nova[version][("first-run", size)]["microseconds"]
            ratio = ratios[version][("first-run", size)]
            lines.append(
                f"| {version} | {size} | {ref:.2f} | {ours:.2f} | {ratio:.2f}x |"
            )
    lines.append("")

    lines.append("## Cold-load allocations")
    lines.append("")
    lines.append(
        "Fresh engine + cache-disabled compile per operation. Baseline is the "
        "2025-12-06 container `CompileOnly` Large row "
        f"({COLD_ALLOCATION_BASELINE:,} B/op); the gate requires a 5x reduction."
    )
    lines.append("")
    lines.append("| Version | NovaSharp B/op | Baseline B/op | Reduction | Gate (>=5x) |")
    lines.append("| --- | ---: | ---: | ---: | --- |")
    for version in engines:
        current = nova[version][("cold", COLD_GATE_SIZE)]["hostAllocatedBytes"]
        reduction = COLD_ALLOCATION_BASELINE / current if current else 0.0
        passed = reduction >= ALLOCATION_REDUCTION
        if not passed:
            failures.append(
                f"allocations {version}: {reduction:.2f}x below baseline"
            )
        lines.append(
            f"| {version} | {current:,} | {COLD_ALLOCATION_BASELINE:,} | "
            f"{reduction:.2f}x | {'PASS' if passed else 'MISS'} |"
        )
    lines.append("")

    lines.append("## Verdict")
    lines.append("")
    if failures:
        lines.append(f"- A6 exit gates missed {len(failures)} check(s):")
        for failure in failures:
            lines.append(f"  - {failure}")
    if partial:
        lines.append(
            f"- Partial coverage: only {len(engines)} of 5 reference Lua versions "
            "were measured; this is not a full A6 exit result."
        )
    elif not failures:
        lines.append("- All recorded A6 exit gates pass.")
    lines.append("")

    return "\n".join(lines), failures


WORKLOAD_MANIFEST: dict | None = None


def workload_manifest() -> dict:
    global WORKLOAD_MANIFEST
    if WORKLOAD_MANIFEST is None:
        path = WORKLOAD_ROOT / "manifest.json"
        if not path.is_file():
            raise RuntimeError(
                f"Missing workload manifest {relative(path)}; run the export step first."
            )
        WORKLOAD_MANIFEST = json.loads(path.read_text(encoding="utf-8"))
    return WORKLOAD_MANIFEST


def string_workload_names() -> list[str]:
    return sorted(workload_manifest()["string"])


def cold_load_names() -> list[str]:
    return list(workload_manifest()["coldLoad"])


def resolve_engines(
    explicit: list[str], version_filter: str
) -> dict[str, str]:
    wanted = {
        part.strip()
        for part in version_filter.split(",")
        if part.strip()
    }
    engines: dict[str, str] = {}
    candidates: list[str] = []
    if explicit:
        candidates = explicit
    else:
        for version in ("5.1", "5.2", "5.3", "5.4", "5.5"):
            candidates.append(f"lua{version}")
        candidates.append("lua")

    for candidate in candidates:
        resolved = shutil.which(candidate)
        if resolved is None and Path(candidate).is_file():
            resolved = str(Path(candidate).resolve())
        if resolved is None:
            continue
        label = read_lua_version(resolved)
        if label is None:
            continue
        if wanted and label not in wanted:
            continue
        engines.setdefault(label, resolved)

    return dict(sorted(engines.items()))


def read_lua_version(executable: str) -> str | None:
    result = subprocess.run(
        [executable, "-v"],
        text=True,
        capture_output=True,
        check=False,
    )
    text = " ".join(part for part in (result.stdout, result.stderr) if part)
    match = re.search(r"Lua (\d+\.\d+)", text)
    return match.group(1) if match else None


def cpu_pin_prefix(no_pin: bool) -> list[str]:
    if no_pin or sys.platform != "linux" or shutil.which("taskset") is None:
        return []
    try:
        available = sorted(os.sched_getaffinity(0))
    except (AttributeError, OSError):
        return []
    if len(available) < 2:
        return []

    # Pick the two least busy CPUs in the current affinity mask. The last CPUs
    # are often the busiest on shared hosts, which would add host noise to every
    # ratio.
    idle = sample_cpu_idle()
    ranked = sorted(
        available, key=lambda cpu: idle.get(f"cpu{cpu}", 0.0), reverse=True
    )
    return ["taskset", "-c", f"{ranked[0]},{ranked[1]}"]


def sample_cpu_idle() -> dict[str, float]:
    def snapshot() -> dict[str, tuple[int, int]]:
        result: dict[str, tuple[int, int]] = {}
        with open("/proc/stat", encoding="utf-8") as stat:
            for line in stat:
                if not line.startswith("cpu") or not line[3].isdigit():
                    continue
                parts = line.split()
                values = [int(value) for value in parts[1:]]
                idle_ticks = values[3] + (values[4] if len(values) > 4 else 0)
                result[parts[0]] = (sum(values), idle_ticks)
        return result

    try:
        before = snapshot()
        time.sleep(0.25)
        after = snapshot()
    except (OSError, ValueError):
        return {}

    idle: dict[str, float] = {}
    for cpu, (total_before, idle_before) in before.items():
        total_after, idle_after = after.get(cpu, (total_before, idle_before))
        total_delta = total_after - total_before
        if total_delta > 0:
            idle[cpu] = (idle_after - idle_before) / total_delta
    return idle


def host_description() -> str:
    try:
        result = subprocess.run(
            ["uname", "-srm"],
            text=True,
            capture_output=True,
            check=False,
        )
    except OSError:
        return platform.platform()
    return result.stdout.strip() or platform.platform()


def utc_now() -> datetime:
    return datetime.now(timezone.utc)


def run_checked(
    command: list[str],
    action: str,
    env: dict[str, str] | None = None,
    capture: bool = False,
) -> subprocess.CompletedProcess:
    result = subprocess.run(
        command,
        cwd=ROOT,
        text=True,
        capture_output=capture,
        env=env,
        check=False,
    )
    if result.returncode != 0:
        output = ""
        if capture:
            output = f"\nstdout:\n{result.stdout}\nstderr:\n{result.stderr}"
        raise RuntimeError(f"Failed to {action}.{output}")
    return result


def relative(path: Path) -> str:
    try:
        return path.relative_to(ROOT).as_posix()
    except ValueError:
        return path.as_posix()


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
