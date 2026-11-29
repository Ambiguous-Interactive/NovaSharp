#!/usr/bin/env python3
"""Parse a diagnostic MSBuild log into a deterministic analyzer report."""

from __future__ import annotations

import argparse
import datetime
import json
import re
import sys
from pathlib import Path

SCHEMA_VERSION = 1

COMPILATION_REQUEST_PATTERN = re.compile(
    r"Compilation request (?P<project>.+?) \((?P<target_framework>[^)]+)\), "
    r"PathToTool=.*\(TaskId:(?P<task_id>\d+)\)\s*$"
)
COMPILATION_COMPLETE_PATTERN = re.compile(
    r"CompilerServer: server - server processed compilation - "
    r"(?P<project>.+?) \((?P<target_framework>[^)]+)\) "
    r"\(TaskId:(?P<task_id>\d+)\)\s*$"
)
CSC_TASK_PATTERN = re.compile(r'^\s*Task "Csc" \(TaskId:(?P<task_id>\d+)\)\s*$')
TOTAL_ANALYZER_PATTERN = re.compile(
    r"Total analyzer execution time: (?P<seconds>\d+(?:\.\d+)?) seconds\."
    r" \(TaskId:(?P<task_id>\d+)\)"
)
TOTAL_GENERATOR_PATTERN = re.compile(
    r"Total generator execution time: (?P<seconds>\d+(?:\.\d+)?) seconds\."
    r" \(TaskId:(?P<task_id>\d+)\)"
)
ANALYZER_HEADER_PATTERN = re.compile(r"Time \(s\)\s+%\s+Analyzer \(TaskId:(?P<task_id>\d+)\)")
GENERATOR_HEADER_PATTERN = re.compile(
    r"Time \(s\)\s+%\s+Generator \(TaskId:(?P<task_id>\d+)\)"
)
ROW_PATTERN = re.compile(
    r"^\s+(?P<less_than><)?(?P<seconds>\d+(?:\.\d+)?)\s+"
    r"(?P<percent><1|\d+)\s+(?P<name>\S.*?)\s+\(TaskId:(?P<task_id>\d+)\)\s*$"
)
ASSEMBLY_VERSION_PATTERN = re.compile(r", Version=(?P<version>[^,]+), Culture=")


def _relative_percent(value: float, total: float) -> float:
    return round(value / total * 100, 1) if total else 0.0


def _split_assembly(entry: str) -> tuple[str, str]:
    match = ASSEMBLY_VERSION_PATTERN.search(entry)
    if match is None:
        return entry.strip(), ""
    return entry[: match.start()].strip(), match.group("version").strip()


def _new_section(
    kind: str, task_id: str, seconds: float, contexts: dict[str, dict]
) -> dict:
    context = contexts.get(task_id)
    return {
        "kind": kind,
        "taskId": task_id,
        "seconds": seconds,
        "compilationId": context["compilationId"] if context else None,
        "rows": None,
    }


