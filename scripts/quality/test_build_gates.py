#!/usr/bin/env python3
"""Positive controls for Central Package Management, banned APIs, public APIs, and curated analyzers."""

from __future__ import annotations

import subprocess
import json
import os
import re
import shutil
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
TEST_BANNED_SYMBOLS = REPO_ROOT / "src" / "tests" / "TestInfrastructure" / "BannedSymbols.txt"


def central_version(package: str) -> str:
    root = ET.parse(CENTRAL_PACKAGES).getroot()
    for element in root.iter():
        if element.tag.endswith(("PackageVersion", "GlobalPackageReference")) and element.get(
            "Include"
        ) == package:
            version = element.get("Version")
            if version:
                return version
    raise AssertionError(f"{package} is missing from {CENTRAL_PACKAGES}")


BANNED_API_VERSION = central_version("Microsoft.CodeAnalysis.BannedApiAnalyzers")
PUBLIC_API_VERSION = central_version("Microsoft.CodeAnalysis.PublicApiAnalyzers")
MEZIANTOU_VERSION = central_version("Meziantou.Analyzer")
MEZIANTOU_RULES = (
    "MA0002",
    "MA0009",
    "MA0011",
    "MA0024",
    "MA0065",
    "MA0066",
    "MA0074",
    "MA0075",
    "MA0076",
    "MA0082",
    "MA0150",
)


def expand_editorconfig_braces(pattern: str) -> list[str]:
    """Expand nested EditorConfig `{a,b}` alternatives into concrete patterns."""
    start = pattern.find("{")
    if start < 0:
        return [pattern]
    depth = 0
    end = -1
    for index in range(start, len(pattern)):
        if pattern[index] == "{":
            depth += 1
        elif pattern[index] == "}":
            depth -= 1
            if depth == 0:
                end = index
                break
    if end < 0:
        return [pattern]

    alternatives: list[str] = []
    current: list[str] = []
    depth = 0
    for character in pattern[start + 1 : end]:
        if character == "{":
            depth += 1
            current.append(character)
        elif character == "}":
            depth -= 1
            current.append(character)
        elif character == "," and depth == 0:
            alternatives.append("".join(current))
            current = []
        else:
            current.append(character)
    alternatives.append("".join(current))

    expanded: list[str] = []
    for alternative in alternatives:
        expanded.extend(
            expand_editorconfig_braces(pattern[:start] + alternative + pattern[end + 1 :])
        )
    return expanded


def translate_editorconfig_glob(pattern: str) -> str:
    """Translate one EditorConfig glob without letting single `*` cross `/`."""
    output: list[str] = []
    index = 0
    while index < len(pattern):
        character = pattern[index]
        if character == "*":
            if index + 1 < len(pattern) and pattern[index + 1] == "*":
                if index + 2 < len(pattern) and pattern[index + 2] == "/":
                    output.append("(?:.*/)?")
                    index += 3
                else:
                    output.append(".*")
                    index += 2
            else:
                output.append("[^/]*")
                index += 1
        elif character == "?":
            output.append("[^/]")
            index += 1
        elif character == "[":
            end = index + 1
            if end < len(pattern) and pattern[end] in ("!", "^"):
                end += 1
            if end < len(pattern) and pattern[end] == "]":
                end += 1
            while end < len(pattern) and pattern[end] != "]":
                end += 1
            if end >= len(pattern):
                output.append(r"\[")
                index += 1
            else:
                character_class = pattern[index + 1 : end]
                if character_class.startswith("!"):
                    character_class = "^" + character_class[1:]
                output.append(f"[{character_class}]")
                index = end + 1
        else:
            output.append(re.escape(character))
            index += 1
    return "".join(output)


def editorconfig_glob_to_regex(pattern: str) -> re.Pattern[str]:
    alternatives = expand_editorconfig_braces(pattern)
    return re.compile(
        "^(?:" + "|".join(translate_editorconfig_glob(item) for item in alternatives) + ")$"
    )


def apply_editorconfig(editorconfig: str, rule: str, path: str, severity: str) -> str:
    """Apply one EditorConfig file's sections to the current severity."""
    matches = True
    for raw_line in editorconfig.splitlines():
        line = raw_line.strip()
        if not line or line.startswith(("#", ";")):
            continue
        if line.startswith("[") and line.endswith("]"):
            pattern = line[1:-1]
            root_anchored = pattern.startswith("/")
            if root_anchored:
                pattern = pattern[1:]
            if root_anchored or "/" in pattern:
                matches = bool(editorconfig_glob_to_regex(pattern).match(path))
            else:
                matches = bool(
                    editorconfig_glob_to_regex(pattern).match(path.rsplit("/", 1)[-1])
                )
            continue
        if matches:
            severity_match = re.match(
                rf"dotnet_diagnostic\.{re.escape(rule)}\.severity\s*=\s*(\w+)",
                line,
                re.IGNORECASE,
            )
            if severity_match:
                severity = severity_match.group(1).lower()
    return severity


