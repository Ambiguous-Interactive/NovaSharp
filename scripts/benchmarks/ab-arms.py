#!/usr/bin/env python3
"""Time saved NovaSharp scenario binaries in alternating A/B order and apply the adoption rule.

Arm A is the baseline and arm B the candidate, each a saved `WallstopStudios.NovaSharp.PerfScenarios.dll` output
directory under `<arms>/<letter>/`, built before the first run (never build while measuring). Copy the same
directory into both arms for a null-arm run. One `run` is one round: it holds the heavy lock, samples the
`/proc/stat` busy share over each child run (net of the child's own CPU), gives each run its own `--out`, and
compares every output with timing keys stripped. A run is flagged when the external busy share is over the limit,
or when its CPU time is over 1.5 times its arm's fastest run in the round: load from outside the container never
shows in the busy share but doubles runs' CPU time, while heterogeneous cores spread it below 1.5 times. `verdict`
reads the rounds in order: outputs must be equal; B winning every pair in two rounds of opposite order (at least
4 pairs each) qualifies; otherwise the last round's minimum and median decide at 3 %, and a mixed read asks for a
5-pair re-read. It cannot see the correctness controls, so "qualifies" means adopt once they are green.
`--changing` reads a declared output change: each arm must repeat its own output, and only the 3 % bar decides,
never the every-pair path.

    python3 scripts/benchmarks/ab-arms.py run --arms artifacts/instruction-count/arms --order ABABBABA --tag r1 -- --scenario ExecIncr
    python3 scripts/benchmarks/ab-arms.py run --arms artifacts/instruction-count/arms --order BABAABAB --tag r2 -- --scenario ExecIncr
    python3 scripts/benchmarks/ab-arms.py verdict artifacts/ab/r1.json artifacts/ab/r2.json
"""

from __future__ import annotations

import argparse
import hashlib
import json
import os
import pathlib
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
BAR = 0.03
EVERY_PAIR_MINIMUM = 4
REREAD_PAIRS = 5
BUSY_LIMIT = 0.5
CPU_LIMIT = 1.5
TIMING_KEYS = ("millis", "seconds", "elapsed", "timing", "nanos", "ticks")
CONTROLS = "adopt only once every correctness control is green"


@dataclass(frozen=True)
class Run:
    index: int
    arm: str
    busy: float
    wall: float
    cpu: float
    digest: str
    scenario: float = 0.0


@dataclass(frozen=True)
class Round:
    order: str
    runs: tuple[Run, ...]


def check_order(order: str) -> None:
    """Refuses an order that does not split into adjacent pairs of one A and one B."""
    if len(order) < 2 or len(order) % 2 != 0 or set(order) - {"A", "B"}:
        raise ValueError(f"order {order!r} must be an even run of A and B")
    for start in range(0, len(order), 2):
        if sorted(order[start : start + 2]) != ["A", "B"]:
            raise ValueError(f"order {order!r}: pair {start // 2 + 1} is not one A and one B")


def reversed_order(order: str) -> str:
    return order.translate(str.maketrans("AB", "BA"))


def strip_timing(node: Any, keys: Sequence[str] = TIMING_KEYS) -> Any:
    """The output with every key naming a timing removed, at any depth."""
    if isinstance(node, dict):
        return {key: strip_timing(value, keys) for key, value in node.items() if not any(part in key.lower() for part in keys)}
    if isinstance(node, list):
        return [strip_timing(value, keys) for value in node]
    return node


def digest(node: Any) -> str:
    return hashlib.sha256(json.dumps(node, sort_keys=True).encode("utf-8")).hexdigest()


def folder_output(folder: pathlib.Path, globs: Sequence[str], keys: Sequence[str]) -> dict[str, Any]:
    """Each file the globs match, by its path in the folder: JSON without timing keys, other files as their hash."""
    files = sorted({path for pattern in globs for path in folder.glob(pattern) if path.is_file()})
    if not files:
        raise FileNotFoundError(f"no file under {folder} matches {list(globs)}")
    output: dict[str, Any] = {}
    for path in files:
        name = path.relative_to(folder).as_posix()
        if path.suffix == ".json":
            output[name] = strip_timing(json.loads(path.read_text(encoding="utf-8")), keys)
        else:
            output[name] = hashlib.sha256(path.read_bytes()).hexdigest()
    return output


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


def scoring_time(run: Run) -> float:
    """Scenario elapsed seconds when reported, otherwise process wall time for folder verbs."""
    return run.scenario if run.scenario > 0.0 else run.wall


@dataclass(frozen=True)
class Reading:
    pairs: int
    b_wins: int
    minimum: float
    median: float
    bar: str
    busy_flagged: int
    cpu_flagged: int
    outputs_equal: bool


