#!/usr/bin/env python3
"""Validate the analyzer report against the manifest and time budget."""

from __future__ import annotations

import argparse
import json
import math
import sys
from pathlib import Path

SCHEMA_VERSION = 1
DEFAULT_MANIFEST = (
    Path(__file__).resolve().parents[2] / "docs" / "quality" / "analyzer-manifest.json"
)
DEFAULT_BASELINE = (
    Path(__file__).resolve().parents[2] / "docs" / "quality" / "analyzer-baseline.json"
)

EXPECTATION_LOADED = "loaded"
EXPECTATION_NOT_LOADED = "not-loaded"
ALL_PROJECTS = "all"


def load_json(path: Path, label: str) -> dict:
    try:
        return json.loads(path.read_text(encoding="utf-8"))
    except FileNotFoundError:
        raise SystemExit(f"error: {label} not found: {path}") from None
    except json.JSONDecodeError as exc:
        raise SystemExit(f"error: {label} is not valid JSON: {path}: {exc}") from None


def _require_number(value: object, label: str, errors: list[str]) -> float | None:
    if not isinstance(value, (int, float)) or isinstance(value, bool):
        errors.append(f"{label} must be a number, got {value!r}.")
        return None
    try:
        number = float(value)
    except OverflowError:
        errors.append(f"{label} is too large to represent, got {value!r}.")
        return None
    if not math.isfinite(number):
        errors.append(f"{label} must be finite, got {value!r}.")
        return None
    return number