def effective_diagnostic_severity(
    rule: str, path: str, root: Path = REPO_ROOT
) -> str:
    """Resolve the effective severity across every nested .editorconfig file."""
    root = Path(root)
    current = root
    directories = [root]
    for part in Path(path).parent.parts:
        if part in ("", "."):
            continue
        current = current / part
        directories.append(current)

    configs: list[tuple[str, Path]] = []
    for directory in directories:
        config = directory / ".editorconfig"
        if not config.is_file():
            continue
        text = config.read_text(encoding="utf-8")
        if re.search(r"^\s*root\s*=\s*true\s*$", text, re.IGNORECASE | re.MULTILINE):
            configs = []
        configs.append((text, directory))

    target = root / path
    severity = "default"
    for text, directory in configs:
        relative_path = os.path.relpath(target, directory).replace(os.sep, "/")
        severity = apply_editorconfig(text, rule, relative_path, severity)
    return severity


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
    <NuGetAudit>false</NuGetAudit>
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

            (root / "Probe.csproj").write_text(
                f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <NuGetAudit>false</NuGetAudit>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.CodeAnalysis.BannedApiAnalyzers" Version="{BANNED_API_VERSION}" />
  </ItemGroup>
</Project>
""",
                encoding="utf-8",
            )
            version_on_reference = run_dotnet(["restore", "Probe.csproj", "--nologo"], root)
            self.assertNotEqual(0, version_on_reference.returncode)
            self.assertIn("NU1008", version_on_reference.stdout + version_on_reference.stderr)

    def test_tracked_lock_files_are_current_schema(self) -> None:
        lock_files = list((REPO_ROOT / "src").rglob("packages.lock.json"))
        self.assertTrue(lock_files)
        for path in lock_files:
            version = json.loads(path.read_text(encoding="utf-8")).get("version")
            self.assertEqual(2, version, f"{path} must be a version 2 lock file")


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

        remote_tests = ET.parse(
            REPO_ROOT
            / "src"
            / "tests"
            / "WallstopStudios.NovaSharp.RemoteDebugger.Tests.TUnit"
            / "WallstopStudios.NovaSharp.RemoteDebugger.Tests.TUnit.csproj"
        ).getroot()
        remote_additional_files = {
            Path(element.get("Include", "")).name
            for element in remote_tests.iter()
            if element.tag.endswith("AdditionalFiles")
        }
        self.assertIn("BannedSymbols.txt", remote_additional_files)

        infrastructure = ET.parse(
            REPO_ROOT
            / "src"
            / "runtime"
            / "WallstopStudios.NovaSharp.Interpreter.Infrastructure"
            / "WallstopStudios.NovaSharp.Interpreter.Infrastructure.csproj"
        ).getroot()
        infrastructure_additional_files = {
            Path(element.get("Include", "")).name
            for element in infrastructure.iter()
            if element.tag.endswith("AdditionalFiles")
        }
        self.assertIn("BannedSymbols.txt", infrastructure_additional_files)

        editorconfig = (REPO_ROOT / ".editorconfig").read_text(encoding="utf-8")
        for rule in ("RS0016", "RS0017", "RS0026", "RS0027", "RS0030"):
            self.assertIn(f"dotnet_diagnostic.{rule}.severity = error", editorconfig)
        for rule in ("RS0036", "RS0041"):
            self.assertIn(f"dotnet_diagnostic.{rule}.severity = none", editorconfig)


class BannedApiTests(unittest.TestCase):
    def test_committed_symbols_cover_required_apis(self) -> None:
        symbols = BANNED_SYMBOLS.read_text(encoding="utf-8")
        for symbol in (
            "P:System.DateTime.Now",
            "P:System.DateTime.UtcNow",
            "P:System.DateTimeOffset.Now",
            "P:System.DateTimeOffset.UtcNow",
            "T:System.Random",
            "M:System.Enum.ToString",
        ):
            self.assertIn(symbol, symbols)
        test_symbols = TEST_BANNED_SYMBOLS.read_text(encoding="utf-8")
        self.assertIn("M:System.IO.Path.GetTempPath", test_symbols)
        self.assertIn("M:System.IO.Path.GetTempFileName", test_symbols)

    def test_banned_call_fails_and_justified_suppression_passes(self) -> None:
        with tempfile.TemporaryDirectory(prefix="novasharp-banned-api-") as directory:
            root = Path(directory)
            (root / "Probe.csproj").write_text(
                f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <NuGetAudit>false</NuGetAudit>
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
            cases = (
                ("DateTime.Now", "internal static DateTime Now() => DateTime.Now;"),
                (
                    "DateTimeOffset.UtcNow",
                    "internal static DateTimeOffset Now() => DateTimeOffset.UtcNow;",
                ),
                ("Random", "internal static int Next() => new Random().Next();"),
                ("Enum.ToString", "internal static string Name() => ((DayOfWeek)0).ToString();"),
            )
            for symbol, body in cases:
                source.write_text(
                    f"""using System;

internal static class Probe
{{
    {body}
}}
""",
                    encoding="utf-8",
                )
                failed = run_dotnet(["build", "Probe.csproj", "--nologo", "-v:quiet"], root)
                self.assertNotEqual(0, failed.returncode, symbol)
                self.assertIn("RS0030", failed.stdout + failed.stderr, symbol)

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


def is_escaped(text: str, index: int) -> bool:
    """Return whether the character at index follows an odd run of backslashes."""
    backslashes = 0
    index -= 1
    while index >= 0 and text[index] == "\\":
        backslashes += 1
        index -= 1
    return backslashes % 2 == 1


def split_api_parameters(parameters: str) -> list[str]:
    """Split a PublicAPI parameter list without breaking generic or default values."""
    if not parameters.strip():
        return []

    parts: list[str] = []
    start = 0
    depth = 0
    quote: str | None = None
    for index, character in enumerate(parameters):
        if quote is not None:
            if character == quote and not is_escaped(parameters, index):
                quote = None
            continue
        if character in "\"'":
            quote = character
        elif character in "<([{":
            depth += 1
        elif character in ">)]}":
            depth -= 1
        elif character == "," and depth == 0:
            parts.append(parameters[start:index].strip())
            start = index + 1
    parts.append(parameters[start:].strip())
    return [part for part in parts if part]


def find_return_arrow(line: str) -> int:
    """Find the return-type separator outside quotes and parameter lists."""
    depth = 0
    quote: str | None = None
    index = 0
    while index < len(line) - 3:
        character = line[index]
        if quote is not None:
            if character == quote and not is_escaped(line, index):
                quote = None
        elif character in "\"'":
            quote = character
        elif character in "<([{":
            depth += 1
        elif character in ">)]}":
            depth -= 1
        elif depth == 0 and line.startswith(" -> ", index):
            return index
        index += 1
    return -1


def removed_public_api_lines(text: str) -> set[str]:
    """Return signatures removed by `*REMOVED*` entries in an API file."""
    removed: set[str] = set()
    for raw_line in text.splitlines():
        line = raw_line.strip()
        if line.startswith("*REMOVED*"):
            removed.add(line[len("*REMOVED*") :].strip())
    return removed


def strip_api_modifiers(group: str) -> str:
    """Remove leading C# modifiers from an API member prefix."""
    modifiers = (
        "static ",
        "abstract ",
        "virtual ",
        "sealed ",
        "override ",
        "readonly ",
        "new ",
        "extern ",
        "unsafe ",
    )
    group = group.strip()
    stripped_modifier = True
    while stripped_modifier:
        stripped_modifier = False
        for modifier in modifiers:
            if group.startswith(modifier):
                group = group[len(modifier) :].strip()
                stripped_modifier = True
                break
    return group


def api_method_arity(group: str) -> int:
    """Count the generic parameters declared on the member portion of an API group."""
    depth = 0
    last_dot = -1
    for index, character in enumerate(group):
        if character == "<":
            depth += 1
        elif character == ">":
            depth -= 1
        elif character == "." and depth == 0:
            last_dot = index
    member = group[last_dot + 1 :]
    start = member.find("<")
    if start < 0:
        return 0
    depth = 0
    commas = 0
    has_parameter = False
    for character in member[start:]:
        if character == "<":
            depth += 1
        elif character == ">":
            depth -= 1
            if depth == 0:
                break
        elif character == "," and depth == 1:
            commas += 1
        elif depth == 1 and not character.isspace():
            has_parameter = True
    return commas + 1 if has_parameter else 0


def normalize_type_parameters(group: str) -> str:
    """Replace generic parameter names with positional slots while keeping arity."""

    def replace(match: re.Match[str]) -> str:
        parameters = [parameter.strip() for parameter in match.group(1).split(",")]
        return "<" + ",".join("#" for _ in parameters) + ">"

    return re.sub(r"<([^<>]*)>", replace, group)


def normalize_api_group(group: str) -> str:
    """Group overloads by declaring type (with arity) and bare member name."""
    depth = 0
    last_dot = -1
    for index, character in enumerate(group):
        if character == "<":
            depth += 1
        elif character == ">":
            depth -= 1
        elif character == "." and depth == 0:
            last_dot = index

    if last_dot < 0:
        return normalize_type_parameters(group)

    declaring_type = normalize_type_parameters(group[:last_dot])
    member = group[last_dot + 1 :]
    generic_start = member.find("<")
    if generic_start >= 0:
        member = member[:generic_start]
    return f"{declaring_type}.{member}"


def parse_public_api_methods(
    text: str, removed_signatures: set[str] | None = None
) -> list[tuple[str, int, tuple[str, ...], bool]]:
    """Return (group, generic arity, parameters, has optional parameter)."""
    methods: list[tuple[str, int, tuple[str, ...], bool]] = []
    removed_signatures = removed_signatures or set()
    seen_indexers: set[tuple[str, tuple[str, ...]]] = set()
    for raw_line in text.splitlines():
        line = raw_line.strip()
        if not line or line.startswith("#") or line.startswith("*REMOVED*"):
            continue
        if line in removed_signatures:
            continue
        arrow = find_return_arrow(line)
        if arrow < 0:
            continue
        signature = line[:arrow]
        first_paren = signature.find("(")
        member_prefix = signature if first_paren < 0 else signature[:first_paren]
        indexer_marker = ".this["
        indexer_start = member_prefix.find(indexer_marker)
        if indexer_start >= 0:
            open_bracket = indexer_start + len(".this")
            depth = 0
            quote: str | None = None
            close_bracket = -1
            for index in range(open_bracket, len(signature)):
                character = signature[index]
                if quote is not None:
                    if character == quote and not is_escaped(signature, index):
                        quote = None
                    continue
                if character in "\"'":
                    quote = character
                elif character == "[":
                    depth += 1
                elif character == "]":
                    depth -= 1
                    if depth == 0:
                        close_bracket = index
                        break
            if close_bracket < 0:
                continue
            group = normalize_api_group(strip_api_modifiers(signature[:open_bracket]))
            parameters = split_api_parameters(
                signature[open_bracket + 1 : close_bracket]
            )
            indexer_key = (group, tuple(parameters))
            if indexer_key in seen_indexers:
                continue
            seen_indexers.add(indexer_key)
            has_optional = any(
                re.search(r"\s=\s", parameter) for parameter in parameters
            )
            methods.append((group, 0, tuple(parameters), has_optional))
            continue

        open_paren = signature.find("(")
        if open_paren < 0:
            continue

        depth = 0
        quote: str | None = None
        close_paren = -1
        for index in range(open_paren, len(signature)):
            character = signature[index]
            if quote is not None:
                if character == quote and not is_escaped(signature, index):
                    quote = None
                continue
            if character in "\"'":
                quote = character
            elif character == "(":
                depth += 1
            elif character == ")":
                depth -= 1
                if depth == 0:
                    close_paren = index
                    break
        if close_paren < 0:
            continue

        group_prefix = strip_api_modifiers(signature[:open_paren])
        method_arity = api_method_arity(group_prefix)
        group = normalize_api_group(group_prefix)
        parameters = split_api_parameters(signature[open_paren + 1 : close_paren])
        has_optional = any(re.search(r"\s=\s", parameter) for parameter in parameters)
        methods.append((group, method_arity, tuple(parameters), has_optional))
    return methods


def optional_parameter_shape_violations(
    shipped_text: str, unshipped_text: str
) -> list[str]:
    """Find optional-parameter shape violations in groups that contain new API."""
    combined: dict[tuple[str, int, tuple[str, ...]], tuple[str, bool, bool]] = {}
    removed = removed_public_api_lines(unshipped_text)
    for text, removed_signatures, is_unshipped in (
        (shipped_text, removed, False),
        (unshipped_text, None, True),
    ):
        for group, arity, parameters, optional in parse_public_api_methods(
            text, removed_signatures
        ):
            key = (group, arity, parameters)
            previous = combined.get(key)
            if previous is None:
                combined[key] = (group, optional, is_unshipped)
            else:
                combined[key] = (
                    group,
                    previous[1] or optional,
                    previous[2] or is_unshipped,
                )

    groups: dict[str, list[tuple[int, bool, bool]]] = {}
    for (group, _, parameters), (_, optional, is_unshipped) in combined.items():
        groups.setdefault(group, []).append((len(parameters), optional, is_unshipped))

    violations: list[str] = []
    for group, methods in sorted(groups.items()):
        if not any(is_unshipped for _, _, is_unshipped in methods):
            continue
        optional_methods = [method for method in methods if method[1]]
        if not optional_methods:
            continue
        widest = max(count for count, _, _ in methods)
        if len(optional_methods) > 1:
            violations.append(f"{group}: multiple optional-parameter overloads")
        elif any(count < widest for count, _, _ in optional_methods):
            violations.append(f"{group}: optional overload is not the widest")
    return violations


class PublicApiTests(unittest.TestCase):
    def test_every_shipped_library_tracks_its_public_api(self) -> None:
        runtime_projects = sorted(
            project
            for folder in ("runtime", "debuggers")
            for project in (REPO_ROOT / "src" / folder).glob("*/*.csproj")
        )
        self.assertTrue(runtime_projects)
        for project in runtime_projects:
            root = ET.parse(project).getroot()
            packages = {
                element.get("Include")
                for element in root.iter()
                if element.tag.endswith("PackageReference")
            }
            additional_files = {
                Path(element.get("Include", "")).name
                for element in root.iter()
                if element.tag.endswith("AdditionalFiles")
            }
            with self.subTest(project=project.name):
                self.assertIn("Microsoft.CodeAnalysis.PublicApiAnalyzers", packages)
                self.assertLessEqual(
                    {"PublicAPI.Shipped.txt", "PublicAPI.Unshipped.txt"}, additional_files
                )
                for name in ("PublicAPI.Shipped.txt", "PublicAPI.Unshipped.txt"):
                    self.assertTrue((project.parent / name).is_file(), name)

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
    <NuGetAudit>false</NuGetAudit>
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

    def test_optional_parameter_shape_rules(self) -> None:
        with tempfile.TemporaryDirectory(prefix="novasharp-api-shape-") as directory:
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
    <NuGetAudit>false</NuGetAudit>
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
    public static void Run(int value = 0) { }
    public static void Run(int value = 0, int other = 0) { }
}
""",
                encoding="utf-8",
            )
            multiple_optional = run_dotnet(
                ["build", "Probe.csproj", "--nologo", "-v:quiet"], root
            )
            self.assertNotEqual(0, multiple_optional.returncode)
            self.assertIn("RS0026", multiple_optional.stdout + multiple_optional.stderr)

            source.write_text(
                """public static class Probe
{
    public static void Run(int value = 0) { }
    public static void Run(int value, int other) { }
}
""",
                encoding="utf-8",
            )
            optional_not_widest = run_dotnet(
                ["build", "Probe.csproj", "--nologo", "-v:quiet"], root
            )
            self.assertNotEqual(0, optional_not_widest.returncode)
            self.assertIn("RS0027", optional_not_widest.stdout + optional_not_widest.stderr)

            source.write_text(
                """public static class Probe
{
    public static void Run(int value) { }
    public static void Run(int value, int other = 0) { }
}
""",
                encoding="utf-8",
            )
            unshipped.write_text(
                "Probe\n"
                "static Probe.Run(int value) -> void\n"
                "static Probe.Run(int value, int other = 0) -> void\n",
                encoding="utf-8",
            )
            accepted = run_dotnet(["build", "Probe.csproj", "--nologo", "-v:quiet"], root)
            self.assertEqual(0, accepted.returncode, accepted.stdout + accepted.stderr)

            source.write_text(
                """public static class Probe
{
    public static void Run(int value = 0) { }
    public static void Run(int value = 0, int other = 0) { }
}
""",
                encoding="utf-8",
            )
            unshipped.write_text("", encoding="utf-8")
            shipped.write_text(
                "Probe\n"
                "static Probe.Run(int value = 0) -> void\n"
                "static Probe.Run(int value = 0, int other = 0) -> void\n",
                encoding="utf-8",
            )
            grandfathered = run_dotnet(["build", "Probe.csproj", "--nologo", "-v:quiet"], root)
            self.assertEqual(
                0, grandfathered.returncode, grandfathered.stdout + grandfathered.stderr
            )

    def test_nullable_api_tracking_stays_disabled_until_cutover(self) -> None:
        props = (REPO_ROOT / "Directory.Build.props").read_text(encoding="utf-8")
        self.assertIn("<Nullable>disable</Nullable>", props)

        public_projects = [
            project
            for project in (REPO_ROOT / "src").rglob("*.csproj")
            if "/obj/" not in project.as_posix()
            and "/bin/" not in project.as_posix()
            and "PublicApiAnalyzers" in project.read_text(encoding="utf-8")
        ]
        self.assertTrue(public_projects)
        for project in public_projects:
            result = run_dotnet(
                [
                    "msbuild",
                    str(project),
                    "-getProperty:Nullable",
                    "-nologo",
                    "-v:quiet",
                ],
                REPO_ROOT,
            )
            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertEqual("disable", result.stdout.strip().splitlines()[-1])

        api_root = (
            REPO_ROOT / "src" / "runtime" / "WallstopStudios.NovaSharp.Interpreter"
        )
        for name in ("PublicAPI.Shipped.txt", "PublicAPI.Unshipped.txt"):
            contents = (api_root / name).read_text(encoding="utf-8")
            self.assertNotIn("#nullable enable", contents)
            self.assertNotIn("#nullable restore", contents)

    def test_mixed_shipped_and_unshipped_overload_shape_is_rejected(self) -> None:
        shipped = "Probe\nstatic Probe.Run(int value = 0) -> void\n"
        unshipped = "static Probe.Run(int value, int other) -> void\n"
        violations = optional_parameter_shape_violations(shipped, unshipped)
        self.assertEqual(1, len(violations))
        self.assertIn("optional overload is not the widest", violations[0])

        accepted_unshipped = "static Probe.Run(int value, int other = 0) -> void\n"
        accepted = optional_parameter_shape_violations(
            "Probe\nstatic Probe.Run(int value) -> void\n", accepted_unshipped
        )
        self.assertEqual([], accepted)

        removed_and_replaced = optional_parameter_shape_violations(
            "Probe\nstatic Probe.Run(int value = 0) -> void\n",
            "*REMOVED*static Probe.Run(int value = 0) -> void\n"
            "static Probe.Run(int value, int other = 0) -> void\n",
        )
        self.assertEqual([], removed_and_replaced)

        arrow_in_default = optional_parameter_shape_violations(
            'Probe\nstatic Probe.Run(string value = "a -> b") -> void\n',
            "static Probe.Run(string value, int other) -> void\n",
        )
        self.assertEqual(1, len(arrow_in_default))
        self.assertIn("optional overload is not the widest", arrow_in_default[0])

        generic_names = optional_parameter_shape_violations(
            "Probe\nstatic Probe.Run<U>(int value, int other) -> void\n",
            "static Probe.Run<T>(int value = 0) -> void\n",
        )
        self.assertEqual(1, len(generic_names))
        self.assertIn("optional overload is not the widest", generic_names[0])

        different_method_arity = optional_parameter_shape_violations(
            "Probe\nstatic Probe.Run<T, U>(int value, int other) -> void\n",
            "static Probe.Run<T>(int value = 0) -> void\n",
        )
        self.assertEqual(1, len(different_method_arity))
        self.assertIn("optional overload is not the widest", different_method_arity[0])

        same_parameters_different_arity = optional_parameter_shape_violations(
            "Probe\nstatic Probe.Run<T>(int value = 0) -> void\n",
            "static Probe.Run<T, U>(int value = 0) -> void\n",
        )
        self.assertEqual(1, len(same_parameters_different_arity))
        self.assertIn(
            "multiple optional-parameter overloads",
            same_parameters_different_arity[0],
        )

        different_declaring_type_arity = optional_parameter_shape_violations(
            "Namespace.Probe<T, U>.Run(int value, int other) -> void\n",
            "Namespace.Probe<T>.Run(int value = 0) -> void\n",
        )
        self.assertEqual([], different_declaring_type_arity)

        escaped_backslash_default = optional_parameter_shape_violations(
            'Probe\nstatic Probe.Run(string value = "\\\\") -> void\n',
            "static Probe.Run(string value, int other) -> void\n",
        )
        self.assertEqual(1, len(escaped_backslash_default))
        self.assertIn(
            "optional overload is not the widest", escaped_backslash_default[0]
        )

        indexer_bypass = optional_parameter_shape_violations(
            "Probe.this[int value = 0].get -> object\n"
            "Probe.this[int value = 0].set -> void\n",
            "Probe.this[int value, int other].get -> object\n"
            "Probe.this[int value, int other].set -> void\n",
        )
        self.assertEqual(1, len(indexer_bypass))
        self.assertIn("optional overload is not the widest", indexer_bypass[0])

        accepted_indexer = optional_parameter_shape_violations(
            "Probe.this[int value].get -> object\n",
            "Probe.this[int value, int other = 0].get -> object\n",
        )
        self.assertEqual([], accepted_indexer)

        virtual_indexer = optional_parameter_shape_violations(
            "virtual Probe.this[int value = 0].get -> object\n",
            "Probe.this[int value, int other].get -> object\n",
        )
        self.assertEqual(1, len(virtual_indexer))
        self.assertIn("optional overload is not the widest", virtual_indexer[0])

        indexer_accessor_addition = optional_parameter_shape_violations(
            "Probe.this[int value = 0].get -> object\n",
            "Probe.this[int value = 0].set -> void\n",
        )
        self.assertEqual([], indexer_accessor_addition)

        indexer_marker_in_default = optional_parameter_shape_violations(
            'Probe\nstatic Probe.Run(string value = ".this[") -> void\n',
            "static Probe.Run(string value, int other) -> void\n",
        )
        self.assertEqual(1, len(indexer_marker_in_default))
        self.assertIn("optional overload is not the widest", indexer_marker_in_default[0])

    def test_committed_api_files_have_no_optional_parameter_shape_violations(self) -> None:
        api_root = (
            REPO_ROOT / "src" / "runtime" / "WallstopStudios.NovaSharp.Interpreter"
        )
        shipped = (api_root / "PublicAPI.Shipped.txt").read_text(encoding="utf-8")
        unshipped = (api_root / "PublicAPI.Unshipped.txt").read_text(encoding="utf-8")
        self.assertEqual([], optional_parameter_shape_violations(shipped, unshipped))


class MeziantouAnalyzerTests(unittest.TestCase):
    def test_curated_rules_are_enabled_at_error(self) -> None:
        for rule in MEZIANTOU_RULES:
            for path in (
                "src/runtime/WallstopStudios.NovaSharp.Interpreter/Api/LuaValue.cs",
                "src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/MathModuleTUnitTests.cs",
            ):
                self.assertTrue((REPO_ROOT / path).is_file(), path)
                self.assertEqual(
                    "error",
                    effective_diagnostic_severity(rule, path),
                    f"{rule} is not error for {path}",
                )

        build_props = ET.parse(REPO_ROOT / "Directory.Build.props").getroot()
        mode = next(
            element
            for element in build_props.iter()
            if element.tag.endswith("MeziantouAnalysisMode")
        )
        self.assertEqual("None", (mode.text or "").strip())

    def test_editorconfig_globs_keep_single_star_inside_one_directory(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            (root / ".editorconfig").write_text(
                "[src/*.cs]\ndotnet_diagnostic.MA0009.severity = error\n",
                encoding="utf-8",
            )
            self.assertEqual(
                "error", effective_diagnostic_severity("MA0009", "src/Sample.cs", root)
            )
            self.assertEqual(
                "default",
                effective_diagnostic_severity("MA0009", "src/unit/Sample.cs", root),
            )

        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            (root / ".editorconfig").write_text(
                "[src/**/*.cs]\ndotnet_diagnostic.MA0009.severity = error\n",
                encoding="utf-8",
            )
            self.assertEqual(
                "error", effective_diagnostic_severity("MA0009", "src/Sample.cs", root)
            )
            self.assertEqual(
                "error",
                effective_diagnostic_severity("MA0009", "src/unit/Sample.cs", root),
            )

        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            (root / ".editorconfig").write_text(
                "[/*.cs]\ndotnet_diagnostic.MA0009.severity = error\n",
                encoding="utf-8",
            )
            self.assertEqual(
                "error", effective_diagnostic_severity("MA0009", "Sample.cs", root)
            )
            self.assertEqual(
                "default", effective_diagnostic_severity("MA0009", "src/Sample.cs", root)
            )

        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            (root / ".editorconfig").write_text(
                "[{src,lib}/*.cs]\ndotnet_diagnostic.MA0009.severity = error\n",
                encoding="utf-8",
            )
            self.assertEqual(
                "error", effective_diagnostic_severity("MA0009", "src/Sample.cs", root)
            )
            self.assertEqual(
                "error", effective_diagnostic_severity("MA0009", "lib/Sample.cs", root)
            )
            self.assertEqual(
                "default",
                effective_diagnostic_severity("MA0009", "tests/Sample.cs", root),
            )

        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            (root / ".editorconfig").write_text(
                "[src/{runtime,{tooling,samples}}/**/*.cs]\ndotnet_diagnostic.MA0009.severity = error\n",
                encoding="utf-8",
            )
            for path in (
                "src/runtime/Sample.cs",
                "src/tooling/Sample.cs",
                "src/samples/Sample.cs",
            ):
                self.assertEqual(
                    "error", effective_diagnostic_severity("MA0009", path, root)
                )
            self.assertEqual(
                "default",
                effective_diagnostic_severity("MA0009", "src/other/Sample.cs", root),
            )

        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            (root / ".editorconfig").write_text(
                "[*.cs]\nDOTNET_DIAGNOSTIC.MA0009.SEVERITY = none\n",
                encoding="utf-8",
            )
            self.assertEqual(
                "none", effective_diagnostic_severity("MA0009", "src/Sample.cs", root)
            )

    def test_nested_editorconfig_overrides_are_resolved(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            (root / ".editorconfig").write_text(
                "root = true\n[*.cs]\ndotnet_diagnostic.MA0009.severity = error\n",
                encoding="utf-8",
            )
            nested = root / "src" / "nested"
            nested.mkdir(parents=True)
            (nested / ".editorconfig").write_text(
                "[deep/*.cs]\ndotnet_diagnostic.MA0009.severity = none\n",
                encoding="utf-8",
            )

            self.assertEqual(
                "error", effective_diagnostic_severity("MA0009", "src/Sample.cs", root)
            )
            self.assertEqual(
                "error",
                effective_diagnostic_severity("MA0009", "src/nested/Sample.cs", root),
            )
            self.assertEqual(
                "none",
                effective_diagnostic_severity("MA0009", "src/nested/deep/Sample.cs", root),
            )

    def test_each_curated_rule_fires_and_clearing_the_scope_disables_it(self) -> None:
        with tempfile.TemporaryDirectory(prefix="novasharp-meziantou-") as directory:
            root = Path(directory)
            (root / "Probe.csproj").write_text(
                f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <EnableNETAnalyzers>false</EnableNETAnalyzers>
    <EnforceCodeStyleInBuild>false</EnforceCodeStyleInBuild>
    <MeziantouAnalysisMode>None</MeziantouAnalysisMode>
    <TreatWarningsAsErrors>false</TreatWarningsAsErrors>
    <NuGetAudit>false</NuGetAudit>
    <Nullable>disable</Nullable>
    <ImplicitUsings>disable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Meziantou.Analyzer" Version="{MEZIANTOU_VERSION}" PrivateAssets="all" />
  </ItemGroup>
</Project>
""",
                encoding="utf-8",
            )
            editorconfig = root / ".editorconfig"
            shutil.copyfile(REPO_ROOT / ".editorconfig", editorconfig)
            (root / "Probe.cs").write_text(
                """using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

internal static class Probe
{
    private struct DefaultKey
    {
        public int Value;
    }

    private sealed class Plain
    {
    }

    internal static void Run(double value)
    {
        Dictionary<string, int> names = new();
        Regex regex = new("a");
        int parsed = int.Parse("1");
        bool equal = EqualityComparer<string>.Default.Equals("a", "b");
        DefaultKey key = new DefaultKey { Value = 1 };
        bool keysEqual = key.Equals(default(DefaultKey));
        HashSet<DefaultKey> keys = new();
        bool starts = "a".StartsWith("b");
        string concatenated = "value:" + value;
        string interpolated = $"value:{value}";
        bool nan = value == double.NaN;
        string text = new Plain().ToString();
        _ = names;
        _ = regex;
        _ = parsed;
        _ = equal;
        _ = keysEqual;
        _ = keys;
        _ = starts;
        _ = concatenated;
        _ = interpolated;
        _ = nan;
        _ = text;
    }
}
""",
                encoding="utf-8",
            )

            failed = run_dotnet(["build", "Probe.csproj", "--nologo", "-v:quiet"], root)
            output = failed.stdout + failed.stderr
            self.assertNotEqual(0, failed.returncode, output)
            for rule in MEZIANTOU_RULES:
                self.assertIn(rule, output, f"{rule} did not fire\n{output}")

            editorconfig.write_text("root = true\n", encoding="utf-8")
            passed = run_dotnet(
                ["build", "Probe.csproj", "--nologo", "-v:quiet", "-t:Rebuild"], root
            )
            self.assertEqual(0, passed.returncode, passed.stdout + passed.stderr)