def read_round(round_: Round, busy_limit: float = BUSY_LIMIT) -> Reading:
    a = [scoring_time(run) for run in round_.runs if run.arm == "A"]
    b = [scoring_time(run) for run in round_.runs if run.arm == "B"]
    pair_list = pairs(round_.runs)
    minimum = gain(min(a), min(b))
    median = gain(statistics.median(a), statistics.median(b))
    if minimum >= BAR and median >= BAR:
        bar = "adopt"
    elif minimum < BAR and median < BAR:
        bar = "negative"
    else:
        bar = "mixed"
    return Reading(
        pairs=len(pair_list),
        b_wins=sum(1 for baseline, candidate in pair_list if scoring_time(candidate) < scoring_time(baseline)),
        minimum=minimum,
        median=median,
        bar=bar,
        busy_flagged=sum(1 for run in round_.runs if run.busy > busy_limit),
        cpu_flagged=sum(1 for run in round_.runs if run.cpu > CPU_LIMIT * min(other.cpu for other in round_.runs if other.arm == run.arm)),
        outputs_equal=len({run.digest for run in round_.runs}) == 1,
    )


def verdict(rounds: Sequence[Round], busy_limit: float = BUSY_LIMIT, changing: bool = False) -> str:
    """The rule's answer for these rounds, read in order; `changing` accepts arms whose outputs differ."""
    if not rounds:
        raise ValueError("no rounds")
    if changing:
        if any(len({run.digest for round_ in rounds for run in round_.runs if run.arm == arm}) != 1 for arm in "AB"):
            return "refused: an arm's output differs between its own runs, so it does not repeat"
    elif len({run.digest for round_ in rounds for run in round_.runs}) != 1:
        return "refused: outputs differ, so this is no speedup"
    readings = [read_round(round_, busy_limit) for round_ in rounds]
    flagged = [str(index + 1) for index, reading in enumerate(readings) if reading.busy_flagged or reading.cpu_flagged]
    if flagged:
        return f"inconclusive: round {', '.join(flagged)} ran over the busy or CPU limit; read it again"
    if len(rounds) >= 2 and not changing:
        first, second = readings[0], readings[1]
        reversed_pair = rounds[1].order == reversed_order(rounds[0].order)
        if (
            reversed_pair
            and min(first.pairs, second.pairs) >= EVERY_PAIR_MINIMUM
            and first.b_wins == first.pairs
            and second.b_wins == second.pairs
        ):
            return f"qualifies: B won every pair in two rounds of opposite order; {CONTROLS}"
    if not changing and len(rounds) == 1 and readings[0].b_wins == readings[0].pairs and readings[0].pairs >= EVERY_PAIR_MINIMUM:
        return f"open: B won every pair; run the reverse order {reversed_order(rounds[0].order)} next"
    last = readings[-1]
    if last.bar == "mixed":
        if last.pairs >= REREAD_PAIRS and len(rounds) > 1 and readings[-2].bar == "mixed":
            return "unresolved: two mixed reads; the effect is below what this host resolves"
        return f"re-read: the last round is mixed; run {REREAD_PAIRS} pairs"
    if last.bar == "adopt":
        return f"qualifies: the last round's minimum and median are both at or above 3 %; {CONTROLS}"
    return "negative: the last round's minimum and median are both below 3 %"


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
    out_flag: str,
    lock: bool,
    keys: Sequence[str],
    compare: Sequence[str] = (),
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
            out = out_dir / f"{tag}-{index}-{arm}{'' if compare else '.json'}"
            if out.exists():
                raise FileExistsError(
                    f"{out} exists, and a verb may resume from it; use a new tag"
                )
            command = ["dotnet", str((arms / arm / BENCH_DLL).resolve()), *verb]
            if "--warmup" not in verb:
                command.append("--warmup")
            command.append(f"{out_flag}{out}")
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
            scenario = 0.0
            if compare:
                output = folder_output(out, compare, keys)
            else:
                payload = json.loads(out.read_text(encoding="utf-8"))
                scenario_ms = payload.get("elapsedMilliseconds")
                if isinstance(scenario_ms, (int, float)) and scenario_ms > 0:
                    scenario = scenario_ms / 1000.0
                output = strip_timing(payload, keys)
            runs.append(
                Run(
                    index,
                    arm,
                    round(busy, 3),
                    round(wall, 3),
                    round(cpu, 3),
                    digest(output),
                    scenario,
                )
            )
            print(
                f"{index} {arm} busy={busy:.3f} wall={wall:.2f}s scenario={scenario:.4f}s cpu={cpu:.2f}s",
                flush=True,
            )
    return Round(order, tuple(runs))


