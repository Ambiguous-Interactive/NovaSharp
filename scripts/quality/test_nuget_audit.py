#!/usr/bin/env python3
"""Positive controls for the NuGet audit gate."""

from __future__ import annotations

import json
import os
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path

import check_nuget_audit

SCRIPT_DIR = Path(__file__).resolve().parent
AUDIT_SCRIPT = SCRIPT_DIR / "nuget-audit.sh"
NETWORK_TESTS_ENABLED = os.environ.get("NOVASHARP_SKIP_NETWORK_TESTS") != "1"


def vulnerable_report(transitive: bool = False) -> dict:
    package = {
        "id": "Newtonsoft.Json",
        "resolvedVersion": "12.0.1",
        "vulnerabilities": [
            {
                "severity": "High",
                "advisoryurl": "https://github.com/advisories/GHSA-5crp-9r3c-p9vr",
            }
        ],
    }
    framework = {
        "framework": "net8.0",
        "topLevelPackages": [] if transitive else [package],
        "transitivePackages": [package] if transitive else [],
    }
    return {
        "version": 1,
        "parameters": "--vulnerable --include-transitive",
        "sources": [check_nuget_audit.DEFAULT_AUDIT_SOURCE],
        "projects": [{"path": "/repo/sample.csproj", "frameworks": [framework]}],
    }