FACADE_API_ROOT = (
    REPO_ROOT / "src" / "runtime" / "WallstopStudios.NovaSharp.Interpreter"
)
HOST_API_DOC = REPO_ROOT / "docs" / "HostApi.md"
SAMPLES_ROOT = REPO_ROOT / "src" / "samples"
IMPLEMENTATION_NAMESPACE_PATTERN = re.compile(
    r"\b(?:WallstopStudios\.)?NovaSharp\.(?:Interpreter|RemoteDebugger|"
    r"VsCodeDebugger|Interop\.Generator|Analyzers|Cli)\b"
)
ROOT_NAMESPACE_IMPORT_PATTERN = re.compile(
    r"(?m)^\s*(?:global\s+)?using\s+(?:global::)?NovaSharp\s*;"
)
ROOT_NAMESPACE_ALIAS_PATTERN = re.compile(
    r"(?m)^\s*(?:global\s+)?using\s+([A-Za-z_][A-Za-z0-9_]*)\s*=\s*"
    r"(?:global::)?NovaSharp\s*;"
)
GLOBAL_ROOT_NAMESPACE_USING_PATTERN = re.compile(
    r"(?m)^\s*global\s+using\s+(?:global::)?NovaSharp\s*;"
)
GLOBAL_ROOT_NAMESPACE_ALIAS_PATTERN = re.compile(
    r"(?m)^\s*global\s+using\s+([A-Za-z_][A-Za-z0-9_]*)\s*=\s*"
    r"(?:global::)?NovaSharp\s*;"
)
ROOT_NAMESPACE_DECLARATION_PATTERN = re.compile(
    r"(?m)^\s*namespace\s+NovaSharp(?:\s*[.;{]|\s*$)"
)
SPECIAL_MEMBER_LABEL_ALIASES = {
    "constructor": "constructors",
    "constructors": "constructors",
    "indexer": "indexers",
    "indexers": "indexers",
    "operator": "operators",
    "operators": "operators",
    "implicit": "implicit",
    "explicit": "explicit",
}
QUALIFIED_MEMBER_REFERENCE_PATTERN = re.compile(
    r"\b((?:Lua|ILua)[A-Za-z0-9_]*)(?:<T>)?\.[A-Za-z_][A-Za-z0-9_]*"
)
EXCEPTION_TYPE_TOKENS = {
    "Exception",
    "LuaException",
    "LuaRuntimeException",
    "LuaSandboxException",
    "LuaSyntaxException",
}
NAMESPACE_TOKENS = {
    "Collections",
    "Generic",
    "NovaSharp",
    "Runtime",
    "Serialization",
    "System",
    "Tasks",
    "Threading",
}