def save(round_: Round, path: pathlib.Path) -> None:
    path.write_text(json.dumps({"order": round_.order, "runs": [asdict(run) for run in round_.runs]}, indent=1) + "\n", encoding="utf-8")


def load(path: pathlib.Path) -> Round:
    raw = json.loads(path.read_text(encoding="utf-8"))
    return Round(raw["order"], tuple(Run(**run) for run in raw["runs"]))


def describe(round_: Round) -> list[str]:
    reading = read_round(round_)
    lines = [
        f"pair {a.index}-{b.index}: A {scoring_time(a):.4f} B {scoring_time(b):.4f} "
        f"({gain(scoring_time(a), scoring_time(b)) * 100:+.1f} %; wall {a.wall:.2f}/{b.wall:.2f}s)"
        for a, b in pairs(round_.runs)
    ]
    lines.append(
        f"{round_.order}: B won {reading.b_wins} of {reading.pairs}; min {reading.minimum * 100:+.1f} %, "
        f"median {reading.median * 100:+.1f} % ({reading.bar}); outputs {'equal' if reading.outputs_equal else 'DIFFER'}; "
        f"{reading.busy_flagged} run(s) over the busy limit, {reading.cpu_flagged} over {CPU_LIMIT} times their arm's fastest CPU"
    )
    return lines


def fixture(
    order: str, walls: Sequence[float], digests: Sequence[str] | None = None, busy: float = 0.1, cpus: Sequence[float] | None = None
) -> Round:
    return Round(
        order,
        tuple(
            Run(index, arm, busy, wall, cpu, (digests or ["same"] * len(order))[index])
            for index, (arm, wall, cpu) in enumerate(zip(order, walls, cpus or walls, strict=True))
        ),
    )


