#!/usr/bin/env python3
"""Positive controls for Central Package Management, banned APIs, and public APIs."""

from __future__ import annotations

import subprocess
import tempfile
import unittest
import xml.etree.ElementTree as ET
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[2]
CENTRAL_PACKAGES = REPO_ROOT / "Directory.Packages.props"
BANNED_SYMBOLS = (
    REPO_ROOT
    / "src"
    / "runtime"
    / "WallstopStudios.NovaSharp.Interpreter"
    / "BannedSymbols.txt"
)
TEST_BANNED_SYMBOLS = (
    REPO_ROOT
    / "src"
    / "tests"
    / "WallstopStudios.NovaSharp.Interpreter.Tests.TUnit"
    / "BannedSymbols.txt"
)
BANNED_API_VERSION = "5.6.0"
PUBLIC_API_VERSION = "5.6.0"


def run_dotnet(arguments: list[str], cwd: Path) -> subprocess.CompletedProcess[str]:
    return subprocess.run(
        ["dotnet", *arguments],
        cwd=cwd,
        capture_output=True,
        text=True,
        check=False,
    )


def package_references(path: Path) -> list[ET.Element]:
    root = ET.parse(path).getroot()
    return [
        element
        for element in root.iter()
        if element.tag.endswith("PackageReference")
    ]


class CentralPackageManagementTests(unittest.TestCase):
    def test_repository_versions_are_central(self) -> None:
        self.assertTrue(CENTRAL_PACKAGES.is_file())
        central = ET.parse(CENTRAL_PACKAGES).getroot()
        manage = next(
            element
            for element in central.iter()
            if element.tag.endswith("ManagePackageVersionsCentrally")
        )
        self.assertEqual("true", (manage.text or "").strip().lower())

        versions = {
            element.get("Include")
            for element in central.iter()
            if element.tag.endswith("PackageVersion")
        }
        self.assertIn("Microsoft.CodeAnalysis.BannedApiAnalyzers", versions)
        self.assertIn("Microsoft.CodeAnalysis.PublicApiAnalyzers", versions)

        project_files = list((REPO_ROOT / "src").rglob("*.csproj"))
        project_files.append(REPO_ROOT / "Directory.Build.props")
        for path in project_files:
            for reference in package_references(path):
                name = reference.get("Include")
                self.assertIsNotNone(name, f"{path}: PackageReference without Include")
                self.assertIsNone(
                    reference.get("Version"),
                    f"{path}: {name} must take its version from {CENTRAL_PACKAGES.name}",
                )
                self.assertIn(name, versions, f"{path}: {name} is not in central versions")

    def test_missing_central_version_fails_restore(self) -> None:
        with tempfile.TemporaryDirectory(prefix="novasharp-cpm-") as directory:
            root = Path(directory)
            (root / "Directory.Packages.props").write_text(
                """<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  </PropertyGroup>
</Project>
""",
                encoding="utf-8",
            )
            (root / "Probe.csproj").write_text(
                """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.CodeAnalysis.BannedApiAnalyzers" />
  </ItemGroup>
</Project>
""",
                encoding="utf-8",
            )
            failed = run_dotnet(["restore", "Probe.csproj", "--nologo"], root)
            self.assertNotEqual(0, failed.returncode)
            self.assertIn("NU1010", failed.stdout + failed.stderr)

            (root / "Directory.Packages.props").write_text(
                f"""<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  </PropertyGroup>
  <ItemGroup>
    <PackageVersion Include="Microsoft.CodeAnalysis.BannedApiAnalyzers" Version="{BANNED_API_VERSION}" />
  </ItemGroup>
</Project>
""",
                encoding="utf-8",
            )
            passed = run_dotnet(["restore", "Probe.csproj", "--nologo"], root)
            self.assertEqual(0, passed.returncode, passed.stdout + passed.stderr)


class GateWiringTests(unittest.TestCase):
    def test_repository_projects_opt_into_each_gate(self) -> None:
        build_props = ET.parse(REPO_ROOT / "Directory.Build.props").getroot()
        packages = {
            element.get("Include")
            for element in build_props.iter()
            if element.tag.endswith("PackageReference")
        }
        self.assertIn("Microsoft.CodeAnalysis.BannedApiAnalyzers", packages)

        interpreter = ET.parse(
            REPO_ROOT
            / "src"
            / "runtime"
            / "WallstopStudios.NovaSharp.Interpreter"
            / "WallstopStudios.NovaSharp.Interpreter.csproj"
        ).getroot()
        interpreter_packages = {
            element.get("Include")
            for element in interpreter.iter()
            if element.tag.endswith("PackageReference")
        }
        self.assertIn("Microsoft.CodeAnalysis.PublicApiAnalyzers", interpreter_packages)
        additional_files = {
            Path(element.get("Include", "")).name
            for element in interpreter.iter()
            if element.tag.endswith("AdditionalFiles")
        }
        self.assertLessEqual(
            {"BannedSymbols.txt", "PublicAPI.Shipped.txt", "PublicAPI.Unshipped.txt"},
            additional_files,
        )

        editorconfig = (REPO_ROOT / ".editorconfig").read_text(encoding="utf-8")
        for rule in ("RS0016", "RS0017", "RS0030"):
            self.assertIn(f"dotnet_diagnostic.{rule}.severity = error", editorconfig)