def load_facade_baseline() -> tuple[set[str], dict[str, set[str]]]:
    shipped = (FACADE_API_ROOT / "PublicAPI.Shipped.txt").read_text(encoding="utf-8")
    unshipped = (FACADE_API_ROOT / "PublicAPI.Unshipped.txt").read_text(
        encoding="utf-8"
    )
    return parse_facade_baseline(shipped, unshipped)


def facade_baseline_declarations(shipped: str, unshipped: str) -> set[str]:
    """Apply `*REMOVED*` records to the shipped declarations before parsing."""
    active: set[str] = set()
    for raw_line in shipped.splitlines():
        line = raw_line.strip()
        if line and not line.startswith("#"):
            active.add(line)
    for raw_line in unshipped.splitlines():
        line = raw_line.strip()
        if not line or line.startswith("#"):
            continue
        if line.startswith("*REMOVED*"):
            active.discard(line[len("*REMOVED*") :].strip())
        else:
            active.add(line)
    return active


def parse_facade_baseline(shipped: str, unshipped: str) -> tuple[set[str], dict[str, set[str]]]:
    """Parse active PublicAPI declarations into facade types and member labels."""
    types: set[str] = set()
    members: dict[str, set[str]] = {}
    for line in sorted(facade_baseline_declarations(shipped, unshipped)):
        declaration = re.sub(r"^(?:static|override|virtual|abstract)\s+", "", line)
        match = re.match(r"NovaSharp\.([A-Za-z0-9_]+)(?:<T>)?(.*)$", declaration)
        if not match:
            raise AssertionError("Unrecognized public API line: " + line)
        type_name, rest = match.groups()
        types.add(type_name)
        member_labels = members.setdefault(type_name, set())
        if not rest.startswith("."):
            continue
        if rest.startswith(".this["):
            member_labels.add("indexers")
            continue
        if rest.startswith(".operator") or rest.startswith(".op_"):
            member_labels.add("operators")
            continue
        if rest.startswith(".implicit operator"):
            member_labels.add("implicit")
            continue
        if rest.startswith(".explicit operator"):
            member_labels.add("explicit")
            continue
        member_match = re.match(r"\.([A-Za-z_][A-Za-z0-9_]*)", rest)
        if not member_match:
            continue
        member_name = member_match.group(1)
        if member_name in {"get", "set"}:
            continue
        if member_name == type_name:
            member_labels.add("constructors")
            continue
        member_labels.add(member_name)
    return types, members


