#!/usr/bin/env python3
"""Positive controls for the analyzer report parser and manifest checker."""

from __future__ import annotations

import json
import tempfile
import unittest
from pathlib import Path

import analyzer_report
import check_analyzer_manifest


def make_compilation(
    name: str,
    analyzer_names: list[str],
    target_framework: str = "net8.0",
) -> dict:
    return {
        "name": name,
        "targetFramework": target_framework,
        "analyzerMs": 0.0,
        "analyzers": [
            {"name": analyzer_name, "totalMs": 0.0}
            for analyzer_name in analyzer_names
        ],
    }


def make_report(
    analyzers: list[dict] | None = None,
    projects: list[dict] | None = None,
    total_analyzer_ms: float = 2000.0,
) -> dict:
    analyzers = (
        analyzers
        if analyzers is not None
        else [
            {
                "name": "Microsoft.CodeAnalysis.NetAnalyzers",
                "version": "10.0.0.0",
                "totalMs": total_analyzer_ms,
                "sharePercent": 100.0,
                "projectCount": 2,
                "projects": ["Alpha", "Beta"],
            }
        ]
    )
    analyzer_names = [
        analyzer["name"] for analyzer in analyzers if isinstance(analyzer, dict)
    ]
    if projects is None:
        projects = [
            make_compilation(name, analyzer_names) for name in ("Alpha", "Beta")
        ]
    return {
        "schemaVersion": 1,
        "totalAnalyzerMs": total_analyzer_ms,
        "buildMs": 4000,
        "buildExitCode": 0,
        "loadedAnalyzerCount": len(analyzers),
        "analyzers": analyzers,
        "projects": projects,
        "unknownSections": [],
        "unattributedTables": [],
    }


def make_manifest(
    expectation: str = "loaded",
    required_projects: object = "all",
    expected_compilations: list[dict] | None = None,
) -> dict:
    if expected_compilations is None:
        expected_compilations = [
            {"project": "Alpha", "targetFrameworks": ["net8.0"]},
            {"project": "Beta", "targetFrameworks": ["net8.0"]},
        ]
    return {
        "schemaVersion": 1,
        "expectedCompilations": expected_compilations,
        "expectedAnalyzers": [
            {
                "assembly": "Microsoft.CodeAnalysis.NetAnalyzers",
                "expectation": expectation,
                "requiredProjects": required_projects,
            }
        ],
    }


def make_baseline(max_total_analyzer_ms: float = 4000.0) -> dict:
    return {
        "schemaVersion": 1,
        "budget": {"maxTotalAnalyzerMs": max_total_analyzer_ms},
    }


