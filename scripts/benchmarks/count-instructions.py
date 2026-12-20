#!/usr/bin/env python3
"""Count the instructions each JIT-compiled .NET method executes under callgrind, without hardware counters.

Callgrind simulates the program, so its counts repeat run to run on a loaded host where a clock does not. The runtime's
perf map names the JIT's code, which valgrind cannot. Counts explain a mechanism; a speed claim still needs a timed A/B.
`profile` runs with tiering off, so every method is read in its fully optimized code, never Tier0 or OSR. It fails when
any method fell back to MinOpts: under valgrind, optional rel32 call relocations overflow and the runtime recompiles
each caller at MinOpts, which is why the profile sets `JitEnableOptionalRelocs=0`.

This is adapted from the sibling DoxReloaded instruction-count harness for NovaSharp's deterministic hot-path
scenarios and CI perf lane (`scripts/benchmarks/instruction-deltas.py`).

    python3 scripts/benchmarks/count-instructions.py profile --out artifacts/counts -- dotnet <scenario.dll> --scenario ExecIncr
    python3 scripts/benchmarks/count-instructions.py attribute artifacts/counts/callgrind.out artifacts/counts/perf-1234.map --top 20
    python3 scripts/benchmarks/count-instructions.py callers artifacts/counts/callgrind.out artifacts/counts/perf-1234.map RunPlainDispatchLoop
    python3 scripts/benchmarks/count-instructions.py quiet-sum --baseline artifacts/counts/A-{1,2,3,4} --arm artifacts/counts/B-1
    python3 scripts/benchmarks/count-instructions.py diff artifacts/counts/band-A artifacts/counts/band-B --match RunPlainDispatchLoop
    python3 scripts/benchmarks/count-instructions.py annotate artifacts/counts/A-1 'RunPlainDispatchLoop' --top 20
    python3 scripts/benchmarks/count-instructions.py annotate artifacts/counts/A-1 'RunPlainDispatchLoop' --blocks
    python3 scripts/benchmarks/count-instructions.py --self-test

`quiet-sum` sums every method except those whose self count varies over 0.01 % across the baseline runs, so one
arm run reads an effect far below the whole process's run-to-run spread. `annotate` disassembles one method from the
runtime's jitdump and prints each instruction's self count beside it; the disassembler architecture comes from the
jitdump's ELF machine type (x86-64 or AArch64). `--blocks` groups adjacent instructions that ran equally often, so a
branch's taken share reads off two block counts.
"""

from __future__ import annotations

import argparse
import bisect
import collections
import json
import math
import os
import platform
import re
import pathlib
import shutil
import struct
import subprocess
import sys
import tempfile
from collections.abc import Iterable, Sequence
from dataclasses import dataclass

RUNTIME_ENVIRONMENT = {
    "DOTNET_EnableWriteXorExecute": "0",
    "DOTNET_TieredCompilation": "0",
    "DOTNET_TieredPGO": "0",
    "DOTNET_PerfMapEnabled": "1",
    "DOTNET_JitEnableOptionalRelocs": "0",
    "DOTNET_JitDisasmSummary": "1",
}
JIT_SUMMARY = "jit-summary.txt"
# A size switch (`Tier-0 switched MinOpts`) happens natively too; a bare MinOpts compile under tiering off is a fallback.
FALLBACK = re.compile(r"JIT compiled (.+) \[MinOpts,")
FULLOPTS = re.compile(r"JIT compiled .+ \[FullOpts,")
CALLGRIND_OPTIONS = ("--tool=callgrind", "--dump-instr=yes", "--compress-pos=no", "--compress-strings=no")
UNNAMED = "?"
METHODS_CACHE = "methods.json"
NATIVE_CACHE = "native-objects.json"
# A JSON dynamic method's name carries a per-run method-table address, so the same method reads as a new one.
METHOD_TABLE_ADDRESS = re.compile(r" /\* MT: 0x[0-9a-fA-F]+ \*/")
QUIET_SPREAD = 0.0001
# Two runs can agree on a method with two modes (`VisitedStateDepthMap.Grow` read 1.9 M or 11-12 M), so four is the floor.
QUIET_BASELINE_RUNS = 4
NATIVE_OBJECTS_SHOWN = 4
JITDUMP_MAGIC = 0x4A695444
JITDUMP_CODE_LOAD = 0
JITDUMP_HEADER = struct.Struct("<IIIIIIQQ")
JITDUMP_RECORD = struct.Struct("<IIQ")
JITDUMP_CODE_LOAD_FIELDS = struct.Struct("<IIQQQQ")


@dataclass(frozen=True)
class CodeRange:
    start: int
    end: int
    name: str


class PerfMap:
    """The runtime's `perf-PID.map`: one `start size name` line per JIT-compiled method or stub, in hex."""

    def __init__(self, lines: Iterable[str]):
        ranges = []
        for line in lines:
            start, size, name = line.rstrip("\n").split(" ", 2)
            ranges.append(CodeRange(int(start, 16), int(start, 16) + int(size, 16), name))
        self._ranges = sorted(ranges, key=lambda code: code.start)
        self._starts = [code.start for code in self._ranges]

    def name_of(self, address: int) -> str | None:
        index = bisect.bisect_right(self._starts, address) - 1
        if index >= 0 and address < self._ranges[index].end:
            return self._ranges[index].name
        return None

    def methods_containing(self, text: str) -> list[CodeRange]:
        return [code for code in self._ranges if text in code.name and not code.name.startswith("stub ")]