def facade_reference_entries(reference: str) -> dict[str, str]:
    """Map each type's reference bullet to the text documented inside it."""
    entries: dict[str, str] = {}
    current_type: str | None = None
    current_lines: list[str] = []

    def flush() -> None:
        if current_type is not None:
            entries[current_type] = "\n".join(current_lines)

    for line in reference.splitlines():
        if line.startswith("#"):
            flush()
            current_type = None
            current_lines = []
            continue
        if line.startswith("- "):
            flush()
            current_type = None
            current_lines = []
            match = re.match(r"- `([^`]+)`", line)
            if match:
                current_type = match.group(1).removesuffix("<T>")
                current_lines = [line]
            continue
        if current_type is not None:
            current_lines.append(line)

    flush()
    return entries


def facade_entry_tokens(text: str, type_name: str) -> set[str]:
    """Tokenize an entry after dropping qualified references to other types."""

    def keep_own_type(match: re.Match[str]) -> str:
        return match.group(0) if match.group(1) == type_name else " "

    cleaned = QUALIFIED_MEMBER_REFERENCE_PATTERN.sub(keep_own_type, text)
    return set(re.findall(r"[A-Za-z_][A-Za-z0-9_]*", cleaned))


def documented_member_claims(text: str, non_member_tokens: set[str]) -> set[str]:
    """Extract bare backticked member-name claims from one reference entry."""
    claims: set[str] = set()
    for code in re.findall(r"`([^`]+)`", text):
        token = code.strip()
        if not re.fullmatch(r"[A-Z][A-Za-z0-9]*(?:<[^>]+>)?(?:\([^`]*\))?", token):
            continue
        member = re.sub(r"\([^)]*\)$", "", token)
        member = re.sub(r"<[^>]+>$", "", member)
        if member not in non_member_tokens:
            claims.add(member)
    return claims


def documented_signature_type_claims(
    text: str, allowed_members: set[str]
) -> set[str]:
    """Extract type names from backticked signatures and generic type mentions."""
    claims: set[str] = set()
    for code in re.findall(r"`([^`]+)`", text):
        token = code.strip()
        method_match = re.fullmatch(
            r"([A-Z][A-Za-z0-9_]*)(?:<[^>]+>)?\((.*)\)", token
        )
        if method_match:
            method_name, parameters = method_match.groups()
            if method_name in allowed_members:
                claims.update(split_parameter_types(parameters))
            continue
        generic_match = re.fullmatch(r"([A-Z][A-Za-z0-9_]*)<(.+)>", token)
        if generic_match:
            generic_name, arguments = generic_match.groups()
            if generic_name not in allowed_members:
                claims.add(generic_name)
                claims.update(re.findall(r"[A-Za-z_][A-Za-z0-9_]*", arguments))
    return claims


def split_parameter_types(parameters: str) -> set[str]:
    parts: list[str] = []
    depth = 0
    current: list[str] = []
    for character in parameters:
        if character == "<":
            depth += 1
        elif character == ">":
            depth = max(0, depth - 1)
        if character == "," and depth == 0:
            parts.append("".join(current))
            current = []
        else:
            current.append(character)
    if current:
        parts.append("".join(current))

    type_tokens: set[str] = set()
    for part in parts:
        parameter = part.strip()
        if not parameter:
            continue
        parameter = parameter.split("=", 1)[0].strip()
        for modifier in ("ref ", "out ", "in ", "params "):
            if parameter.startswith(modifier):
                parameter = parameter[len(modifier) :].strip()
        parameter = re.sub(r"\s+[A-Za-z_][A-Za-z0-9_]*$", "", parameter)
        type_tokens.update(re.findall(r"[A-Za-z_][A-Za-z0-9_]*", parameter))
    return type_tokens


def facade_signature_type_tokens(shipped: str, unshipped: str) -> dict[str, set[str]]:
    """Collect parameter and return type tokens declared for each facade type."""
    tokens_by_type: dict[str, set[str]] = {}
    for line in sorted(facade_baseline_declarations(shipped, unshipped)):
        declaration = re.sub(r"^(?:static|override|virtual|abstract)\s+", "", line)
        match = re.match(r"NovaSharp\.([A-Za-z0-9_]+)(?:<T>)?(.*)$", declaration)
        if not match:
            continue
        type_name, rest = match.groups()
        type_tokens = tokens_by_type.setdefault(type_name, {type_name})
        signature_match = re.search(r"\((.*)\)\s*->", rest)
        if signature_match:
            type_tokens.update(split_parameter_types(signature_match.group(1)))
        if "->" in rest:
            return_type = rest.rsplit("->", 1)[1]
            type_tokens.update(re.findall(r"[A-Za-z_][A-Za-z0-9_]*", return_type))
    return tokens_by_type


def markdown_section(document: str, heading: str) -> str:
    lines = document.splitlines()
    try:
        start = lines.index(heading)
    except ValueError as error:
        raise AssertionError(f"Missing markdown heading: {heading}") from error
    end = len(lines)
    for index in range(start + 1, len(lines)):
        if lines[index].startswith("## "):
            end = index
            break
    return "\n".join(lines[start + 1 : end])