class AnalyzerReportParserTests(unittest.TestCase):
    def test_parses_projects_analyzers_and_generators(self) -> None:
        text = """
                     Compilation request Alpha (net8.0), PathToTool=/tmp/csc (TaskId:1)
                     Total analyzer execution time: 1.500 seconds. (TaskId:1)
                     Time (s)    %   Analyzer (TaskId:1)
                     1.000   67   Microsoft.CodeAnalysis.NetAnalyzers, Version=10.0.0.0, Culture=neutral, PublicKeyToken=abc (TaskId:1)
                     0.400   27      Some.Rule (CA1062) (TaskId:1)
                     CompilerServer: server - server processed compilation - Alpha (net8.0) (TaskId:1)
                     Compilation request Beta (netstandard2.0), PathToTool=/tmp/csc (TaskId:2)
                     Total analyzer execution time: 0.500 seconds. (TaskId:2)
                     Time (s)    %   Analyzer (TaskId:2)
                     0.500  100   TUnit.Analyzers, Version=1.0.0.0, Culture=neutral, PublicKeyToken=def (TaskId:2)
                     <0.001   <1   Example.Analyzers, Version=1.0.0.0, Culture=neutral, PublicKeyToken=ghi (TaskId:2)
                     Total generator execution time: 0.250 seconds. (TaskId:2)
                     Time (s)    %   Generator (TaskId:2)
                     0.250  100   Some.Generator, Version=1.0.0.0, Culture=neutral, PublicKeyToken=ghi (TaskId:2)
                     CompilerServer: server - server processed compilation - Beta (netstandard2.0) (TaskId:2)
                     Compilation request Gamma (netstandard2.1), PathToTool=/tmp/csc (TaskId:3)
"""
        report = analyzer_report.build_report(
            text, build_ms=4000, build_exit_code=0, generated_at="2026-01-01T00:00:00+00:00"
        )

        self.assertEqual(2000.0, report["totalAnalyzerMs"])
        self.assertEqual(250.0, report["totalGeneratorMs"])
        self.assertEqual(3, report["loadedAnalyzerCount"])
        self.assertEqual(3, report["projectCount"])
        self.assertEqual(50.0, report["analyzerSharePercent"])
        self.assertEqual(
            ["Microsoft.CodeAnalysis.NetAnalyzers", "TUnit.Analyzers", "Example.Analyzers"],
            [analyzer["name"] for analyzer in report["analyzers"]],
        )
        example = next(
            analyzer
            for analyzer in report["analyzers"]
            if analyzer["name"] == "Example.Analyzers"
        )
        self.assertEqual(0.0, example["totalMs"])
        alpha = next(
            project for project in report["projects"] if project["name"] == "Alpha"
        )
        self.assertEqual(
            ["Microsoft.CodeAnalysis.NetAnalyzers"],
            [entry["name"] for entry in alpha["analyzers"]],
        )
        gamma = next(
            project for project in report["projects"] if project["name"] == "Gamma"
        )
        self.assertEqual(0.0, gamma["analyzerMs"])
        self.assertEqual([], gamma["analyzers"])
        self.assertEqual([], report["unknownSections"])

    def test_reports_analyzer_table_without_compilation_request(self) -> None:
        text = """
                     Total analyzer execution time: 1.000 seconds. (TaskId:9)
                     Time (s)    %   Analyzer (TaskId:9)
                     1.000  100   Example.Analyzers, Version=1.0.0.0, Culture=neutral, PublicKeyToken=abc (TaskId:9)
"""
        report = analyzer_report.build_report(text, build_ms=2000, build_exit_code=0)

        self.assertEqual(1, report["loadedAnalyzerCount"])
        self.assertEqual(1, len(report["unknownSections"]))
        self.assertEqual([], report["unattributedTables"])

    def test_records_analyzer_header_without_total(self) -> None:
        text = """
                     Time (s)    %   Analyzer (TaskId:9)
                     1.000  100   Example.Analyzers, Version=1.0.0.0, Culture=neutral, PublicKeyToken=abc (TaskId:9)
"""
        report = analyzer_report.build_report(text, build_ms=2000, build_exit_code=0)

        self.assertEqual(0, report["loadedAnalyzerCount"])
        self.assertEqual(
            ["analyzer", "rows"],
            [entry["kind"] for entry in report["unattributedTables"]],
        )

    def test_routes_interleaved_rows_and_reused_task_ids(self) -> None:
        text = """
                     Compilation request Alpha (net8.0), PathToTool=/tmp/csc (TaskId:1)
                     Total analyzer execution time: 1.000 seconds. (TaskId:1)
                     Time (s)    %   Analyzer (TaskId:1)
                     0.600   60   Alpha.Analyzers, Version=1.0.0.0, Culture=neutral, PublicKeyToken=abc (TaskId:1)
                     Compilation request Beta (net8.0), PathToTool=/tmp/csc (TaskId:2)
                     Total analyzer execution time: 2.000 seconds. (TaskId:2)
                     Time (s)    %   Analyzer (TaskId:2)
                     0.400   20   Beta.Analyzers, Version=1.0.0.0, Culture=neutral, PublicKeyToken=abc (TaskId:2)
                     0.300   30   Alpha.Analyzers, Version=1.0.0.0, Culture=neutral, PublicKeyToken=abc (TaskId:1)
                     CompilerServer: server - server processed compilation - Alpha (net8.0) (TaskId:1)
                     Compilation request Alpha (netstandard2.0), PathToTool=/tmp/csc (TaskId:1)
                     Total analyzer execution time: 3.000 seconds. (TaskId:1)
                     Time (s)    %   Analyzer (TaskId:1)
                     3.000  100   Reused.Analyzers, Version=1.0.0.0, Culture=neutral, PublicKeyToken=abc (TaskId:1)
                     CompilerServer: server - server processed compilation - Alpha (netstandard2.0) (TaskId:1)
"""
        report = analyzer_report.build_report(text, build_ms=9000, build_exit_code=0)

        projects = {
            (project["name"], project["targetFramework"]): project
            for project in report["projects"]
        }
        self.assertEqual({"net8.0", "netstandard2.0"}, {tfm for _, tfm in projects})
        self.assertEqual(
            ["Alpha.Analyzers"],
            [entry["name"] for entry in projects[("Alpha", "net8.0")]["analyzers"]],
        )
        self.assertEqual(
            ["Beta.Analyzers"],
            [entry["name"] for entry in projects[("Beta", "net8.0")]["analyzers"]],
        )
        self.assertEqual(
            ["Reused.Analyzers"],
            [
                entry["name"]
                for entry in projects[("Alpha", "netstandard2.0")]["analyzers"]
            ],
        )
        self.assertEqual(6000.0, report["totalAnalyzerMs"])

    def test_keeps_repeated_compilations_separate(self) -> None:
        text = """
                     Compilation request Alpha (net8.0), PathToTool=/tmp/csc (TaskId:1)
                     Total analyzer execution time: 1.000 seconds. (TaskId:1)
                     Time (s)    %   Analyzer (TaskId:1)
                     1.000  100   Alpha.Analyzers, Version=1.0.0.0, Culture=neutral, PublicKeyToken=abc (TaskId:1)
                     CompilerServer: server - server processed compilation - Alpha (net8.0) (TaskId:1)
                     Compilation request Alpha (net8.0), PathToTool=/tmp/csc (TaskId:1)
"""
        report = analyzer_report.build_report(text, build_ms=3000, build_exit_code=0)

        alpha_entries = [
            project for project in report["projects"] if project["name"] == "Alpha"
        ]
        self.assertEqual(2, len(alpha_entries))
        self.assertEqual([0, 1], sorted(entry["compilationId"] for entry in alpha_entries))
        self.assertEqual(
            [["Alpha.Analyzers"], []],
            [
                [analyzer["name"] for analyzer in entry["analyzers"]]
                for entry in alpha_entries
            ],
        )

    def test_records_all_analyzer_versions(self) -> None:
        text = """
                     Compilation request Alpha (net8.0), PathToTool=/tmp/csc (TaskId:1)
                     Total analyzer execution time: 1.000 seconds. (TaskId:1)
                     Time (s)    %   Analyzer (TaskId:1)
                     1.000  100   Example.Analyzers, Version=1.0.0.0, Culture=neutral, PublicKeyToken=abc (TaskId:1)
                     CompilerServer: server - server processed compilation - Alpha (net8.0) (TaskId:1)
                     Compilation request Beta (net8.0), PathToTool=/tmp/csc (TaskId:2)
                     Total analyzer execution time: 1.000 seconds. (TaskId:2)
                     Time (s)    %   Analyzer (TaskId:2)
                     1.000  100   Example.Analyzers, Version=2.0.0.0, Culture=neutral, PublicKeyToken=abc (TaskId:2)
"""
        report = analyzer_report.build_report(text, build_ms=3000, build_exit_code=0)

        analyzer = report["analyzers"][0]
        self.assertEqual(["1.0.0.0", "2.0.0.0"], analyzer["versions"])
        self.assertEqual("", analyzer["version"])

    def test_records_csc_task_without_compilation_request(self) -> None:
        text = """Task "Csc" (TaskId:9)
"""
        report = analyzer_report.build_report(text, build_ms=1000, build_exit_code=0)

        self.assertEqual(
            [{"kind": "csc-task", "taskId": "9", "count": 1}],
            report["unattributedTables"],
        )

    def test_clears_previous_table_when_task_id_is_reused(self) -> None:
        text = """
                     Compilation request Alpha (net8.0), PathToTool=/tmp/csc (TaskId:1)
                     Total analyzer execution time: 1.000 seconds. (TaskId:1)
                     Time (s)    %   Analyzer (TaskId:1)
                     1.000  100   Alpha.Analyzers, Version=1.0.0.0, Culture=neutral, PublicKeyToken=abc (TaskId:1)
                     Compilation request Beta (net8.0), PathToTool=/tmp/csc (TaskId:1)
                     Time (s)    %   Analyzer (TaskId:1)
                     2.000  100   Beta.Analyzers, Version=1.0.0.0, Culture=neutral, PublicKeyToken=abc (TaskId:1)
"""
        report = analyzer_report.build_report(text, build_ms=3000, build_exit_code=0)

        beta = next(
            project for project in report["projects"] if project["name"] == "Beta"
        )
        self.assertEqual([], beta["analyzers"])
        self.assertTrue(
            any(
                entry["kind"] in ("analyzer", "rows")
                for entry in report["unattributedTables"]
            )
        )

    def test_clears_context_after_compilation_completes(self) -> None:
        text = """
                     Compilation request Alpha (net8.0), PathToTool=/tmp/csc (TaskId:1)
                     Total analyzer execution time: 1.000 seconds. (TaskId:1)
                     Time (s)    %   Analyzer (TaskId:1)
                     1.000  100   Alpha.Analyzers, Version=1.0.0.0, Culture=neutral, PublicKeyToken=abc (TaskId:1)
                     CompilerServer: server - server processed compilation - Alpha (net8.0) (TaskId:1)
                     Total analyzer execution time: 2.000 seconds. (TaskId:1)
                     Time (s)    %   Analyzer (TaskId:1)
                     2.000  100   Stale.Analyzers, Version=1.0.0.0, Culture=neutral, PublicKeyToken=abc (TaskId:1)
"""
        report = analyzer_report.build_report(text, build_ms=3000, build_exit_code=0)

        self.assertEqual(1, len(report["unknownSections"]))
        unknown = next(
            project
            for project in report["projects"]
            if project["name"].startswith("<unknown")
        )
        self.assertEqual(
            ["Stale.Analyzers"], [entry["name"] for entry in unknown["analyzers"]]
        )