@dataclass
class Attribution:
    total: int
    by_method: collections.Counter[str]
    by_native_object: collections.Counter[str]
    calls: dict[tuple[str, str], list[int]]


def attribute(callgrind_lines: Iterable[str], perf_map: PerfMap) -> Attribution:
    """Self instructions per method, and per (caller, callee) the call count and inclusive instructions."""
    by_method: collections.Counter[str] = collections.Counter()
    by_native_object: collections.Counter[str] = collections.Counter()
    calls: dict[tuple[str, str], list[int]] = collections.defaultdict(lambda: [0, 0])
    total = 0
    native_object = UNNAMED
    pending_call: tuple[int, int] | None = None
    for line in callgrind_lines:
        if line.startswith("ob="):
            native_object = line[3:].strip().rsplit("/", 1)[-1]
        elif line.startswith("calls="):
            count, target = line[len("calls=") :].split()[:2]
            pending_call = (int(count), int(target, 16))
        elif line.startswith("0x"):
            fields = line.split()
            address, cost = int(fields[0], 16), int(fields[2])
            # The line after `calls=` is the call's inclusive cost, charged to its site; the callee's own lines hold its self cost.
            if pending_call is not None:
                caller = perf_map.name_of(address) or UNNAMED
                callee = perf_map.name_of(pending_call[1]) or UNNAMED
                calls[(caller, callee)][0] += pending_call[0]
                calls[(caller, callee)][1] += cost
                pending_call = None
                continue
            total += cost
            method = perf_map.name_of(address)
            if method is None:
                by_native_object[native_object] += cost
            else:
                by_method[method] += cost
    return Attribution(total, by_method, by_native_object, dict(calls))


def method_report(attribution: Attribution, top: int) -> list[str]:
    total = max(1, attribution.total)
    lines = [f"self instructions: {attribution.total:,}"]
    native = ", ".join(f"{name} {cost / total:.1%}" for name, cost in attribution.by_native_object.most_common(6))
    lines.append(f"outside JIT code: {native}")
    lines.extend(f"{cost:>16,} {cost / total:6.1%}  {name}" for name, cost in attribution.by_method.most_common(top))
    return lines


def caller_report(attribution: Attribution, wanted: str, top: int) -> list[str]:
    edges = [(key, value) for key, value in attribution.calls.items() if wanted in key[1]]
    edges.sort(key=lambda edge: -edge[1][1])
    return [
        f"{count:>14,} calls {cost:>16,} inclusive  {caller}  ->  {callee}"
        for (caller, callee), (count, cost) in edges[:top]
    ]


def read_attribution(callgrind: pathlib.Path, perf_map: pathlib.Path) -> Attribution:
    with perf_map.open(encoding="utf-8") as map_lines, callgrind.open(encoding="utf-8") as callgrind_lines:
        return attribute(callgrind_lines, PerfMap(map_lines))


def minopts_fallbacks(summary_lines: Iterable[str]) -> list[str]:
    return [match.group(1) for line in summary_lines if (match := FALLBACK.search(line))]


def has_fullopts_compiles(summary_lines: Iterable[str]) -> bool:
    return any(FULLOPTS.search(line) for line in summary_lines)


def only_perf_map(profile_directory: pathlib.Path) -> pathlib.Path:
    maps = sorted(profile_directory.glob("perf-*.map"))
    if len(maps) != 1:
        raise SystemExit(f"{profile_directory} holds {len(maps)} perf maps; a profile directory holds one")
    return maps[0]


def method_counts(profile_directory: pathlib.Path) -> collections.Counter[str]:
    """One run's self instructions per method, keyed by a name stable across runs, cached beside the profile."""
    return profile_counts(profile_directory)[0]


def profile_counts(
    profile_directory: pathlib.Path,
) -> tuple[collections.Counter[str], collections.Counter[str]]:
    """One run's self instructions per JIT method and per native object, each cached beside the profile."""
    methods_cache, native_cache = profile_directory / METHODS_CACHE, profile_directory / NATIVE_CACHE
    if methods_cache.exists() and native_cache.exists():
        methods, native = (json.loads(cache.read_text(encoding="utf-8")) for cache in (methods_cache, native_cache))
        return collections.Counter(methods), collections.Counter(native)
    attribution = read_attribution(profile_directory / "callgrind.out", only_perf_map(profile_directory))
    if attribution.total == 0:
        raise ValueError(f"{profile_directory} counts no instructions yet; is callgrind still writing it?")
    counts: collections.Counter[str] = collections.Counter()
    for name, cost in attribution.by_method.items():
        counts[METHOD_TABLE_ADDRESS.sub("", name)] += cost
    methods_cache.write_text(json.dumps(counts, sort_keys=True), encoding="utf-8")
    native_cache.write_text(json.dumps(attribution.by_native_object, sort_keys=True), encoding="utf-8")
    return counts, attribution.by_native_object