def facade_documentation_violations(
    shipped: str, unshipped: str, document: str
) -> list[str]:
    """Compare the analyzer baseline with the human-readable Host API document."""
    types, members = parse_facade_baseline(shipped, unshipped)
    facade_map = markdown_section(document, "## Facade map")
    documented_types = {
        name.removesuffix("<T>")
        for name in re.findall(r"`((?:Lua|ILua)[A-Za-z0-9_]*(?:<T>)?)`", facade_map)
    }

    violations: list[str] = []
    for missing_type in sorted(types - documented_types):
        violations.append(f"Facade map is missing public type {missing_type}")
    for extra_type in sorted(documented_types - types):
        violations.append(f"Facade map names unknown public type {extra_type}")

    if "## Facade member reference" not in document:
        violations.append("Host API document is missing the facade member reference")
    else:
        reference = markdown_section(document, "## Facade member reference")
        entries = facade_reference_entries(reference)
        for extra_type in sorted(set(entries) - types):
            violations.append(
                f"Facade member reference documents unknown type {extra_type}"
            )
        signature_tokens = facade_signature_type_tokens(shipped, unshipped)
        all_signature_tokens = set().union(*signature_tokens.values())
        known_type_tokens = all_signature_tokens - NAMESPACE_TOKENS
        known_type_tokens -= EXCEPTION_TYPE_TOKENS
        non_member_tokens = (
            types | all_signature_tokens | NAMESPACE_TOKENS | EXCEPTION_TYPE_TOKENS
        )
        for type_name in sorted(types):
            if type_name not in entries:
                violations.append(
                    f"Facade member reference is missing public type {type_name}"
                )
                continue
            entry_text = entries[type_name]
            tokens = facade_entry_tokens(entry_text, type_name)
            allowed_types = signature_tokens.get(type_name, {type_name})
            for token in sorted(tokens & known_type_tokens):
                if token not in allowed_types:
                    violations.append(
                        f"Facade member reference for {type_name} mentions {token} "
                        "outside its baseline signatures"
                    )
            allowed_members = members.get(type_name, set())
            for signature_type in sorted(
                documented_signature_type_claims(entry_text, allowed_members)
            ):
                if signature_type not in allowed_types:
                    violations.append(
                        f"Facade member reference for {type_name} mentions "
                        f"{signature_type} outside its baseline signatures"
                    )
            member_claims = documented_member_claims(entry_text, non_member_tokens)
            for member_name in sorted(allowed_members):
                if member_name == "constructors":
                    documented = "constructors" in tokens or "constructor" in tokens
                elif member_name == "indexers":
                    documented = "indexers" in tokens or "indexer" in tokens
                elif member_name == "operators":
                    documented = "operators" in tokens or "operator" in tokens
                elif member_name in {"implicit", "explicit"}:
                    documented = member_name in tokens
                else:
                    documented = member_name in member_claims
                if not documented:
                    violations.append(
                        f"Facade member reference is missing {type_name}.{member_name}"
                    )
            for claim in sorted(member_claims):
                if claim not in allowed_members:
                    violations.append(
                        f"Facade member reference for {type_name} documents "
                        f"unknown member {claim}"
                    )
            for alias, label in SPECIAL_MEMBER_LABEL_ALIASES.items():
                if alias in tokens and label not in allowed_members:
                    violations.append(
                        f"Facade member reference for {type_name} documents "
                        f"unknown member {label}"
                    )

    documented_references = re.findall(
        r"\b((?:Lua|ILua)[A-Za-z0-9_]*)(?:<T>)?\.([A-Za-z_][A-Za-z0-9_]*)",
        document,
    )
    for type_name, member_name in documented_references:
        if type_name not in types:
            violations.append(
                f"Host API document references unknown type {type_name}.{member_name}"
            )
        elif member_name not in members.get(type_name, set()):
            violations.append(
                f"Host API document references unknown member {type_name}.{member_name}"
            )
    return sorted(set(violations))


def strip_csharp_comments_and_strings(source: str) -> str:
    """Blank C# comments/string text while keeping interpolation expressions."""
    result: list[str] = []
    index = 0
    length = len(source)
    state = "code"
    interpolation_braces: list[int] = []
    interpolation_return_states: list[str] = []

    def blank(character: str) -> str:
        return "\n" if character == "\n" else " "

    def following(offset: int) -> str:
        position = index + offset
        return source[position] if position < length else ""

    while index < length:
        character = source[index]
        if state == "code":
            if interpolation_braces:
                if character == "{":
                    result.append("{")
                    interpolation_braces[-1] += 1
                    index += 1
                    continue
                if character == "}":
                    interpolation_braces[-1] -= 1
                    if interpolation_braces[-1] == 0:
                        interpolation_braces.pop()
                        state = interpolation_return_states.pop()
                    result.append("}")
                    index += 1
                    continue
            if character == "/" and following(1) == "/":
                result.extend((" ", " "))
                index += 2
                state = "line"
            elif character == "/" and following(1) == "*":
                result.extend((" ", " "))
                index += 2
                state = "block"
            elif source[index : index + 3] == '"""':
                result.extend((" ", " ", " "))
                index += 3
                state = "raw"
            elif character == "$" and source[index : index + 4] == '$"""':
                result.extend((" ", " ", " ", " "))
                index += 4
                state = "interp_raw"
            elif character == "$" and following(1) == "@" and following(2) == '"':
                result.extend((" ", " ", " "))
                index += 3
                state = "interp_verbatim"
            elif character == "@" and following(1) == "$" and following(2) == '"':
                result.extend((" ", " ", " "))
                index += 3
                state = "interp_verbatim"
            elif character == "$" and following(1) == '"':
                result.extend((" ", " "))
                index += 2
                state = "interp_string"
            elif character == "@" and following(1) == '"':
                result.extend((" ", " "))
                index += 2
                state = "verbatim"
            elif character == '"':
                result.append(" ")
                index += 1
                state = "string"
            elif character == "'":
                result.append(" ")
                index += 1
                state = "char"
            else:
                result.append(character)
                index += 1
        elif state == "line":
            result.append(blank(character))
            index += 1
            if character == "\n":
                state = "code"
        elif state == "block":
            if character == "*" and following(1) == "/":
                result.extend((" ", " "))
                index += 2
                state = "code"
            else:
                result.append(blank(character))
                index += 1
        elif state == "raw":
            if source[index : index + 3] == '"""':
                result.extend((" ", " ", " "))
                index += 3
                state = "code"
            else:
                result.append(blank(character))
                index += 1
        elif state == "string":
            if character == "\\" and following(1):
                result.extend((blank(character), blank(following(1))))
                index += 2
            elif character == '"':
                result.append(" ")
                index += 1
                state = "code"
            else:
                result.append(blank(character))
                index += 1
        elif state == "verbatim":
            if character == '"' and following(1) == '"':
                result.extend((" ", " "))
                index += 2
            elif character == '"':
                result.append(" ")
                index += 1
                state = "code"
            else:
                result.append(blank(character))
                index += 1
        elif state in ("interp_string", "interp_verbatim", "interp_raw"):
            verbatim = state == "interp_verbatim"
            raw = state == "interp_raw"
            if raw and source[index : index + 3] == '"""':
                result.extend((" ", " ", " "))
                index += 3
                state = "code"
            elif not verbatim and not raw and character == "\\" and following(1):
                result.extend((blank(character), blank(following(1))))
                index += 2
            elif character == "{" and following(1) == "{":
                result.extend((" ", " "))
                index += 2
            elif character == "}" and following(1) == "}":
                result.extend((" ", " "))
                index += 2
            elif character == "{":
                result.append("{")
                interpolation_braces.append(1)
                interpolation_return_states.append(state)
                index += 1
                state = "code"
            elif verbatim and character == '"' and following(1) == '"':
                result.extend((" ", " "))
                index += 2
            elif not raw and character == '"':
                result.append(" ")
                index += 1
                state = "code"
            else:
                result.append(blank(character))
                index += 1
        else:
            if character == "\\" and following(1):
                result.extend((blank(character), blank(following(1))))
                index += 2
            elif character == "'":
                result.append(" ")
                index += 1
                state = "code"
            else:
                result.append(blank(character))
                index += 1
    return "".join(result)


def sample_source_violations(
    source: str,
    facade_types: set[str],
    global_root_import: bool = False,
    global_root_aliases: set[str] | None = None,
) -> list[str]:
    """Report sample source that leaves the public root NovaSharp facade."""
    code = strip_csharp_comments_and_strings(source)
    violations: list[str] = []
    namespace_aliases = dict(
        re.findall(
            r"(?m)^\s*(?:global\s+)?using\s+([A-Za-z_][A-Za-z0-9_]*)\s*=\s*"
            r"(?:global::)?([A-Za-z_][A-Za-z0-9_.]*)\s*;",
            code,
        )
    )
    for _ in range(len(namespace_aliases)):
        changed = False
        for alias, target in list(namespace_aliases.items()):
            head, separator, remainder = target.partition(".")
            if head in namespace_aliases and head != alias:
                resolved = namespace_aliases[head] + (
                    separator + remainder if separator else ""
                )
                if resolved != target:
                    namespace_aliases[alias] = resolved
                    changed = True
        if not changed:
            break
    qualified_code = code
    for alias, target in namespace_aliases.items():
        qualified_code = re.sub(
            rf"\b{re.escape(alias)}\b", target, qualified_code
        )
    if IMPLEMENTATION_NAMESPACE_PATTERN.search(qualified_code):
        violations.append("sample references an implementation namespace")
    if facade_types:
        aliases = set(global_root_aliases or ())
        aliases.update(ROOT_NAMESPACE_ALIAS_PATTERN.findall(code))
        type_names = "|".join(
            re.escape(type_name)
            for type_name in sorted(facade_types, key=len, reverse=True)
        )
        qualified_roots = ["(?:global::)?NovaSharp"]
        qualified_roots.extend(
            re.escape(alias) for alias in sorted(aliases, key=len, reverse=True)
        )
        qualifier_pattern = "|".join(qualified_roots)
        reference_pattern = re.compile(
            rf"(?<![A-Za-z0-9_.:])(?P<qualifier>(?:{qualifier_pattern})\.)?"
            rf"(?:{type_names})\b"
        )
        matches = list(reference_pattern.finditer(code))
        if matches and not (
            global_root_import
            or ROOT_NAMESPACE_IMPORT_PATTERN.search(code)
            or ROOT_NAMESPACE_DECLARATION_PATTERN.search(code)
        ):
            if any(match.group("qualifier") is None for match in matches):
                violations.append(
                    "sample uses facade types without the root NovaSharp namespace"
                )
    return violations