def parse_log(text: str) -> dict:
    contexts: dict[str, dict] = {}
    sections: list[dict] = []
    # Every compilation request is recorded as its own entry, including
    # repeated project/target builds and projects that emit no analyzer table.
    projects: list[dict] = []
    projects_by_id: dict[int, dict] = {}
    unknown_projects: dict[str, dict] = {}
    # MSBuild interleaves diagnostic lines from parallel compilations. The
    # single-node measurement build keeps TaskIds unique while a table is
    # active, and the completion marker clears the context before reuse.
    active_sections: dict[str, dict] = {}
    unattributed_tables: list[dict] = []
    unattributed_rows: dict[str, int] = {}
    csc_task_counts: dict[str, int] = {}
    request_counts: dict[str, int] = {}

    for line in text.splitlines():
        csc_task = CSC_TASK_PATTERN.match(line)
        if csc_task is not None:
            task_id = csc_task.group("task_id")
            csc_task_counts[task_id] = csc_task_counts.get(task_id, 0) + 1
            continue

        request = COMPILATION_REQUEST_PATTERN.search(line)
        if request is not None:
            task_id = request.group("task_id")
            request_counts[task_id] = request_counts.get(task_id, 0) + 1
            project_entry = {
                "name": request.group("project"),
                "targetFramework": request.group("target_framework"),
                "analyzerMs": 0.0,
                "analyzers": {},
                "compilationId": len(projects),
            }
            projects.append(project_entry)
            projects_by_id[project_entry["compilationId"]] = project_entry
            contexts[task_id] = project_entry
            active_sections.pop(task_id, None)
            continue

        complete = COMPILATION_COMPLETE_PATTERN.search(line)
        if complete is not None:
            task_id = complete.group("task_id")
            contexts.pop(task_id, None)
            active_sections.pop(task_id, None)
            continue

        analyzer_total = TOTAL_ANALYZER_PATTERN.search(line)
        if analyzer_total is not None:
            section = _new_section(
                "analyzer",
                analyzer_total.group("task_id"),
                float(analyzer_total.group("seconds")),
                contexts,
            )
            sections.append(section)
            active_sections[section["taskId"]] = section
            continue

        generator_total = TOTAL_GENERATOR_PATTERN.search(line)
        if generator_total is not None:
            section = _new_section(
                "generator",
                generator_total.group("task_id"),
                float(generator_total.group("seconds")),
                contexts,
            )
            sections.append(section)
            active_sections[section["taskId"]] = section
            continue

        analyzer_header = ANALYZER_HEADER_PATTERN.search(line)
        if analyzer_header is not None:
            task_id = analyzer_header.group("task_id")
            section = active_sections.get(task_id)
            if section is not None and section["kind"] == "analyzer":
                section["rows"] = []
            else:
                unattributed_tables.append({"kind": "analyzer", "taskId": task_id})
            continue

        generator_header = GENERATOR_HEADER_PATTERN.search(line)
        if generator_header is not None:
            task_id = generator_header.group("task_id")
            section = active_sections.get(task_id)
            if section is not None and section["kind"] == "generator":
                section["rows"] = []
            else:
                unattributed_tables.append({"kind": "generator", "taskId": task_id})
            continue

        row = ROW_PATTERN.match(line)
        if row is None:
            continue

        task_id = row.group("task_id")
        section = active_sections.get(task_id)
        if section is None or section["rows"] is None:
            unattributed_rows[task_id] = unattributed_rows.get(task_id, 0) + 1
            continue

        section["rows"].append(
            {
                "seconds": 0.0
                if row.group("less_than")
                else float(row.group("seconds")),
                "name": row.group("name").strip(),
            }
        )

    analyzer_totals: dict[str, dict] = {}
    generator_totals: dict[str, dict] = {}
    unknown_sections_by_task: dict[str, dict] = {}

    for section in sections:
        compilation_id = section["compilationId"]
        if compilation_id is None:
            task_id = section["taskId"]
            project_entry = unknown_projects.get(task_id)
            if project_entry is None:
                project_entry = {
                    "name": f"<unknown TaskId {task_id}>",
                    "targetFramework": "",
                    "analyzerMs": 0.0,
                    "analyzers": {},
                    "compilationId": None,
                }
                unknown_projects[task_id] = project_entry
                projects.append(project_entry)
            unknown_section = unknown_sections_by_task.setdefault(
                task_id,
                {"taskId": task_id, "targetFramework": "", "analyzerMs": 0.0},
            )
        else:
            project_entry = projects_by_id[compilation_id]
            unknown_section = None

        if section["kind"] == "analyzer":
            analyzer_ms = section["seconds"] * 1000
            project_entry["analyzerMs"] += analyzer_ms
            if unknown_section is not None:
                unknown_section["analyzerMs"] += analyzer_ms

        for row in section["rows"] or []:
            if ASSEMBLY_VERSION_PATTERN.search(row["name"]) is None:
                continue
            name, version = _split_assembly(row["name"])
            aggregate = (
                analyzer_totals if section["kind"] == "analyzer" else generator_totals
            )
            entry = aggregate.setdefault(
                name,
                {
                    "name": name,
                    "version": "",
                    "versions": set(),
                    "totalMs": 0.0,
                    "projects": set(),
                },
            )
            if version:
                entry["versions"].add(version)
            entry["totalMs"] += row["seconds"] * 1000
            entry["projects"].add(project_entry["name"])

            if section["kind"] == "analyzer":
                project_analyzers = project_entry["analyzers"]
                project_analyzers[name] = (
                    project_analyzers.get(name, 0.0) + row["seconds"] * 1000
                )

    total_analyzer_ms = round(
        sum(
            section["seconds"]
            for section in sections
            if section["kind"] == "analyzer"
        )
        * 1000,
        3,
    )
    total_generator_ms = round(
        sum(
            section["seconds"]
            for section in sections
            if section["kind"] == "generator"
        )
        * 1000,
        3,
    )

    def finalize(entries: dict[str, dict], total_ms: float) -> list[dict]:
        finalized = []
        for entry in entries.values():
            versions = sorted(entry["versions"])
            finalized.append(
                {
                    "name": entry["name"],
                    "version": versions[0] if len(versions) == 1 else "",
                    "versions": versions,
                    "totalMs": round(entry["totalMs"], 3),
                    "sharePercent": _relative_percent(entry["totalMs"], total_ms),
                    "projectCount": len(entry["projects"]),
                    "projects": sorted(entry["projects"]),
                }
            )
        return sorted(finalized, key=lambda item: (-item["totalMs"], item["name"]))

    analyzer_entries = finalize(analyzer_totals, total_analyzer_ms)
    generator_entries = finalize(generator_totals, total_generator_ms)

    finalized_projects = []
    for project_entry in projects:
        finalized_projects.append(
            {
                "name": project_entry["name"],
                "targetFramework": project_entry["targetFramework"],
                "compilationId": project_entry["compilationId"],
                "analyzerMs": round(project_entry["analyzerMs"], 3),
                "analyzers": [
                    {"name": name, "totalMs": round(total_ms, 3)}
                    for name, total_ms in sorted(
                        project_entry["analyzers"].items(),
                        key=lambda item: (-item[1], item[0]),
                    )
                ],
            }
        )

    for task_id, count in sorted(
        csc_task_counts.items(),
        key=lambda item: int(item[0]) if item[0].isdigit() else 0,
    ):
        extra = count - request_counts.get(task_id, 0)
        if extra > 0:
            unattributed_tables.append(
                {"kind": "csc-task", "taskId": task_id, "count": extra}
            )

    for task_id, count in sorted(
        unattributed_rows.items(),
        key=lambda item: int(item[0]) if item[0].isdigit() else 0,
    ):
        unattributed_tables.append(
            {"kind": "rows", "taskId": task_id, "count": count}
        )

    return {
        "schemaVersion": SCHEMA_VERSION,
        "totalAnalyzerMs": total_analyzer_ms,
        "totalGeneratorMs": total_generator_ms,
        "loadedAnalyzerCount": len(analyzer_entries),
        "analyzers": analyzer_entries,
        "generators": generator_entries,
        "projects": sorted(
            finalized_projects,
            key=lambda item: (
                item["name"],
                item["targetFramework"],
                -1 if item["compilationId"] is None else item["compilationId"],
            ),
        ),
        "unknownSections": sorted(
            unknown_sections_by_task.values(),
            key=lambda item: int(item["taskId"])
            if item["taskId"].isdigit()
            else 0,
        ),
        "unattributedTables": unattributed_tables,
    }