class BannedApiTests(unittest.TestCase):
    def test_committed_symbols_cover_required_apis(self) -> None:
        symbols = BANNED_SYMBOLS.read_text(encoding="utf-8")
        for symbol in (
            "P:System.DateTime.Now",
            "P:System.DateTime.UtcNow",
            "T:System.Random",
            "M:System.Enum.ToString",
        ):
            self.assertIn(symbol, symbols)
        self.assertIn(
            "M:System.IO.Path.GetTempPath",
            TEST_BANNED_SYMBOLS.read_text(encoding="utf-8"),
        )

    def test_banned_call_fails_and_justified_suppression_passes(self) -> None:
        with tempfile.TemporaryDirectory(prefix="novasharp-banned-api-") as directory:
            root = Path(directory)
            (root / "Probe.csproj").write_text(
                f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.CodeAnalysis.BannedApiAnalyzers" Version="{BANNED_API_VERSION}" PrivateAssets="all" />
    <AdditionalFiles Include="{BANNED_SYMBOLS}" />
  </ItemGroup>
</Project>
""",
                encoding="utf-8",
            )
            source = root / "Probe.cs"
            source.write_text(
                """using System;

internal static class Probe
{
    internal static DateTime Now() => DateTime.Now;
}
""",
                encoding="utf-8",
            )
            failed = run_dotnet(["build", "Probe.csproj", "--nologo", "-v:quiet"], root)
            self.assertNotEqual(0, failed.returncode)
            self.assertIn("RS0030", failed.stdout + failed.stderr)

            source.write_text(
                """using System;

internal static class Probe
{
#pragma warning disable RS0030 // The probe verifies that documented suppressions pass.
    internal static DateTime Now() => DateTime.Now;
#pragma warning restore RS0030
}
""",
                encoding="utf-8",
            )
            passed = run_dotnet(["build", "Probe.csproj", "--nologo", "-v:quiet"], root)
            self.assertEqual(0, passed.returncode, passed.stdout + passed.stderr)


class PublicApiTests(unittest.TestCase):
    def test_unshipped_addition_and_removal_are_reported(self) -> None:
        with tempfile.TemporaryDirectory(prefix="novasharp-public-api-") as directory:
            root = Path(directory)
            shipped = root / "PublicAPI.Shipped.txt"
            unshipped = root / "PublicAPI.Unshipped.txt"
            shipped.write_text("", encoding="utf-8")
            unshipped.write_text("", encoding="utf-8")
            (root / "Probe.csproj").write_text(
                f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.CodeAnalysis.PublicApiAnalyzers" Version="{PUBLIC_API_VERSION}" PrivateAssets="all" />
    <AdditionalFiles Include="PublicAPI.Shipped.txt" />
    <AdditionalFiles Include="PublicAPI.Unshipped.txt" />
  </ItemGroup>
</Project>
""",
                encoding="utf-8",
            )
            source = root / "Probe.cs"
            source.write_text(
                """public static class Probe
{
    public static void Run() { }
}
""",
                encoding="utf-8",
            )
            added = run_dotnet(["build", "Probe.csproj", "--nologo", "-v:quiet"], root)
            self.assertNotEqual(0, added.returncode)
            self.assertIn("RS0016", added.stdout + added.stderr)

            unshipped.write_text(
                "Probe\nstatic Probe.Run() -> void\n", encoding="utf-8"
            )
            passed = run_dotnet(["build", "Probe.csproj", "--nologo", "-v:quiet"], root)
            self.assertEqual(0, passed.returncode, passed.stdout + passed.stderr)

            shipped.write_text(
                "Probe\nstatic Probe.Run() -> void\n", encoding="utf-8"
            )
            unshipped.write_text("", encoding="utf-8")
            source.write_text(
                """internal static class Probe
{
    internal static void Run() { }
}
""",
                encoding="utf-8",
            )
            removed = run_dotnet(["build", "Probe.csproj", "--nologo", "-v:quiet"], root)
            self.assertNotEqual(0, removed.returncode)
            self.assertIn("RS0017", removed.stdout + removed.stderr)


if __name__ == "__main__":
    unittest.main()