class AnalyzerManifestCheckTests(unittest.TestCase):
    def test_accepts_matching_report(self) -> None:
        errors = check_analyzer_manifest.check_report(
            make_report(), make_manifest(), make_baseline()
        )
        self.assertEqual([], errors)

    def test_rejects_missing_analyzer_table(self) -> None:
        errors = check_analyzer_manifest.check_report(
            make_report(analyzers=[]), make_manifest(), make_baseline()
        )
        self.assertTrue(any("analyzers is empty" in error for error in errors))

    def test_rejects_unattributed_analyzer_table(self) -> None:
        report = make_report()
        report["unknownSections"] = [{"taskId": 9}]
        errors = check_analyzer_manifest.check_report(
            report, make_manifest(), make_baseline()
        )
        self.assertTrue(
            any("could not be attributed" in error for error in errors)
        )

    def test_rejects_unattributed_table_rows(self) -> None:
        report = make_report()
        report["unattributedTables"] = [{"kind": "rows", "taskId": 9, "count": 1}]
        errors = check_analyzer_manifest.check_report(
            report, make_manifest(), make_baseline()
        )
        self.assertTrue(
            any("not associated with a recognized total" in error for error in errors)
        )

    def test_rejects_non_object_report(self) -> None:
        errors = check_analyzer_manifest.check_report(
            [], make_manifest(), make_baseline()
        )
        self.assertEqual(["report must be a JSON object."], errors)

    def test_rejects_non_string_target_framework(self) -> None:
        report = make_report()
        report["projects"][0]["targetFramework"] = []
        errors = check_analyzer_manifest.check_report(
            report, make_manifest(), make_baseline()
        )
        self.assertTrue(
            any("targetFramework must be a string" in error for error in errors)
        )

    def test_rejects_missing_expected_analyzer(self) -> None:
        errors = check_analyzer_manifest.check_report(
            make_report(analyzers=[{"name": "Other.Analyzers", "projects": ["Alpha"]}]),
            make_manifest(),
            make_baseline(),
        )
        self.assertTrue(any("is missing from the report" in error for error in errors))

    def test_rejects_analyzer_missing_a_project(self) -> None:
        errors = check_analyzer_manifest.check_report(
            make_report(
                projects=[
                    make_compilation("Alpha", ["Microsoft.CodeAnalysis.NetAnalyzers"]),
                    make_compilation("Beta", []),
                ]
            ),
            make_manifest(),
            make_baseline(),
        )
        self.assertTrue(
            any("did not run for: Beta (net8.0)" in error for error in errors)
        )

    def test_rejects_project_with_no_analyzer_table(self) -> None:
        compilation = make_compilation("Gamma", [])
        compilation["analyzerMs"] = 0.0
        errors = check_analyzer_manifest.check_report(
            make_report(projects=[make_compilation("Alpha", ["Microsoft.CodeAnalysis.NetAnalyzers"]), compilation]),
            make_manifest(),
            make_baseline(),
        )
        self.assertTrue(
            any("did not run for: Gamma (net8.0)" in error for error in errors)
        )

    def test_rejects_analyzer_missing_one_target_framework(self) -> None:
        errors = check_analyzer_manifest.check_report(
            make_report(
                projects=[
                    make_compilation(
                        "Alpha",
                        ["Microsoft.CodeAnalysis.NetAnalyzers"],
                        "net8.0",
                    ),
                    make_compilation("Alpha", [], "netstandard2.0"),
                ]
            ),
            make_manifest(),
            make_baseline(),
        )
        self.assertTrue(
            any(
                "did not run for: Alpha (netstandard2.0)" in error
                for error in errors
            )
        )

    def test_rejects_missing_expected_compilation(self) -> None:
        errors = check_analyzer_manifest.check_report(
            make_report(),
            make_manifest(
                expected_compilations=[
                    {"project": "Alpha", "targetFrameworks": ["net8.0", "netstandard2.0"]},
                    {"project": "Gamma", "targetFrameworks": ["net8.0"]},
                ]
            ),
            make_baseline(),
        )
        self.assertTrue(
            any("Alpha' is missing target framework(s): netstandard2.0" in error for error in errors)
        )
        self.assertTrue(
            any("Gamma' is missing from the report" in error for error in errors)
        )

    def test_rejects_repeated_compilation_without_analyzers(self) -> None:
        errors = check_analyzer_manifest.check_report(
            make_report(
                projects=[
                    make_compilation(
                        "Alpha", ["Microsoft.CodeAnalysis.NetAnalyzers"]
                    ),
                    make_compilation("Alpha", []),
                ]
            ),
            make_manifest(
                expected_compilations=[
                    {"project": "Alpha", "targetFrameworks": ["net8.0"]}
                ]
            ),
            make_baseline(),
        )
        self.assertTrue(
            any("did not run for: Alpha (net8.0)" in error for error in errors)
        )

    def test_rejects_empty_expected_target_frameworks(self) -> None:
        errors = check_analyzer_manifest.check_report(
            make_report(),
            make_manifest(
                expected_compilations=[
                    {"project": "Alpha", "targetFrameworks": []}
                ]
            ),
            make_baseline(),
        )
        self.assertTrue(
            any("targetFrameworks must be a list" in error for error in errors)
        )

    def test_rejects_unexpected_compilation(self) -> None:
        errors = check_analyzer_manifest.check_report(
            make_report(),
            make_manifest(
                expected_compilations=[
                    {"project": "Alpha", "targetFrameworks": ["net8.0"]}
                ]
            ),
            make_baseline(),
        )
        self.assertTrue(
            any(
                "not listed in manifest.expectedCompilations: Beta (net8.0)"
                in error
                for error in errors
            )
        )

    def test_rejects_unlisted_required_project(self) -> None:
        errors = check_analyzer_manifest.check_report(
            make_report(),
            make_manifest(required_projects=["Gamma"]),
            make_baseline(),
        )
        self.assertTrue(any("did not run for: Gamma" in error for error in errors))

    def test_rejects_over_budget_analyzer_time(self) -> None:
        errors = check_analyzer_manifest.check_report(
            make_report(total_analyzer_ms=5000),
            make_manifest(),
            make_baseline(max_total_analyzer_ms=4000),
        )
        self.assertTrue(any("exceeds the" in error for error in errors))

    def test_rejects_negative_analyzer_time(self) -> None:
        errors = check_analyzer_manifest.check_report(
            make_report(total_analyzer_ms=-1),
            make_manifest(),
            make_baseline(),
        )
        self.assertTrue(
            any("totalAnalyzerMs must be non-negative" in error for error in errors)
        )

    def test_rejects_non_finite_analyzer_time(self) -> None:
        errors = check_analyzer_manifest.check_report(
            make_report(total_analyzer_ms=float("nan")),
            make_manifest(),
            make_baseline(),
        )
        self.assertTrue(
            any("totalAnalyzerMs must be finite" in error for error in errors)
        )

    def test_rejects_oversized_analyzer_time(self) -> None:
        errors = check_analyzer_manifest.check_report(
            make_report(total_analyzer_ms=10**400),
            make_manifest(),
            make_baseline(),
        )
        self.assertTrue(
            any("too large to represent" in error for error in errors)
        )

    def test_rejects_negative_budget(self) -> None:
        errors = check_analyzer_manifest.check_report(
            make_report(),
            make_manifest(),
            make_baseline(max_total_analyzer_ms=-1),
        )
        self.assertTrue(
            any(
                "maxTotalAnalyzerMs must be non-negative" in error
                for error in errors
            )
        )

    def test_rejects_report_from_failed_build(self) -> None:
        report = make_report()
        report["buildExitCode"] = 1
        errors = check_analyzer_manifest.check_report(
            report, make_manifest(), make_baseline()
        )
        self.assertTrue(any("buildExitCode" in error for error in errors))

    def test_accepts_documented_unloaded_analyzer(self) -> None:
        manifest = make_manifest(expectation="not-loaded")
        errors = check_analyzer_manifest.check_report(
            make_report(analyzers=[{"name": "Other.Analyzers", "projects": ["Alpha"]}]),
            manifest,
            make_baseline(),
        )
        self.assertEqual([], errors)

    def test_rejects_stale_not_loaded_expectation(self) -> None:
        errors = check_analyzer_manifest.check_report(
            make_report(), make_manifest(expectation="not-loaded"), make_baseline()
        )
        self.assertTrue(
            any("documented as not loaded" in error for error in errors)
        )

    def test_cli_returns_failure_for_budget_breach(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            report_path = root / "report.json"
            manifest_path = root / "manifest.json"
            baseline_path = root / "baseline.json"
            report_path.write_text(
                json.dumps(make_report(total_analyzer_ms=5000)), encoding="utf-8"
            )
            manifest_path.write_text(json.dumps(make_manifest()), encoding="utf-8")
            baseline_path.write_text(
                json.dumps(make_baseline(max_total_analyzer_ms=4000)), encoding="utf-8"
            )

            exit_code = check_analyzer_manifest.main(
                [
                    str(report_path),
                    "--manifest",
                    str(manifest_path),
                    "--baseline",
                    str(baseline_path),
                ]
            )

        self.assertEqual(1, exit_code)

    def test_cli_fails_when_report_is_missing(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            manifest_path = root / "manifest.json"
            baseline_path = root / "baseline.json"
            manifest_path.write_text(json.dumps(make_manifest()), encoding="utf-8")
            baseline_path.write_text(json.dumps(make_baseline()), encoding="utf-8")

            with self.assertRaises(SystemExit) as raised:
                check_analyzer_manifest.main(
                    [
                        str(root / "missing.json"),
                        "--manifest",
                        str(manifest_path),
                        "--baseline",
                        str(baseline_path),
                    ]
                )

        self.assertIn("not found", str(raised.exception))


if __name__ == "__main__":
    unittest.main()