def self_test() -> int:
    """Hand cases for each answer; each must be able to fail."""
    cases: list[tuple[str, Callable[[], object], object]] = [
        ("a split pair is refused", lambda: _raises(lambda: check_order("AABB")), True),
        ("an odd order is refused", lambda: _raises(lambda: check_order("ABA")), True),
        ("the reverse swaps every arm", lambda: reversed_order("ABABBABA"), "BABAABAB"),
        ("timing keys go at any depth", lambda: strip_timing({"a": 1, "serveMilliseconds": 2, "x": [{"elapsedSeconds": 3, "b": 4}]}), {"a": 1, "x": [{"b": 4}]}),
        ("a timing key matches in any case", lambda: strip_timing({"WallTicks": 1, "b": 2}), {"b": 2}),
        ("a scenario timing key is stripped", lambda: strip_timing({"scenario": "ExecIncr", "result": 7, "elapsedMilliseconds": 1.2}), {"scenario": "ExecIncr", "result": 7}),
        ("child CPU is removed from host busy share", lambda: round(external_busy_share((1000, 600, 4), (1100, 650, 4), 1.0, 10.0), 4), 0.475),
        ("external load clamps at zero", lambda: external_busy_share((1000, 900, 4), (1100, 1000, 4), 2.0, 10.0), 0.0),
        ("missing proc stat is neutral", lambda: external_busy_share(None, (1100, 650, 4), 1.0, 10.0), 0.0),
        ("FullOpts JIT summary passes", lambda: jit_summary_is_optimized("JIT compiled Hot::Loop() [FullOpts, IL size=1]\n"), True),
        ("MinOpts or empty JIT summary fails", lambda: [jit_summary_is_optimized("JIT compiled Hot::Loop() [MinOpts, IL size=1]\n"), jit_summary_is_optimized("")], [False, False]),
        ("scenario time outranks faster startup", lambda: round(read_round(Round("AB", (Run(0, "A", 0.1, 0.08, 0.08, "same", 0.02), Run(1, "B", 0.1, 0.06, 0.06, "same", 0.03)))).minimum, 3), -0.5),
        ("a null arm is not an adoption", lambda: verdict([fixture("ABAB", [10, 10, 10, 10])]).split(":")[0], "negative"),
        ("pairs come back as (A, B)", lambda: [(a.arm, b.arm) for a, b in pairs(fixture("ABBA", [1, 2, 3, 4]).runs)], [("A", "B"), ("A", "B")]),
        ("unanimous in both orders adopts", lambda: verdict([fixture("ABABBABA", [10, 9] * 2 + [9, 10] * 2), fixture("BABAABAB", [9, 10] * 2 + [10, 9] * 2)]), f"qualifies: B won every pair in two rounds of opposite order; {CONTROLS}"),
        ("unanimous but the same order twice is not the every-pair path", lambda: verdict([fixture("ABABBABA", [10, 9.9] * 2 + [9.9, 10] * 2)] * 2).split(":")[0], "negative"),
        ("a lost pair in round 1 closes the every-pair path", lambda: verdict([fixture("ABABBABA", [10, 9.9, 9.9, 10] + [9.9, 10] * 2), fixture("BABAABAB", [9.9, 10] * 2 + [10, 9.9] * 2)]).split(":")[0], "negative"),
        ("a lost pair in round 2 closes it too", lambda: verdict([fixture("ABABBABA", [10, 9.9] * 2 + [9.9, 10] * 2), fixture("BABAABAB", [10.1, 10] + [9.9, 10] + [10, 9.9] * 2)]).split(":")[0], "negative"),
        ("one mixed read after a clear one asks again", lambda: verdict([fixture("ABAB", [10, 9, 10, 9]), fixture("ABBAABBAAB", [10, 9, 10, 10, 10, 10, 10, 10, 10, 10])]).split(":")[0], "re-read"),
        ("one unanimous round asks for the reverse", lambda: verdict([fixture("ABABBABA", [10, 9.9] * 2 + [9.9, 10] * 2)]), "open: B won every pair; run the reverse order BABAABAB next"),
        ("a changed output refuses", lambda: verdict([fixture("ABAB", [10, 5, 10, 5], ["x", "y", "x", "y"])]).split(":")[0], "refused"),
        ("a declared change reads the 3 % bar", lambda: verdict([fixture("ABBAAB", [10, 9.6, 9.5, 10, 10, 9.7], ["x", "y", "y", "x", "x", "y"])], changing=True).split(":")[0], "qualifies"),
        ("a declared change whose arm does not repeat refuses", lambda: verdict([fixture("ABAB", [10, 5, 10, 5], ["x", "y", "x", "z"])], changing=True).split(":")[0], "refused"),
        ("a declared change never takes the every-pair path", lambda: verdict([fixture("ABABBABA", [10, 9.9] * 2 + [9.9, 10] * 2, ["x", "y"] * 2 + ["y", "x"] * 2), fixture("BABAABAB", [9.9, 10] * 2 + [10, 9.9] * 2, ["y", "x"] * 2 + ["x", "y"] * 2)], changing=True).split(":")[0], "negative"),
        ("a busy run is inconclusive", lambda: verdict([fixture("ABAB", [10, 5, 10, 5], busy=0.9)]).split(":")[0], "inconclusive"),
        ("session 515's doubled train run is inconclusive at a quiet busy share", lambda: verdict([fixture("ABAB", [23.9, 21.4, 47.5, 22.6], cpus=[23, 21, 47, 22])]).split(":")[0], "inconclusive"),
        ("a P and E core spread is no flag", lambda: read_round(fixture("ABAB", [10, 10, 13, 13], cpus=[10, 10, 13.5, 13.5])).cpu_flagged, 0),
        ("an arm twice as slow in every run is no flag", lambda: read_round(fixture("ABAB", [10, 20, 10, 20])).cpu_flagged, 0),
        ("both under 3 % is negative", lambda: verdict([fixture("ABAB", [10, 9.9, 10, 10.1])]).split(":")[0], "negative"),
        ("both at 3 % or more qualifies", lambda: verdict([fixture("ABBAAB", [10, 9.6, 9.5, 10, 10, 9.7])]).split(":")[0], "qualifies"),
        ("min over and median under is mixed", lambda: verdict([fixture("ABBAAB", [10, 9, 10, 10, 10, 10])]).split(":")[0], "re-read"),
        ("two mixed reads end unresolved", lambda: verdict([fixture("ABBAAB", [10, 9, 10, 10, 10, 10]), fixture("ABBAABBAAB", [10, 9, 10, 10, 10, 10, 10, 10, 10, 10])]).split(":")[0], "unresolved"),
        ("session 457's rounds qualify on the re-read", lambda: verdict([
            fixture("ABABBABA", [23.52, 20.42, 22.99, 21.76, 20.72, 21.57, 23.53, 24.35]),
            fixture("BABAABAB", [22.98, 20.75, 20.56, 22.63, 20.67, 21.21, 20.80, 19.52]),
            fixture("ABBAABBAAB", [20.59, 19.49, 20.54, 20.35, 20.38, 20.47, 19.51, 20.34, 21.69, 19.49]),
        ]).split(":")[0], "qualifies"),
    ]
    failures = 0
    with tempfile.TemporaryDirectory(prefix="ab-arms-") as scratch:
        cases.extend(folder_cases(pathlib.Path(scratch)))
        for name, act, expected in cases:
            actual = act()
            if actual != expected:
                failures += 1
                print(f"FAIL {name}: expected {expected!r}, got {actual!r}")
    print(f"ab-arms self-test: {len(cases) - failures} of {len(cases)} cases pass")
    return 1 if failures else 0