def sample_project_source_files(project: Path) -> list[Path]:
    files = [
        path
        for path in sorted(project.parent.rglob("*.cs"))
        if not {".godot", "bin", "obj"} & set(path.parts)
    ]
    shared = SAMPLES_ROOT / "NovaSharp.HostSamples" / "HostConformance.cs"
    if project.parent != shared.parent and shared.is_file():
        files.append(shared)
    return files


def sample_project_has_global_root_import(project: Path) -> bool:
    return any(
        GLOBAL_ROOT_NAMESPACE_USING_PATTERN.search(
            strip_csharp_comments_and_strings(path.read_text(encoding="utf-8"))
        )
        for path in sample_project_source_files(project)
    )


def sample_project_global_root_aliases(project: Path) -> set[str]:
    aliases: set[str] = set()
    for path in sample_project_source_files(project):
        aliases.update(
            GLOBAL_ROOT_NAMESPACE_ALIAS_PATTERN.findall(
                strip_csharp_comments_and_strings(path.read_text(encoding="utf-8"))
            )
        )
    return aliases


INTERNALS_VISIBLE_TO_PATTERNS = (
    re.compile(
        r'\[assembly:\s*(?:global::)?(?:[A-Za-z_][A-Za-z0-9_]*\.)*'
        r'InternalsVisibleTo(?:Attribute)?\s*\(\s*"([^"]+)"\s*\)\s*\]'
    ),
    re.compile(r'<InternalsVisibleTo\b[^>]*\bInclude\s*=\s*"([^"]+)"'),
    re.compile(r"<InternalsVisibleTo\b[^>]*\bInclude\s*=\s*'([^']+)'"),
    re.compile(r"<InternalsVisibleTo>\s*([^<]+?)\s*</InternalsVisibleTo>"),
)


def declared_internals_visible_to(text: str) -> set[str]:
    assemblies: set[str] = set()
    for pattern in INTERNALS_VISIBLE_TO_PATTERNS:
        for value in pattern.findall(text):
            assemblies.add(value.split(",", 1)[0].strip())
    return assemblies


def internals_visible_to(root: Path = REPO_ROOT) -> set[str]:
    assemblies: set[str] = set()
    candidates = [
        root / "Directory.Build.props",
        root / "Directory.Build.targets",
    ]
    runtime_root = root / "src" / "runtime"
    if runtime_root.is_dir():
        skip_dirs = {"bin", "obj", "packages", ".godot"}
        for directory, subdirectories, files in os.walk(runtime_root):
            subdirectories[:] = [
                name for name in subdirectories if name not in skip_dirs
            ]
            for name in files:
                if name.endswith(".cs") or name.endswith(".csproj"):
                    candidates.append(Path(directory) / name)
    for path in candidates:
        if path.is_file():
            assemblies.update(
                declared_internals_visible_to(path.read_text(encoding="utf-8"))
            )
    return assemblies


def sample_project_assembly_names() -> set[str]:
    names: set[str] = set()
    for project in sorted(SAMPLES_ROOT.glob("*/*.csproj")):
        match = re.search(
            r"<AssemblyName>\s*([^<]+?)\s*</AssemblyName>",
            project.read_text(encoding="utf-8"),
        )
        names.add(match.group(1) if match else project.stem)
    return names