def noisy_methods(baseline: Sequence[collections.Counter[str]]) -> set[str]:
    """Methods whose count moves between runs of one binary; a method missing from a run counts 0 there."""
    names: set[str] = set().union(*baseline)
    noisy = set()
    for name in names:
        counts = [run.get(name, 0) for run in baseline]
        if max(counts) - min(counts) > QUIET_SPREAD * max(counts):
            noisy.add(name)
    return noisy


def quiet_sum(run: collections.Counter[str], noisy: set[str]) -> int:
    # Every method but the noisy ones, so a method only an arm adds is still charged.
    return sum(cost for name, cost in run.items() if name not in noisy)


def held_out_spread(baseline: Sequence[collections.Counter[str]]) -> float:
    """The largest change a baseline run reads against the others when they alone choose the quiet methods."""
    largest = 0.0
    for held_out, run in enumerate(baseline):
        others = [counts for index, counts in enumerate(baseline) if index != held_out]
        noisy = noisy_methods(others)
        reference = sum(quiet_sum(counts, noisy) for counts in others) / len(others)
        if reference <= 0:
            return math.inf
        largest = max(largest, abs(quiet_sum(run, noisy) - reference) / reference)
    return largest


def quiet_sum_report(
    baseline: Sequence[tuple[str, collections.Counter[str]]],
    arms: Sequence[tuple[str, collections.Counter[str]]],
    top: int,
    native: Sequence[collections.Counter[str]] = (),
) -> list[str]:
    noisy = noisy_methods([counts for _, counts in baseline])
    sums = [quiet_sum(counts, noisy) for _, counts in baseline]
    reference = sum(sums) / len(sums)
    every_name: set[str] = set().union(*(counts for _, counts in baseline))
    if reference <= 0:
        lines = [
            f"{len(noisy)} of {len(every_name)} methods vary over {QUIET_SPREAD:.2%} across {len(baseline)} baseline runs"
            " and are left out",
            "baseline A/A spread noisy (zero quiet reference)",
            f"held-out A/A spread {held_out_spread([counts for _, counts in baseline]):.5%}".replace("inf%", "inf (noisy)"),
        ]
        lines.extend(
            f"{quiet_sum(counts, noisy):>16,} {'n/a':>9}  {label}"
            for label, counts in (*baseline, *arms)
        )
    else:
        lines = [
            f"{len(noisy)} of {len(every_name)} methods vary over {QUIET_SPREAD:.2%} across {len(baseline)} baseline runs"
            " and are left out",
            f"baseline A/A spread {(max(sums) - min(sums)) / reference:.5%}",
            f"held-out A/A spread {held_out_spread([counts for _, counts in baseline]):.5%}",
        ]
        lines.extend(
            f"{quiet_sum(counts, noisy):>16,} {(quiet_sum(counts, noisy) - reference) / reference:+8.3%}  {label}"
            for label, counts in (*baseline, *arms)
        )
    mean = collections.Counter({name: sum(counts[name] for _, counts in baseline) // len(baseline) for name in every_name})
    for label, counts in arms:
        changes = [(name, counts[name] - mean[name]) for name in set(counts) | set(mean) if name not in noisy]
        changes.sort(key=lambda change: (-abs(change[1]), change[0]))
        lines.append(f"largest quiet changes in {label}:")
        lines.extend(f"{change:>+16,}  {name}" for name, change in changes[:top] if change)
    if native:
        lines.extend(native_report(native[: len(baseline)], native[len(baseline) :], [label for label, _ in arms]))
    return lines


def native_report(
    baseline: Sequence[collections.Counter[str]], arms: Sequence[collections.Counter[str]], labels: Sequence[str]
) -> list[str]:
    """Code outside the JIT, such as ReadyToRun CoreLib (`???`), which the quiet sum cannot name or see."""
    lines = ["outside the JIT, not in the quiet sum: baseline mean, A/A spread, then each arm against the mean"]
    baseline_names = set().union(*baseline)
    names = sorted(baseline_names, key=lambda name: (-sum(run[name] for run in baseline), name))
    arm_only = sorted(set().union(*arms) - baseline_names)
    for name in names[:NATIVE_OBJECTS_SHOWN] + arm_only:
        counts = [run[name] for run in baseline]
        mean = sum(counts) / len(counts)
        changes = "  ".join(f"{native_change(arm[name], mean)} {label}" for arm, label in zip(arms, labels))
        spread = (max(counts) - min(counts)) / mean if mean else 0.0
        lines.append(f"{mean:>16,.0f} {spread:8.3%}  {name}  {changes}".rstrip())
    return lines


def diff_report(
    before: collections.Counter[str],
    after: collections.Counter[str],
    wanted: Sequence[str],
    top: int,
    native: tuple[collections.Counter[str], collections.Counter[str]] | None = None,
) -> list[str]:
    """Each method's self-count change between two runs, largest first, then the sum over every method named."""
    names = [name for name in set(before) | set(after) if not wanted or any(text in name for text in wanted)]
    changes = sorted(((after[name] - before[name], name) for name in names), key=lambda change: (-abs(change[0]), change[1]))
    lines = [f"{'before':>16} {'after':>16} {'change':>16}"]
    lines.extend(f"{before[name]:>16,} {after[name]:>16,} {change:>+16,}  {name}" for change, name in changes[:top] if change)
    totals = [("methods named" if wanted else "JIT methods", sum(before[name] for name in names), sum(after[name] for name in names))]
    if native is not None:
        totals.append(("outside the JIT", sum(native[0].values()), sum(native[1].values())))
    for label, total_before, total_after in totals:
        share = (total_after - total_before) / total_before if total_before else 0.0
        lines.append(f"{total_before:>16,} {total_after:>16,} {total_after - total_before:>+16,} {share:+8.3%}  {label}")
    return lines


def native_change(arm_count: int, mean: float) -> str:
    """An arm's change against the baseline mean, or its whole count when no baseline run reached the object."""
    if mean == 0:
        return f"{arm_count:+,} new"
    return f"{(arm_count - mean) / mean:+8.3%}"


@dataclass(frozen=True)
class JitCode:
    start: int
    name: str
    code: bytes
    machine: int = 62


def read_jitdump(data: bytes) -> dict[int, JitCode]:
    """Each JIT_CODE_LOAD record of a perf jitdump, by code address: the bytes valgrind ran but cannot name."""
    magic, _version, header_size, machine, *_ = JITDUMP_HEADER.unpack_from(data, 0)
    if magic != JITDUMP_MAGIC:
        raise ValueError(f"jitdump magic {magic:#x}, wanted {JITDUMP_MAGIC:#x}")
    loads = {}
    offset = header_size
    while offset + JITDUMP_RECORD.size <= len(data):
        kind, size, _timestamp = JITDUMP_RECORD.unpack_from(data, offset)
        if size < JITDUMP_RECORD.size or offset + size > len(data):
            break
        if kind == JITDUMP_CODE_LOAD:
            fields_at = offset + JITDUMP_RECORD.size
            _pid, _tid, _vma, address, code_size, _index = JITDUMP_CODE_LOAD_FIELDS.unpack_from(data, fields_at)
            name_at = fields_at + JITDUMP_CODE_LOAD_FIELDS.size
            name_end = data.index(b"\0", name_at)
            code = data[name_end + 1 : name_end + 1 + code_size]
            loads[address] = JitCode(address, data[name_at:name_end].decode("utf-8", "replace"), code, machine)
        offset += size
    return loads


@dataclass
class InstructionCosts:
    self_costs: collections.Counter[int]
    calls: dict[int, list[int]]


def instruction_costs(callgrind_lines: Iterable[str], ranges: Sequence[CodeRange]) -> InstructionCosts:
    """Self instructions per address inside the ranges, and per call site its call count and inclusive cost."""
    costs = InstructionCosts(collections.Counter(), collections.defaultdict(lambda: [0, 0]))
    pending_calls: int | None = None
    for line in callgrind_lines:
        if line.startswith("calls="):
            pending_calls = int(line[len("calls=") :].split()[0])
        elif line.startswith("0x"):
            fields = line.split()
            address, cost = int(fields[0], 16), int(fields[2])
            inside = any(code.start <= address < code.end for code in ranges)
            if pending_calls is not None:
                if inside:
                    costs.calls[address][0] += pending_calls
                    costs.calls[address][1] += cost
                pending_calls = None
            elif inside:
                costs.self_costs[address] += cost
    return costs


def objdump_arguments(machine: int) -> list[str]:
    """Select the GNU objdump architecture and syntax for the jitdump ELF machine type."""
    if machine == 62:  # EM_X86_64
        return ["-m", "i386:x86-64", "-M", "intel"]
    if machine == 183:  # EM_AARCH64
        return ["-m", "aarch64"]
    raise ValueError(f"unsupported jitdump ELF machine type {machine}; expected 62 (x86-64) or 183 (AArch64)")


def disassemble(code: JitCode) -> list[tuple[int, str]]:
    with tempfile.NamedTemporaryFile(suffix=".bin") as blob:
        blob.write(code.code)
        blob.flush()
        listing = subprocess.run(
            ["objdump", "-D", "-b", "binary", *objdump_arguments(code.machine), "--no-show-raw-insn"]
            + [f"--adjust-vma={code.start:#x}", blob.name],
            capture_output=True,
            text=True,
            check=True,
        ).stdout
    instructions = []
    for line in listing.splitlines():
        if match := re.match(r"\s*([0-9a-f]+):\s+(.*)", line):
            instructions.append((int(match.group(1), 16), match.group(2).strip()))
    return instructions


def annotate_report(
    code: JitCode, instructions: Sequence[tuple[int, str]], costs: InstructionCosts, perf_map: PerfMap, top: int
) -> list[str]:
    inside = range(code.start, code.start + len(code.code))
    total = sum(cost for address, cost in costs.self_costs.items() if address in inside)
    lines = [f"{code.name}: {len(code.code)} bytes, {total:,} self instructions"]
    hottest = sorted((address for address in costs.self_costs if address in inside), key=lambda a: -costs.self_costs[a])
    lines.append("hottest offsets: " + ", ".join(f"+{address - code.start:#x}" for address in hottest[:top]))
    for address, text in instructions:
        cost = costs.self_costs.get(address, 0)
        target = re.search(r"0x[0-9a-f]+", text) if text.startswith(("call", "jmp")) else None
        if target is not None and int(target.group(0), 16) not in inside:
            callee = perf_map.name_of(int(target.group(0), 16))
            text = f"{text}  <{callee}>" if callee else text
        if address in costs.calls:
            count, inclusive = costs.calls[address]
            text = f"{text}  [{count:,} calls, {inclusive:,} inclusive]"
        share = cost / total if total else 0.0
        lines.append(f"{cost:>14,} {share:6.1%}  +{address - code.start:05x}  {text}")
    return lines


@dataclass
class Block:
    executions: int
    first: int
    last: int
    size: int
    text: str


def block_report(
    code: JitCode, instructions: Sequence[tuple[int, str]], costs: InstructionCosts, top: int
) -> list[str]:
    """Runs of adjacent instructions that ran equally often, costliest first: each run is a block's execution count."""
    blocks: list[Block] = []
    for address, text in instructions:
        executions = costs.self_costs.get(address, 0)
        if blocks and blocks[-1].executions == executions:
            blocks[-1].last = address
            blocks[-1].size += 1
        else:
            blocks.append(Block(executions, address, address, 1, text))
    total = sum(block.executions * block.size for block in blocks)
    lines = [f"{code.name}: {len(blocks)} blocks, {total:,} self instructions"]
    for block in sorted(blocks, key=lambda block: -block.executions * block.size)[:top]:
        cost = block.executions * block.size
        share = cost / total if total else 0.0
        span = f"+{block.first - code.start:05x}..+{block.last - code.start:05x}"
        lines.append(f"{cost:>14,} {share:6.1%}  {block.executions:>12,} x {block.size:>3}  {span}  {block.text}")
    return lines


def annotate(profile_directory: pathlib.Path, wanted: str, top: int, blocks: bool) -> int:
    perf_map_path = only_perf_map(profile_directory)
    with perf_map_path.open(encoding="utf-8") as map_lines:
        perf_map = PerfMap(map_lines)
    matches = perf_map.methods_containing(wanted)
    if not matches or len(matches) > 5:
        print(f"{len(matches)} JIT methods contain {wanted!r}; name one to five", file=sys.stderr)
        print("\n".join(code.name for code in matches[:20]), file=sys.stderr)
        return 2
    dumps = sorted(profile_directory.glob("jit-*.dump"))
    if len(dumps) != 1:
        print(f"{profile_directory} holds {len(dumps)} jitdumps; profile writes one", file=sys.stderr)
        return 2
    loads = read_jitdump(dumps[0].read_bytes())
    with (profile_directory / "callgrind.out").open(encoding="utf-8") as callgrind_lines:
        costs = instruction_costs(callgrind_lines, matches)
    for method in matches:
        if method.start not in loads:
            print(f"the jitdump holds no code for {method.name} at {method.start:#x}", file=sys.stderr)
            return 1
        code = loads[method.start]
        instructions = disassemble(code)
        report = block_report(code, instructions, costs, top) if blocks else annotate_report(code, instructions, costs, perf_map, top)
        print("\n".join(report))
    return 0


def profile(out: pathlib.Path, command: Sequence[str], top: int) -> int:
    if shutil.which("valgrind") is None:
        print("valgrind is not on PATH; install it (for example apt-get install valgrind).", file=sys.stderr)
        return 2
    out.mkdir(parents=True, exist_ok=True)
    caches = (*out.glob(JIT_SUMMARY), *out.glob(METHODS_CACHE), *out.glob(NATIVE_CACHE))
    for stale in (*out.glob("perf-*.map"), *out.glob("jit-*.dump"), *caches):
        stale.unlink()
    callgrind = out / "callgrind.out"
    summary = out / JIT_SUMMARY
    environment = {
        **os.environ,
        **RUNTIME_ENVIRONMENT,
        "DOTNET_PerfMapJitDumpPath": str(out),
        "DOTNET_JitStdOutFile": str(summary.resolve()),
    }
    # Older valgrind builds cannot reserve the runtime's default GC address-space
    # range; a bounded hard limit is deterministic and does not change hot-path code.
    environment.setdefault("DOTNET_GCHeapHardLimit", "0x20000000")
    environment.setdefault("DOTNET_ROLL_FORWARD", "Major")
    completed = subprocess.run(
        ["valgrind", *CALLGRIND_OPTIONS, f"--callgrind-out-file={callgrind}", *command], env=environment, check=False
    )
    maps = sorted(out.glob("perf-*.map"))
    if completed.returncode != 0 or len(maps) != 1:
        print(f"callgrind exited {completed.returncode} and wrote {len(maps)} perf map(s) in {out}", file=sys.stderr)
        return 1
    print(f"perf map: {maps[0]}")
    print("\n".join(method_report(read_attribution(callgrind, maps[0]), top)))
    if not summary.exists():
        print(f"the JIT wrote no {summary}, so nothing shows every method ran FullOpts", file=sys.stderr)
        return 1
    summary_lines = summary.read_text(encoding="utf-8").splitlines()
    if not has_fullopts_compiles(summary_lines):
        print(f"{summary} contains no FullOpts compile rows; cannot verify the profile", file=sys.stderr)
        return 1
    fallbacks = minopts_fallbacks(summary_lines)
    if fallbacks:
        print(f"{len(fallbacks)} method(s) fell back to MinOpts, so their counts are not production code:", file=sys.stderr)
        print("\n".join(fallbacks[:top]), file=sys.stderr)
        return 1
    return 0


SELF_TEST_MAP = "1000 100 Hot::Loop()\n1100 40 Hot::Leaf()\n"
SELF_TEST_CALLGRIND = """ob=/usr/lib/libcoreclr.so
fn=0x10
0x10 0 7
ob=???
fn=0x1000
0x1000 0 5
0x1010 0 3
cfn=0x1100
calls=4 0x1100 0
0x1010 0 80
fn=0x1100
0x1100 0 20
0x1104 0 60
0x2000 0 2
"""


def self_test_quiet_sum() -> list[str]:
    failures = []
    baseline = [
        ("A-1", collections.Counter({"Hot": 1_000_000, "Gc": 500, "Steady": 70})),
        ("A-2", collections.Counter({"Hot": 1_000_050, "Gc": 900, "Steady": 70, "Rare": 3})),
    ]
    arm = ("B-1", collections.Counter({"Hot": 990_000, "Gc": 100, "Steady": 70, "New": 2_000}))
    noisy = noisy_methods([counts for _, counts in baseline])
    if noisy != {"Gc", "Rare"}:
        failures.append(f"noisy {noisy}: a 0.005 % drift is quiet, and a method absent from one run is noisy")
    if quiet_sum(arm[1], noisy) != 992_070:
        failures.append(f"quiet sum {quiet_sum(arm[1], noisy)}: a method only the arm adds must be charged")
    report = quiet_sum_report(baseline, [arm], 2)
    if not any(line.endswith("B-1") and "-0.802%" in line for line in report):
        failures.append("the arm's change against the baseline mean, " + " | ".join(report))
    if report[-2:] != [f"{-10_025:>+16,}  Hot", f"{2_000:>+16,}  New"]:
        failures.append(f"the arm's largest quiet changes {report[-2:]}")
    all_noisy_baseline = [
        (f"A-{index}", collections.Counter({"Hot": 1_000_000 + index * 1_000}))
        for index in range(1, 5)
    ]
    noisy_report = quiet_sum_report(all_noisy_baseline, [("B-1", collections.Counter({"Hot": 2_000_000}))], 2)
    if not any("zero quiet reference" in line for line in noisy_report):
        failures.append(f"an all-noisy quiet sum report must be explicit, {noisy_report}")
    two_modes = [collections.Counter({"Hot": 1_000_000, "Grow": 1_000}) for _ in range(QUIET_BASELINE_RUNS)]
    two_modes[1]["Grow"] = 11_000
    if not 0.009 < held_out_spread(two_modes) < 0.011:
        failures.append(f"held-out spread {held_out_spread(two_modes)}: a run in a mode the others never saw must show")
    all_noisy = [
        collections.Counter({"Hot": 1_000_000}),
        collections.Counter({"Hot": 1_100_000}),
        collections.Counter({"Hot": 1_050_000}),
        collections.Counter({"Hot": 900_000}),
    ]
    if not math.isinf(held_out_spread(all_noisy)):
        failures.append("an empty held-out quiet sum must read as noisy infinity, not divide by zero")
    tied = ("B-2", collections.Counter({"Hot": 1_000_025, "Steady": 70, "Beta": 5, "Alpha": 5}))
    if quiet_sum_report(baseline, [tied], 2)[-2:] != [f"{5:>+16,}  Alpha", f"{5:>+16,}  Beta"]:
        failures.append("equal changes must list by name, or the report's order depends on the hash seed")
    native = [
        collections.Counter({"???": 1_000, "libc.so.6": 10}),
        collections.Counter({"???": 1_002, "libc.so.6": 10}),
    ]
    native_lines = native_report(native, [collections.Counter({"???": 800, "libc.so.6": 10})], ["B-1"])
    if native_lines[1:] != [
        f"{1_001:>16,} {2 / 1_001:8.3%}  ???  {-201 / 1_001:+8.3%} B-1",
        f"{10:>16,} {0:8.3%}  libc.so.6  {0:+8.3%} B-1",
    ]:
        failures.append(f"native objects must show the baseline spread and each arm's change, {native_lines}")
    arm_only_lines = native_report(native, [collections.Counter({"???": 1_001, "libz.so": 7})], ["B-2"])
    if arm_only_lines[-1] != f"{0:>16,} {0:8.3%}  libz.so  +7 new B-2":
        failures.append(f"an object only an arm reached must show its whole count, {arm_only_lines}")
    before = collections.Counter({"Solver::Weigh(": 100, "Solver::Rank(": 50, "Other": 7})
    after = collections.Counter({"Solver::Weigh(": 60, "Solver::Rank(": 55, "Solver::Fast(": 10, "Other": 7})
    if diff_report(before, after, ["Solver::"], 5)[1:] != [
        f"{100:>16,} {60:>16,} {-40:>+16,}  Solver::Weigh(",
        f"{0:>16,} {10:>16,} {10:>+16,}  Solver::Fast(",
        f"{50:>16,} {55:>16,} {5:>+16,}  Solver::Rank(",
        f"{150:>16,} {125:>16,} {-25:>+16,} {-25 / 150:+8.3%}  methods named",
    ]:
        failures.append(f"diff must list named changes largest first, a method only one run has, then their sum: {diff_report(before, after, ['Solver::'], 5)}")
    name = "Game.Move /* MT: 0x5f5f9fb0 */ [Json] dynamicClass::.ctor(Game.Location /* MT: 0x5f5f48e8 */)"
    if METHOD_TABLE_ADDRESS.sub("", name) != "Game.Move [Json] dynamicClass::.ctor(Game.Location)":
        failures.append("method-table addresses must leave a dynamic method's name")
    return failures


def self_test_annotate() -> list[str]:
    failures = []
    name = "Hot::Loop()"
    code = bytes([0x90, 0xE8, 0x00, 0x00, 0x00, 0x00, 0xC3])  # nop; call +0; ret
    header = JITDUMP_HEADER.pack(JITDUMP_MAGIC, 1, JITDUMP_HEADER.size, 62, 0, 1, 0, 0)
    fields = JITDUMP_CODE_LOAD_FIELDS.pack(1, 1, 0x1000, 0x1000, len(code), 0) + name.encode() + b"\0" + code
    record = JITDUMP_RECORD.pack(JITDUMP_CODE_LOAD, JITDUMP_RECORD.size + len(fields), 0) + fields
    truncated = JITDUMP_RECORD.pack(JITDUMP_CODE_LOAD, 4096, 0)
    loads = read_jitdump(header + record + truncated)
    if list(loads) != [0x1000] or loads[0x1000].name != name or loads[0x1000].code != code:
        failures.append(f"jitdump records {loads}: one code load, and a truncated record is ignored")
    if loads[0x1000].machine != 62:
        failures.append(f"jitdump machine {loads[0x1000].machine}, wanted 62")
    if objdump_arguments(62) != ["-m", "i386:x86-64", "-M", "intel"] or objdump_arguments(183) != ["-m", "aarch64"]:
        failures.append("jitdump machine type must select the matching objdump architecture")
    try:
        objdump_arguments(999)
        failures.append("an unknown jitdump machine type must fail")
    except ValueError:
        pass
    lines = "0x1000 0 5\ncalls=4 0x1100 0\n0x1001 0 80\n0x1001 0 2\n0x1006 0 3\n0x2000 0 9\n".splitlines()
    costs = instruction_costs(lines, [CodeRange(0x1000, 0x1007, name)])
    if costs.self_costs != collections.Counter({0x1000: 5, 0x1001: 2, 0x1006: 3}) or costs.calls != {0x1001: [4, 80]}:
        failures.append(f"instruction costs {costs}: a call's inclusive cost is not its site's self cost")
    if shutil.which("objdump") is not None and platform.machine().lower() in ("x86_64", "amd64"):
        instructions = disassemble(loads[0x1000])
        if [address for address, _ in instructions] != [0x1000, 0x1001, 0x1006]:
            failures.append(f"disassembly {instructions}")
        report = annotate_report(loads[0x1000], instructions, costs, PerfMap(["1000 7 Hot::Loop()"]), 2)
        if not report[0].endswith("10 self instructions") or "[4 calls, 80 inclusive]" not in report[3]:
            failures.append(f"annotate report {report}")
    listing = [(0x1000, "nop"), (0x1001, "nop"), (0x1002, "nop"), (0x1003, "ret")]
    counted = InstructionCosts(collections.Counter({0x1000: 3, 0x1001: 3, 0x1002: 7}), {})
    blocks = block_report(loads[0x1000], listing, counted, 5)
    if blocks[0] != f"{name}: 3 blocks, 13 self instructions" or "3 x   2  +00000..+00001" not in blocks[2]:
        failures.append(f"block report {blocks}: equal adjacent counts are one block, costliest first")
    return failures


def self_test() -> int:
    attribution = attribute(SELF_TEST_CALLGRIND.splitlines(keepends=True), PerfMap(SELF_TEST_MAP.splitlines()))
    failures = []
    if attribution.total != 97:
        failures.append(f"total {attribution.total}, wanted 97: the call's inclusive 80 must not count as self cost")
    if attribution.by_method != collections.Counter({"Hot::Leaf()": 80, "Hot::Loop()": 8}):
        failures.append(f"methods {dict(attribution.by_method)}")
    if attribution.by_native_object != collections.Counter({"libcoreclr.so": 7, "???": 2}):
        failures.append(f"native objects {dict(attribution.by_native_object)}: an unmapped address keeps its object")
    if attribution.calls != {("Hot::Loop()", "Hot::Leaf()"): [4, 80]}:
        failures.append(f"calls {attribution.calls}")
    if caller_report(attribution, "Leaf", 5) != [f"{4:>14,} calls {80:>16,} inclusive  Hot::Loop()  ->  Hot::Leaf()"]:
        failures.append("the callers report")
    summary = [
        "   1: JIT compiled Hot:Loop() [FullOpts, IL size=10, code size=20]",
        "   2: JIT compiled Hot:Caller() [FullOpts, IL size=10, code size=20]",
        "   3: JIT compiled Hot:Caller() [MinOpts, IL size=10, code size=20]",
        "   4: JIT compiled Program:Main(System.String[]) [Tier-0 switched MinOpts, IL size=29237, code size=7]",
    ]
    if RUNTIME_ENVIRONMENT.get("DOTNET_JitEnableOptionalRelocs") != "0":
        failures.append("profile must turn optional relocations off, or callers fall back to MinOpts under valgrind")
    if not has_fullopts_compiles(summary) or has_fullopts_compiles([]):
        failures.append("a JIT summary must contain at least one FullOpts compile row")
    if minopts_fallbacks(summary) != ["Hot:Caller()"]:
        failures.append(f"fallbacks {minopts_fallbacks(summary)}: only a bare MinOpts compile is a fallback")
    with tempfile.TemporaryDirectory() as directory:
        callgrind, perf_map = pathlib.Path(directory, "callgrind.out"), pathlib.Path(directory, "perf-1.map")
        callgrind.write_text(SELF_TEST_CALLGRIND, encoding="utf-8")
        perf_map.write_text(SELF_TEST_MAP, encoding="utf-8")
        if read_attribution(callgrind, perf_map).by_method != attribution.by_method:
            failures.append("reading the files disagrees with reading the lines")
        callgrind.write_text("", encoding="utf-8")
        try:
            method_counts(pathlib.Path(directory))
            failures.append("a profile still being written must not read as zero instructions")
        except ValueError:
            pass
        if any(pathlib.Path(directory, cache).exists() for cache in (METHODS_CACHE, NATIVE_CACHE)):
            failures.append("a profile still being written must not leave a cached empty count")
    failures.extend(self_test_quiet_sum())
    failures.extend(self_test_annotate())
    for failure in failures:
        print(f"self-test: {failure}", file=sys.stderr)
    print(f"count-instructions self-test: {'FAILED' if failures else 'passed'}")
    return 1 if failures else 0


def main(argv: Sequence[str]) -> int:
    if "--self-test" in argv:
        return self_test()
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    verbs = parser.add_subparsers(dest="verb", required=True)
    run = verbs.add_parser("profile", help="run a command under callgrind and print its hottest JIT methods")
    run.add_argument("--out", type=pathlib.Path, required=True)
    run.add_argument("--top", type=int, default=30)
    run.add_argument("command", nargs=argparse.REMAINDER, help="-- then the command, e.g. dotnet <bench.dll> <verb>")
    read = verbs.add_parser("attribute", help="re-read a profile's callgrind.out and perf map")
    callers = verbs.add_parser("callers", help="who calls the methods whose name contains TEXT, and what it costs them")
    for verb in (read, callers):
        verb.add_argument("callgrind", type=pathlib.Path)
        verb.add_argument("perf_map", type=pathlib.Path)
        verb.add_argument("--top", type=int, default=30)
    callers.add_argument("wanted")
    quiet = verbs.add_parser("quiet-sum", help="each run's instructions outside the methods its baseline runs vary in")
    quiet.add_argument("--baseline", type=pathlib.Path, nargs="+", required=True, help=f"{QUIET_BASELINE_RUNS} or more profile dirs of main")
    quiet.add_argument("--arm", type=pathlib.Path, nargs="*", default=[], help="profile dirs of the arms to read")
    quiet.add_argument("--top", type=int, default=10)
    changed = verbs.add_parser("diff", help="each method's self-count change from one profile dir to another")
    changed.add_argument("before", type=pathlib.Path)
    changed.add_argument("after", type=pathlib.Path)
    changed.add_argument("--match", nargs="*", default=[], help="only methods whose name contains one of these texts")
    changed.add_argument("--top", type=int, default=20)
    annotated = verbs.add_parser("annotate", help="one method's disassembly with each instruction's self count")
    annotated.add_argument("profile_directory", type=pathlib.Path)
    annotated.add_argument("wanted")
    annotated.add_argument("--top", type=int, default=20)
    annotated.add_argument("--blocks", action="store_true", help="print the costliest runs of equally counted instructions")
    arguments = parser.parse_args(argv)
    if arguments.verb == "profile":
        command = arguments.command[1:] if arguments.command[:1] == ["--"] else arguments.command
        if not command:
            parser.error("profile needs -- and a command")
        return profile(arguments.out, command, arguments.top)
    if arguments.verb == "quiet-sum":
        if len(arguments.baseline) < QUIET_BASELINE_RUNS:
            parser.error(f"quiet-sum needs {QUIET_BASELINE_RUNS} or more baseline runs to tell noise from a change")
        runs = [(str(path), *profile_counts(path)) for path in (*arguments.baseline, *arguments.arm)]
        methods = [(label, counts) for label, counts, _ in runs]
        split = len(arguments.baseline)
        native = [objects for _, _, objects in runs]
        print("\n".join(quiet_sum_report(methods[:split], methods[split:], arguments.top, native)))
        return 0
    if arguments.verb == "diff":
        (before, before_native), (after, after_native) = profile_counts(arguments.before), profile_counts(arguments.after)
        native_pair = None if arguments.match else (before_native, after_native)
        print("\n".join(diff_report(before, after, arguments.match, arguments.top, native_pair)))
        return 0
    if arguments.verb == "annotate":
        return annotate(arguments.profile_directory, arguments.wanted, arguments.top, arguments.blocks)
    attribution = read_attribution(arguments.callgrind, arguments.perf_map)
    if arguments.verb == "attribute":
        print("\n".join(method_report(attribution, arguments.top)))
    else:
        print("\n".join(caller_report(attribution, arguments.wanted, arguments.top)))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