def check_report(report: dict, manifest: dict, baseline: dict) -> list[str]:
    """Return every actionable mismatch between a report, manifest, and budget."""
    for value, label in (
        (report, "report"),
        (manifest, "manifest"),
        (baseline, "baseline"),
    ):
        if not isinstance(value, dict):
            return [f"{label} must be a JSON object."]

    errors: list[str] = []

    if report.get("schemaVersion") != SCHEMA_VERSION:
        errors.append(
            f"report schemaVersion must be {SCHEMA_VERSION}, "
            f"got {report.get('schemaVersion')!r}."
        )
    if manifest.get("schemaVersion") != SCHEMA_VERSION:
        errors.append(
            f"manifest schemaVersion must be {SCHEMA_VERSION}, "
            f"got {manifest.get('schemaVersion')!r}."
        )
    if baseline.get("schemaVersion") != SCHEMA_VERSION:
        errors.append(
            f"baseline schemaVersion must be {SCHEMA_VERSION}, "
            f"got {baseline.get('schemaVersion')!r}."
        )

    total_analyzer_ms = _require_number(
        report.get("totalAnalyzerMs"), "report.totalAnalyzerMs", errors
    )
    if total_analyzer_ms is not None and total_analyzer_ms < 0:
        errors.append("report.totalAnalyzerMs must be non-negative.")
    build_ms = _require_number(report.get("buildMs"), "report.buildMs", errors)
    if build_ms is not None and build_ms <= 0:
        errors.append("report.buildMs must be positive.")
    if report.get("buildExitCode") != 0:
        errors.append(
            f"report.buildExitCode must be 0, got {report.get('buildExitCode')!r}."
        )

    analyzers = report.get("analyzers")
    if not isinstance(analyzers, list) or not analyzers:
        errors.append("report.analyzers is empty; no analyzer execution was observed.")
        analyzers = []
    projects = report.get("projects")
    if not isinstance(projects, list) or not projects:
        errors.append("report.projects is empty; no compilation was observed.")
        projects = []
    unknown_sections = report.get("unknownSections")
    if not isinstance(unknown_sections, list):
        errors.append("report.unknownSections must be a list.")
    elif unknown_sections:
        task_ids = [
            str(section.get("taskId", "?"))
            for section in unknown_sections
            if isinstance(section, dict)
        ]
        errors.append(
            f"{len(unknown_sections)} analyzer table(s) could not be attributed to a "
            f"compilation request (TaskIds: {', '.join(task_ids) or 'unknown'})."
        )
    unattributed_tables = report.get("unattributedTables")
    if not isinstance(unattributed_tables, list):
        errors.append("report.unattributedTables must be a list.")
    elif unattributed_tables:
        errors.append(
            f"{len(unattributed_tables)} analyzer/generator table(s) or row(s) were "
            "not associated with a recognized total line."
        )

    project_compilations: list[tuple[str, str, set[str]]] = []
    for project in projects:
        if not isinstance(project, dict) or not isinstance(project.get("name"), str):
            continue
        target_framework = project.get("targetFramework")
        if not isinstance(target_framework, str):
            errors.append(
                f"report project {project['name']!r} targetFramework must be a string."
            )
            target_framework = ""
        project_analyzers = project.get("analyzers")
        if not isinstance(project_analyzers, list):
            errors.append(
                f"report project {project['name']!r} analyzers must be a list."
            )
            project_analyzers = []
        project_compilations.append(
            (
                project["name"],
                target_framework,
                {
                    entry.get("name")
                    for entry in project_analyzers
                    if isinstance(entry, dict) and isinstance(entry.get("name"), str)
                },
            )
        )

    observed_by_project: dict[str, set[str]] = {}
    for name, target_framework, _ in project_compilations:
        observed_by_project.setdefault(name, set()).add(target_framework)

    expected_compilations = manifest.get("expectedCompilations")
    expected_pairs: set[tuple[str, str]] = set()
    if not isinstance(expected_compilations, list) or not expected_compilations:
        errors.append("manifest.expectedCompilations must be a non-empty list.")
        expected_compilations = []
    for index, entry in enumerate(expected_compilations):
        if not isinstance(entry, dict) or not isinstance(entry.get("project"), str):
            errors.append(
                f"manifest.expectedCompilations[{index}] must name a project."
            )
            continue
        target_frameworks = entry.get("targetFrameworks")
        if (
            not isinstance(target_frameworks, list)
            or not target_frameworks
            or not all(
                isinstance(target_framework, str) and target_framework
                for target_framework in target_frameworks
            )
        ):
            errors.append(
                f"manifest entry {entry['project']!r} targetFrameworks must be a "
                "list of non-empty strings."
            )
            continue
        project = entry["project"]
        expected_pairs.update(
            (project, target_framework)
            for target_framework in target_frameworks
        )
        observed = observed_by_project.get(project)
        if not observed:
            errors.append(
                f"expected compilation {project!r} is missing from the report."
            )
            continue
        missing = sorted(
            target_framework
            for target_framework in target_frameworks
            if target_framework not in observed
        )
        if missing:
            errors.append(
                f"expected compilation {project!r} is missing target framework(s): "
                f"{', '.join(missing)}."
            )

    observed_pairs = {
        (name, target_framework)
        for name, target_framework, _ in project_compilations
    }
    unexpected = sorted(observed_pairs - expected_pairs)
    if unexpected:
        pairs = ", ".join(
            f"{name} ({target_framework})" for name, target_framework in unexpected
        )
        errors.append(
            "report contains compilation(s) not listed in "
            f"manifest.expectedCompilations: {pairs}."
        )

    loaded = {
        analyzer.get("name"): analyzer
        for analyzer in analyzers
        if isinstance(analyzer, dict) and isinstance(analyzer.get("name"), str)
    }
    if report.get("loadedAnalyzerCount") != len(loaded):
        errors.append(
            "report.loadedAnalyzerCount must equal the number of unique analyzers "
            f"({len(loaded)}), got {report.get('loadedAnalyzerCount')!r}."
        )

    expected_entries = manifest.get("expectedAnalyzers")
    if not isinstance(expected_entries, list) or not expected_entries:
        errors.append("manifest.expectedAnalyzers must be a non-empty list.")
        expected_entries = []

    for index, entry in enumerate(expected_entries):
        if not isinstance(entry, dict) or not isinstance(entry.get("assembly"), str):
            errors.append(f"manifest.expectedAnalyzers[{index}] must name an assembly.")
            continue

        assembly = entry["assembly"]
        expectation = entry.get("expectation", EXPECTATION_LOADED)
        if expectation not in (EXPECTATION_LOADED, EXPECTATION_NOT_LOADED):
            errors.append(
                f"manifest entry {assembly!r} has unknown expectation {expectation!r}."
            )
            continue

        analyzer = loaded.get(assembly)
        if expectation == EXPECTATION_NOT_LOADED:
            if analyzer is not None:
                errors.append(
                    f"{assembly} is documented as not loaded but appears in the report; "
                    "update docs/quality/analyzer-manifest.json."
                )
            continue

        if analyzer is None:
            errors.append(
                f"expected analyzer {assembly!r} is missing from the report; "
                "a reference or package may have stopped flowing to the build."
            )
            continue

        required = entry.get("requiredProjects", ALL_PROJECTS)
        if required == ALL_PROJECTS:
            missing = [
                f"{name} ({target_framework})" if target_framework else name
                for name, target_framework, names in project_compilations
                if assembly not in names
            ]
            if missing:
                errors.append(
                    f"expected analyzer {assembly!r} did not run for: {', '.join(missing)}."
                )
        elif isinstance(required, list):
            invalid = [
                project for project in required if not isinstance(project, str)
            ]
            if invalid:
                errors.append(
                    f"manifest entry {assembly!r} requiredProjects contains "
                    f"non-string values: {invalid!r}."
                )
            missing = []
            for required_project in required:
                if not isinstance(required_project, str):
                    continue
                matches = [
                    (name, target_framework, names)
                    for name, target_framework, names in project_compilations
                    if name == required_project
                ]
                if not matches:
                    missing.append(required_project)
                    continue
                missing.extend(
                    f"{name} ({target_framework})" if target_framework else name
                    for name, target_framework, names in matches
                    if assembly not in names
                )
            if missing:
                errors.append(
                    f"expected analyzer {assembly!r} did not run for: {', '.join(missing)}."
                )
        else:
            errors.append(
                f"manifest entry {assembly!r} requiredProjects must be 'all' or a list."
            )

    budget = baseline.get("budget")
    if not isinstance(budget, dict):
        errors.append("baseline.budget must be an object.")
    else:
        max_total = _require_number(
            budget.get("maxTotalAnalyzerMs"),
            "baseline.budget.maxTotalAnalyzerMs",
            errors,
        )
        if max_total is not None and max_total < 0:
            errors.append("baseline.budget.maxTotalAnalyzerMs must be non-negative.")
        if (
            max_total is not None
            and total_analyzer_ms is not None
            and total_analyzer_ms > max_total
        ):
            errors.append(
                f"analyzer time {total_analyzer_ms:.0f}ms exceeds the "
                f"{max_total:.0f}ms budget by {total_analyzer_ms - max_total:.0f}ms."
            )

    return errors


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("report", type=Path, help="Path to analyzer-report.json.")
    parser.add_argument(
        "--manifest",
        type=Path,
        default=DEFAULT_MANIFEST,
        help="Analyzer manifest to enforce.",
    )
    parser.add_argument(
        "--baseline",
        type=Path,
        default=DEFAULT_BASELINE,
        help="Committed baseline that carries the time budget.",
    )
    args = parser.parse_args(argv)

    report = load_json(args.report, "analyzer report")
    manifest = load_json(args.manifest, "analyzer manifest")
    baseline = load_json(args.baseline, "analyzer baseline")
    errors = check_report(report, manifest, baseline)

    if errors:
        print("Analyzer manifest check failed:", file=sys.stderr)
        for error in errors:
            print(f"  - {error}", file=sys.stderr)
        return 1

    print(
        f"Analyzer manifest check passed: {len(report['analyzers'])} analyzers, "
        f"{report['totalAnalyzerMs'] / 1000:.1f}s of {report['buildMs'] / 1000:.1f}s build."
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