def build_report(
    text: str,
    build_ms: int,
    build_exit_code: int,
    generated_at: str | None = None,
) -> dict:
    report = parse_log(text)
    report["generatedAt"] = generated_at or datetime.datetime.now(
        datetime.timezone.utc
    ).isoformat(timespec="seconds")
    report["buildMs"] = build_ms
    report["buildExitCode"] = build_exit_code
    report["analyzerSharePercent"] = _relative_percent(
        report["totalAnalyzerMs"], build_ms
    )
    report["projectCount"] = len(report["projects"])
    return report


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--log",
        required=True,
        type=Path,
        help="MSBuild diagnostic log produced with -p:ReportAnalyzer=true.",
    )
    parser.add_argument(
        "--output",
        required=True,
        type=Path,
        help="Path to write the analyzer report JSON.",
    )
    parser.add_argument(
        "--build-ms",
        required=True,
        type=int,
        help="Wall-clock milliseconds spent in the build.",
    )
    parser.add_argument(
        "--build-exit-code",
        type=int,
        default=0,
        help="Exit code returned by the build.",
    )
    args = parser.parse_args(argv)

    if not args.log.is_file():
        print(f"error: analyzer log not found: {args.log}", file=sys.stderr)
        return 1
    if args.build_ms <= 0:
        print("error: --build-ms must be positive.", file=sys.stderr)
        return 1

    report = build_report(
        args.log.read_text(encoding="utf-8", errors="replace"),
        args.build_ms,
        args.build_exit_code,
    )
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(
        json.dumps(report, indent=2, sort_keys=True) + "\n", encoding="utf-8"
    )

    if not report["analyzers"]:
        print(
            "warning: no analyzer execution tables were found in the log.",
            file=sys.stderr,
        )
        return 0

    print(
        f"analyzer report: {report['loadedAnalyzerCount']} analyzer assemblies, "
        f"{report['totalAnalyzerMs'] / 1000:.1f}s analyzer time, "
        f"{report['buildMs'] / 1000:.1f}s build "
        f"({report['analyzerSharePercent']:.0f}% share)"
    )
    for analyzer in report["analyzers"][:5]:
        print(
            f"  {analyzer['totalMs'] / 1000:8.2f}s  {analyzer['sharePercent']:5.1f}%  "
            f"{analyzer['name']} ({analyzer['projectCount']} projects)"
        )
    if report["unknownSections"]:
        print(
            f"warning: {len(report['unknownSections'])} analyzer table(s) could not be "
            "associated with a compilation request.",
            file=sys.stderr,
        )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