class NuGetAuditParserTests(unittest.TestCase):
    def test_clean_report_passes(self) -> None:
        report = {
            "version": 1,
            "parameters": "--vulnerable --include-transitive",
            "sources": [check_nuget_audit.DEFAULT_AUDIT_SOURCE],
            "projects": [{"path": "/repo/sample.csproj"}],
        }
        self.assertEqual([], check_nuget_audit.collect_vulnerabilities(report))

    def test_direct_vulnerability_is_reported(self) -> None:
        errors = check_nuget_audit.collect_vulnerabilities(vulnerable_report())
        self.assertEqual(1, len(errors))
        self.assertIn("Newtonsoft.Json 12.0.1", errors[0])
        self.assertIn("High severity", errors[0])
        self.assertIn("GHSA-5crp-9r3c-p9vr", errors[0])

    def test_transitive_vulnerability_is_reported(self) -> None:
        errors = check_nuget_audit.collect_vulnerabilities(
            vulnerable_report(transitive=True)
        )
        self.assertEqual(1, len(errors))
        self.assertIn("sample.csproj (net8.0)", errors[0])

    def test_missing_projects_fails_closed(self) -> None:
        errors = check_nuget_audit.collect_vulnerabilities(
            {
                "version": 1,
                "parameters": "--vulnerable --include-transitive",
                "sources": [check_nuget_audit.DEFAULT_AUDIT_SOURCE],
            }
        )
        self.assertEqual(["report.projects must be a non-empty list."], errors)

    def test_missing_vulnerability_source_fails_closed(self) -> None:
        errors = check_nuget_audit.collect_vulnerabilities(
            {
                "version": 1,
                "parameters": "--vulnerable --include-transitive",
                "sources": ["https://local.example/v3/index.json"],
                "projects": [{"path": "/repo/sample.csproj"}],
            }
        )
        self.assertEqual(1, len(errors))
        self.assertIn("required audit source", errors[0])

    def test_listed_package_without_details_fails_closed(self) -> None:
        errors = check_nuget_audit.collect_vulnerabilities(
            {
                "version": 1,
                "parameters": "--vulnerable --include-transitive",
                "sources": [check_nuget_audit.DEFAULT_AUDIT_SOURCE],
                "projects": [
                    {
                        "path": "/repo/sample.csproj",
                        "frameworks": [
                            {
                                "framework": "net8.0",
                                "topLevelPackages": [
                                    {"id": "Sample", "resolvedVersion": "1.0.0"}
                                ],
                            }
                        ],
                    }
                ],
            }
        )
        self.assertEqual(1, len(errors))
        self.assertIn("without vulnerability details", errors[0])

    def test_direct_only_report_fails_closed(self) -> None:
        errors = check_nuget_audit.collect_vulnerabilities(
            {
                "version": 1,
                "parameters": "--vulnerable",
                "sources": [check_nuget_audit.DEFAULT_AUDIT_SOURCE],
                "projects": [{"path": "/repo/sample.csproj"}],
            }
        )
        self.assertEqual(1, len(errors))
        self.assertIn("--include-transitive", errors[0])

    def test_problems_fail_closed(self) -> None:
        errors = check_nuget_audit.collect_vulnerabilities(
            {
                "version": 1,
                "parameters": "--vulnerable --include-transitive",
                "sources": [check_nuget_audit.DEFAULT_AUDIT_SOURCE],
                "problems": ["audit service unavailable"],
                "projects": [{"path": "/repo/sample.csproj"}],
            }
        )
        self.assertEqual(1, len(errors))
        self.assertIn("audit service unavailable", errors[0])

    def test_malformed_frameworks_fails_closed(self) -> None:
        report = {
            "parameters": "--vulnerable --include-transitive",
            "sources": [check_nuget_audit.DEFAULT_AUDIT_SOURCE],
            "projects": [{"path": "a.csproj", "frameworks": "net8.0"}],
        }
        self.assertEqual(
            ["a.csproj: frameworks must be a list."],
            check_nuget_audit.collect_vulnerabilities(report),
        )

    def test_invalid_json_is_rejected(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "report.json"
            path.write_text("{", encoding="utf-8")
            with self.assertRaises(SystemExit) as raised:
                check_nuget_audit.load_report(path)
            self.assertIn("not valid JSON", str(raised.exception))


@unittest.skipUnless(shutil.which("dotnet"), "dotnet is required for the audit script control")
class NuGetAuditScriptTests(unittest.TestCase):
    def test_unrestored_project_reports_the_list_failure(self) -> None:
        with tempfile.TemporaryDirectory(prefix="novasharp-nuget-audit-") as directory:
            root = Path(directory)
            project = root / "unrestored.csproj"
            project.write_text(
                """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
  </PropertyGroup>
</Project>
""",
                encoding="utf-8",
            )
            output = root / "audit.json"
            audit = subprocess.run(
                [str(AUDIT_SCRIPT), str(project), str(output)],
                capture_output=True,
                text=True,
                check=False,
            )
            self.assertNotEqual(0, audit.returncode)
            self.assertIn("dotnet list package failed", audit.stderr)
            self.assertIn(str(project), audit.stderr)


@unittest.skipUnless(
    NETWORK_TESTS_ENABLED and shutil.which("dotnet"),
    "network and dotnet are required for the audit network control",
)
class NuGetAuditNetworkTests(unittest.TestCase):
    def test_known_vulnerable_fixture_fails(self) -> None:
        with tempfile.TemporaryDirectory(prefix="novasharp-nuget-audit-") as directory:
            root = Path(directory)
            project = root / "vulnerable.csproj"
            project.write_text(
                """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Newtonsoft.Json" Version="12.0.1" />
  </ItemGroup>
</Project>
""",
                encoding="utf-8",
            )
            restore = subprocess.run(
                ["dotnet", "restore", str(project), "--nologo", "--verbosity", "quiet"],
                capture_output=True,
                text=True,
                check=False,
            )
            self.assertEqual(0, restore.returncode, restore.stderr)

            output = root / "audit.json"
            audit = subprocess.run(
                [str(AUDIT_SCRIPT), str(project), str(output)],
                capture_output=True,
                text=True,
                check=False,
            )
            self.assertEqual(1, audit.returncode, audit.stdout + audit.stderr)
            self.assertIn("Newtonsoft.Json 12.0.1", audit.stderr)
            self.assertIn("GHSA-5crp-9r3c-p9vr", audit.stderr)
            self.assertTrue(json.loads(output.read_text(encoding="utf-8"))["projects"])


if __name__ == "__main__":
    unittest.main()
