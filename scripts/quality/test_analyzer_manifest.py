#!/usr/bin/env python3
"""Positive controls for the analyzer report parser and manifest checker."""

from __future__ import annotations

import json
import tempfile
import unittest
from pathlib import Path

import analyzer_report
import check_analyzer_manifest


def make_report(
    analyzers: list[dict] | None = None,
    projects: list[str] | None = None,
    total_analyzer_ms: float = 2000.0,
) -> dict:
    projects = projects if projects is not None else ["Alpha", "Beta"]
    analyzers = (
        analyzers
        if analyzers is not None
        else [
            {
                "name": "Microsoft.CodeAnalysis.NetAnalyzers",
                "version": "10.0.0.0",
                "totalMs": total_analyzer_ms,
                "sharePercent": 100.0,
                "projectCount": len(projects),
                "projects": list(projects),
            }
        ]
    )
    return {
        "schemaVersion": 1,
        "totalAnalyzerMs": total_analyzer_ms,
        "buildMs": 4000,
        "buildExitCode": 0,
        "loadedAnalyzerCount": len(analyzers),
        "analyzers": analyzers,
        "projects": [{"name": name, "targetFramework": "net8.0"} for name in projects],
    }


def make_manifest(
    expectation: str = "loaded",
    required_projects: object = "all",
) -> dict:
    return {
        "schemaVersion": 1,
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
                     Begin writing request for Alpha (net8.0) (TaskId:1)
                     End writing request for Alpha (net8.0) (TaskId:1)
                     Total analyzer execution time: 1.500 seconds. (TaskId:1)
                     Time (s)    %   Analyzer (TaskId:1)
                     1.000   67   Microsoft.CodeAnalysis.NetAnalyzers, Version=10.0.0.0, Culture=neutral, PublicKeyToken=abc (TaskId:1)
                     0.400   27      Some.Rule (CA1062) (TaskId:1)
                     Begin writing request for Beta (netstandard2.0) (TaskId:2)
                     End writing request for Beta (netstandard2.0) (TaskId:2)
                     Total analyzer execution time: 0.500 seconds. (TaskId:2)
                     Time (s)    %   Analyzer (TaskId:2)
                     0.500  100   TUnit.Analyzers, Version=1.0.0.0, Culture=neutral, PublicKeyToken=def (TaskId:2)
                     <0.001   <1   Example.Analyzers, Version=1.0.0.0, Culture=neutral, PublicKeyToken=ghi (TaskId:2)
                     Total generator execution time: 0.250 seconds. (TaskId:2)
                     Time (s)    %   Generator (TaskId:2)
                     0.250  100   Some.Generator, Version=1.0.0.0, Culture=neutral, PublicKeyToken=ghi (TaskId:2)
"""
        report = analyzer_report.build_report(
            text, build_ms=4000, build_exit_code=0, generated_at="2026-01-01T00:00:00+00:00"
        )

        self.assertEqual(2000.0, report["totalAnalyzerMs"])
        self.assertEqual(250.0, report["totalGeneratorMs"])
        self.assertEqual(3, report["loadedAnalyzerCount"])
        self.assertEqual(2, report["projectCount"])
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
                analyzers=[
                    {
                        "name": "Microsoft.CodeAnalysis.NetAnalyzers",
                        "projects": ["Alpha"],
                    }
                ]
            ),
            make_manifest(),
            make_baseline(),
        )
        self.assertTrue(any("did not run for: Beta" in error for error in errors))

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