def folder_cases(root: pathlib.Path) -> list[tuple[str, Callable[[], object], object]]:
    """Run folders written under root, compared the way a `--compare` round compares them."""

    def written(name: str, files: dict[str, bytes]) -> pathlib.Path:
        folder = root / name
        for relative, content in files.items():
            (folder / relative).parent.mkdir(parents=True, exist_ok=True)
            (folder / relative).write_bytes(content)
        return folder

    globs = ("*/best.*", "*/hall-of-fame.json")
    base = {"t/best.json": b'{"fitness": 1, "elapsedSeconds": 3}', "t/best.chromosome": b"\x01\x02", "t/metrics.jsonl": b"a"}
    same = written("same", base)
    retimed = written("retimed", {**base, "t/best.json": b'{"fitness": 1, "elapsedSeconds": 9}', "t/metrics.jsonl": b"b"})
    rebytes = written("rebytes", {**base, "t/best.chromosome": b"\x01\x03"})
    empty = written("empty", {"t/metrics.jsonl": b"a"})

    def read(folder: pathlib.Path) -> str:
        return digest(folder_output(folder, globs, TIMING_KEYS))

    def missing() -> bool:
        try:
            folder_output(empty, globs, TIMING_KEYS)
        except FileNotFoundError:
            return True
        return False

    return [
        ("a folder's JSON drops its timing keys and unmatched files are ignored", lambda: read(same) == read(retimed), True),
        ("a changed binary output differs", lambda: read(same) == read(rebytes), False),
        ("a folder whose globs match nothing is refused", missing, True),
        ("files are named by their path in the folder", lambda: sorted(folder_output(same, globs, TIMING_KEYS)), ["t/best.chromosome", "t/best.json"]),
    ]


def _raises(action: Callable[[], object]) -> bool:
    try:
        action()
    except ValueError:
        return True
    return False


def main(argv: Sequence[str]) -> int:
    if list(argv) == ["--self-test"]:
        return self_test()
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = parser.add_subparsers(dest="command", required=True)
    run = commands.add_parser("run", help="time one round")
    run.add_argument("--arms", type=pathlib.Path, required=True, help="folder holding A/ and B/ saved bench builds")
    run.add_argument("--order", required=True, help="e.g. ABABBABA; adjacent letters pair")
    run.add_argument("--tag", required=True, help="names this round's outputs and summary")
    run.add_argument("--out-dir", type=pathlib.Path, default=pathlib.Path("artifacts/ab"))
    run.add_argument("--out-flag", default="--out=", help="the verb's output option, joined to the path")
    run.add_argument("--ignore-key", action="append", default=[], help="another key substring to strip before comparing")
    run.add_argument("--compare", action="append", default=[], help="a glob in each run's output folder to compare; makes the output a folder")
    run.add_argument("--no-lock", action="store_true", help=f"do not take {HEAVY_LOCK}")
    run.add_argument("--changing", action="store_true", help="the arms declare an output change")
    run.add_argument("verb", nargs=argparse.REMAINDER, help="-- then the bench verb and its options")
    judge = commands.add_parser("verdict", help="apply the rule to saved rounds, in order")
    judge.add_argument("rounds", nargs="+", type=pathlib.Path)
    judge.add_argument("--changing", action="store_true", help="the arms declare an output change")
    arguments = parser.parse_args(argv)
    if arguments.command == "run":
        verb = arguments.verb[1:] if arguments.verb[:1] == ["--"] else arguments.verb
        if not verb:
            parser.error("name the bench verb after --")
        keys = (*TIMING_KEYS, *(key.lower() for key in arguments.ignore_key))
        round_ = run_round(
            arguments.arms,
            arguments.order,
            arguments.tag,
            arguments.out_dir,
            verb,
            arguments.out_flag,
            not arguments.no_lock,
            keys,
            arguments.compare,
        )
        summary = arguments.out_dir / f"{arguments.tag}.json"
        save(round_, summary)
        print("\n".join(describe(round_)))
        print(f"verdict on this round alone: {verdict([round_], changing=arguments.changing)}")
        print(f"saved {summary}")
        return 0
    rounds = [load(path) for path in arguments.rounds]
    for round_ in rounds:
        print("\n".join(describe(round_)))
    print(f"verdict: {verdict(rounds, changing=arguments.changing)}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