class FacadeContractTests(unittest.TestCase):
    def test_baseline_types_and_members_are_documented_in_host_api(self) -> None:
        shipped = (FACADE_API_ROOT / "PublicAPI.Shipped.txt").read_text(encoding="utf-8")
        unshipped = (FACADE_API_ROOT / "PublicAPI.Unshipped.txt").read_text(
            encoding="utf-8"
        )
        document = HOST_API_DOC.read_text(encoding="utf-8")
        self.assertEqual(
            [], facade_documentation_violations(shipped, unshipped, document)
        )

    def test_documentation_control_reports_missing_and_stale_members(self) -> None:
        shipped = "NovaSharp.LuaProbe\nstatic NovaSharp.LuaProbe.Run() -> void\n"
        document = (
            "## Facade map\n\n- `LuaProbe`\n\n"
            "## Facade member reference\n\n- `LuaProbe` — `Run` and `LuaProbe.Missing`.\n"
        )
        violations = facade_documentation_violations(shipped, "", document)
        self.assertEqual(
            ["Host API document references unknown member LuaProbe.Missing"], violations
        )

        missing = (
            "## Facade map\n\n- `LuaOther`\n\n"
            "## Facade member reference\n\n- `LuaOther` — `Go`.\n"
        )
        violations = facade_documentation_violations(shipped, "", missing)
        self.assertIn("Facade map is missing public type LuaProbe", violations)
        self.assertIn("Facade map names unknown public type LuaOther", violations)
        self.assertIn("Facade member reference is missing public type LuaProbe", violations)

        missing_member = (
            "## Facade map\n\n- `LuaProbe`\n\n"
            "## Facade member reference\n\n- `LuaProbe` — `Other`.\n"
        )
        violations = facade_documentation_violations(shipped, "", missing_member)
        self.assertIn("Facade member reference is missing LuaProbe.Run", violations)

        extra_reference = (
            "## Facade map\n\n- `LuaProbe`\n\n"
            "## Facade member reference\n\n"
            "- `LuaProbe` — `Run`.\n"
            "- `LuaRemoved` — `Run`.\n"
        )
        violations = facade_documentation_violations(shipped, "", extra_reference)
        self.assertIn(
            "Facade member reference documents unknown type LuaRemoved", violations
        )

    def test_documentation_control_scopes_members_to_their_type(self) -> None:
        shipped = (
            "NovaSharp.LuaProbe\n"
            "static NovaSharp.LuaProbe.Run() -> void\n"
            "NovaSharp.LuaOther\n"
            "static NovaSharp.LuaOther.Run() -> void\n"
            "static NovaSharp.LuaOther.Go() -> void\n"
        )
        document = (
            "## Facade map\n\n- `LuaProbe` and `LuaOther`\n\n"
            "## Facade member reference\n\n"
            "- `LuaProbe` — see `LuaOther.Run`.\n"
            "- `LuaOther` — `Run` and `Go`.\n"
        )
        violations = facade_documentation_violations(shipped, "", document)
        self.assertIn("Facade member reference is missing LuaProbe.Run", violations)
        self.assertNotIn("Facade member reference is missing LuaOther.Run", violations)

    def test_documentation_control_covers_special_members_and_removals(self) -> None:
        special_shipped = (
            "NovaSharp.LuaProbe\n"
            "NovaSharp.LuaProbe.LuaProbe() -> void\n"
            "NovaSharp.LuaProbe.this[int key].get -> int\n"
            "static NovaSharp.LuaProbe.operator ==("
            "NovaSharp.LuaProbe left, NovaSharp.LuaProbe right) -> bool\n"
        )
        incomplete = (
            "## Facade map\n\n- `LuaProbe`\n\n"
            "## Facade member reference\n\n- `LuaProbe` — `Run`.\n"
        )
        violations = facade_documentation_violations(special_shipped, "", incomplete)
        self.assertIn(
            "Facade member reference is missing LuaProbe.constructors", violations
        )
        self.assertIn(
            "Facade member reference is missing LuaProbe.indexers", violations
        )
        self.assertIn(
            "Facade member reference is missing LuaProbe.operators", violations
        )
        complete = (
            "## Facade map\n\n- `LuaProbe`\n\n"
            "## Facade member reference\n\n"
            "- `LuaProbe` — constructor, indexers, and operators.\n"
        )
        self.assertEqual(
            [], facade_documentation_violations(special_shipped, "", complete)
        )

        shipped = (
            "NovaSharp.LuaProbe\n"
            "static NovaSharp.LuaProbe.Run() -> void\n"
            "static NovaSharp.LuaProbe.Run(int value) -> void\n"
        )
        one_removed = "*REMOVED*static NovaSharp.LuaProbe.Run() -> void\n"
        no_run = (
            "## Facade map\n\n- `LuaProbe`\n\n"
            "## Facade member reference\n\n- `LuaProbe` — `Other`.\n"
        )
        violations = facade_documentation_violations(shipped, one_removed, no_run)
        self.assertIn("Facade member reference is missing LuaProbe.Run", violations)

        both_removed = one_removed + (
            "*REMOVED*static NovaSharp.LuaProbe.Run(int value) -> void\n"
        )
        stale_run = (
            "## Facade map\n\n- `LuaProbe`\n\n"
            "## Facade member reference\n\n- `LuaProbe` — `Run`.\n"
        )
        violations = facade_documentation_violations(shipped, both_removed, stale_run)
        self.assertIn(
            "Facade member reference for LuaProbe documents unknown member Run",
            violations,
        )

        removed_indexer = "*REMOVED*NovaSharp.LuaProbe.this[int key].get -> int\n"
        stale_indexers = (
            "## Facade map\n\n- `LuaProbe`\n\n"
            "## Facade member reference\n\n"
            "- `LuaProbe` — constructors, indexers, and operators.\n"
        )
        violations = facade_documentation_violations(
            special_shipped, removed_indexer, stale_indexers
        )
        self.assertIn(
            "Facade member reference for LuaProbe documents unknown member indexers",
            violations,
        )

    def test_documentation_control_reports_stale_signature_type_claims(self) -> None:
        shipped = (
            "NovaSharp.LuaProbe\n"
            "static NovaSharp.LuaProbe.Run(NovaSharp.LuaValue arg0) -> void\n"
            "NovaSharp.LuaOther\n"
            "static NovaSharp.LuaOther.Run("
            "System.ReadOnlySpan<NovaSharp.LuaValue> args) -> void\n"
        )
        document = (
            "## Facade map\n\n- `LuaProbe` and `LuaOther`\n\n"
            "## Facade member reference\n\n"
            "- `LuaProbe` — `Run` and `ReadOnlySpan<LuaValue>`.\n"
            "- `LuaOther` — `Run` and `ReadOnlySpan<LuaValue>`.\n"
        )
        violations = facade_documentation_violations(shipped, "", document)
        self.assertEqual(
            [
                "Facade member reference for LuaProbe mentions ReadOnlySpan "
                "outside its baseline signatures"
            ],
            violations,
        )

        unknown_signature_shipped = (
            "NovaSharp.LuaProbe\n"
            "static NovaSharp.LuaProbe.Run(int value) -> void\n"
        )
        unknown_signature_document = (
            "## Facade map\n\n- `LuaProbe`\n\n"
            "## Facade member reference\n\n"
            "- `LuaProbe` — `Run` (`Run(ReadOnlyMemory<int>)`).\n"
        )
        violations = facade_documentation_violations(
            unknown_signature_shipped, "", unknown_signature_document
        )
        self.assertIn(
            "Facade member reference for LuaProbe mentions ReadOnlyMemory "
            "outside its baseline signatures",
            violations,
        )

    def test_dotnet_and_godot_samples_use_only_the_public_root_namespace(self) -> None:
        facade_types, _ = load_facade_baseline()
        projects = sorted(SAMPLES_ROOT.glob("*/*.csproj"))
        self.assertTrue(projects)
        for project in projects:
            files = sample_project_source_files(project)
            self.assertTrue(files)
            global_root_import = sample_project_has_global_root_import(project)
            global_aliases = sample_project_global_root_aliases(project)
            for path in files:
                with self.subTest(
                    project=project.relative_to(REPO_ROOT).as_posix(),
                    path=path.relative_to(REPO_ROOT).as_posix(),
                ):
                    source = path.read_text(encoding="utf-8")
                    self.assertEqual(
                        [],
                        sample_source_violations(
                            source,
                            facade_types,
                            global_root_import,
                            global_aliases,
                        ),
                        source,
                    )

    def test_sample_namespace_control_rejects_implementation_and_missing_root(self) -> None:
        facade_types = {"LuaProbe", "LuaVersion"}
        self.assertIn(
            "sample references an implementation namespace",
            sample_source_violations(
                "using WallstopStudios.NovaSharp.Interpreter;\n"
                "using NovaSharp;\n"
                "internal static class Probe { LuaProbe Value; }\n",
                facade_types,
            ),
        )
        self.assertIn(
            "sample uses facade types without the root NovaSharp namespace",
            sample_source_violations(
                "using System;\ninternal static class Probe { LuaVersion Value; }\n",
                facade_types,
            ),
        )
        self.assertEqual(
            [],
            sample_source_violations(
                "using Facade = global::NovaSharp;\n"
                "internal static class Probe { Facade.LuaProbe Value; }\n",
                facade_types,
            ),
        )
        self.assertEqual(
            [],
            sample_source_violations(
                "internal static class Probe { global::NovaSharp.LuaProbe Value; }\n",
                facade_types,
            ),
        )
        self.assertEqual(
            [],
            sample_source_violations(
                "internal static class Probe { NovaSharp.LuaVersion Value; }\n",
                facade_types,
            ),
        )
        self.assertEqual(
            [],
            sample_source_violations(
                "namespace NovaSharp;\n"
                "internal static class Probe { LuaProbe Value; }\n",
                facade_types,
            ),
        )
        self.assertEqual(
            [],
            sample_source_violations(
                "namespace NovaSharp\n{\n"
                "internal static class Probe { LuaProbe Value; }\n"
                "}\n",
                facade_types,
            ),
        )
        self.assertEqual(
            [],
            sample_source_violations(
                "using System;\ninternal static class Probe { LuaProbe Value; }\n",
                facade_types,
                global_root_import=True,
            ),
        )
        self.assertEqual(
            [],
            sample_source_violations(
                "global using NovaSharp;\n"
                "internal static class Probe { LuaProbe Value; }\n",
                facade_types,
            ),
        )
        self.assertEqual(
            [],
            sample_source_violations(
                "// Do not use WallstopStudios.NovaSharp.Interpreter or LuaProbe.\n"
                'internal static class Probe { string Value = "LuaProbe"; }\n',
                facade_types,
            ),
        )
        self.assertIn(
            "sample references an implementation namespace",
            sample_source_violations(
                'internal static class Probe { string Value = '
                '$"{WallstopStudios.NovaSharp.Interpreter.SomeType.Value}"; }\n',
                facade_types,
            ),
        )
        self.assertIn(
            "sample references an implementation namespace",
            sample_source_violations(
                'internal static class Probe { string Value = '
                '$"""{WallstopStudios.NovaSharp.Interpreter.SomeType.Value}"""; }\n',
                facade_types,
            ),
        )
        self.assertIn(
            "sample references an implementation namespace",
            sample_source_violations(
                "using Core = WallstopStudios.NovaSharp;\n"
                "internal static class Probe "
                "{ object Value = typeof(Core.Interpreter.SomeType); }\n",
                facade_types,
            ),
        )
        self.assertEqual(
            [],
            sample_source_violations(
                "internal static class Probe { Facade.LuaProbe Value; }\n",
                facade_types,
                global_root_aliases={"Facade"},
            ),
        )
        self.assertIn(
            "sample uses facade types without the root NovaSharp namespace",
            sample_source_violations(
                "using Facade = global::NovaSharp;\n"
                "internal static class Probe { LuaProbe Value; }\n",
                facade_types,
            ),
        )
        self.assertIn(
            "sample uses facade types without the root NovaSharp namespace",
            sample_source_violations(
                "internal static class Probe { LuaProbe Value; }\n",
                facade_types,
                global_root_aliases={"Facade"},
            ),
        )
        self.assertIn(
            "sample uses facade types without the root NovaSharp namespace",
            sample_source_violations(
                "internal static class Probe "
                "{ global::NovaSharp.LuaProbe First; LuaVersion Second; }\n",
                facade_types,
            ),
        )

        baseline_types, _ = load_facade_baseline()
        for type_name in sorted(baseline_types):
            with self.subTest(type=type_name):
                violations = sample_source_violations(
                    "internal static class Probe { " + type_name + " Value; }",
                    baseline_types,
                )
                self.assertIn(
                    "sample uses facade types without the root NovaSharp namespace",
                    violations,
                )

    def test_samples_are_not_friend_assemblies_of_the_runtime(self) -> None:
        sample_names = sample_project_assembly_names()
        self.assertTrue(sample_names)
        self.assertEqual(set(), sample_names & internals_visible_to())
        declared = declared_internals_visible_to(
            '[assembly: InternalsVisibleTo("AssemblyAttributeFriend")]\n'
            '[assembly: System.Runtime.CompilerServices.InternalsVisibleTo('
            '"QualifiedFriend")]\n'
            '[assembly: global::System.Runtime.CompilerServices.'
            'InternalsVisibleToAttribute("AttributeSuffixFriend")]\n'
            '[assembly: InternalsVisibleTo('
            '"StrongNamedFriend, PublicKey=0024000004800000")]\n'
            "<ItemGroup>"
            '<InternalsVisibleTo Include="ProjectFriend" />'
            "<InternalsVisibleTo Include='SingleQuoteFriend' />"
            "</ItemGroup>\n"
        )
        self.assertEqual(
            {
                "AssemblyAttributeFriend",
                "AttributeSuffixFriend",
                "ProjectFriend",
                "QualifiedFriend",
                "SingleQuoteFriend",
                "StrongNamedFriend",
            },
            declared,
        )
        with tempfile.TemporaryDirectory(prefix="novasharp-facade-friends-") as directory:
            root = Path(directory)
            source_dir = root / "src" / "runtime" / "Probe" / "Nested"
            source_dir.mkdir(parents=True)
            (source_dir / "Friends.cs").write_text(
                '[assembly: InternalsVisibleTo("NestedSourceFriend")]\n',
                encoding="utf-8",
            )
            (root / "src" / "runtime" / "Probe" / "Probe.csproj").write_text(
                "<Project><ItemGroup>"
                '<InternalsVisibleTo Include="ProjectFriend" />'
                "</ItemGroup></Project>\n",
                encoding="utf-8",
            )
            self.assertEqual(
                {"NestedSourceFriend", "ProjectFriend"}, internals_visible_to(root)
            )


if __name__ == "__main__":
    unittest.main()
