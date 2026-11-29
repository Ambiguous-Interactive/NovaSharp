#!/usr/bin/env python3
"""Fail when `dotnet list package --vulnerable` reports a vulnerable package."""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path

GROUPS = ("topLevelPackages", "transitivePackages")


def load_report(path: Path) -> dict:
    try:
        report = json.loads(path.read_text(encoding="utf-8"))
    except FileNotFoundError:
        raise SystemExit(f"error: NuGet audit report not found: {path}") from None
    except json.JSONDecodeError as exc:
        raise SystemExit(f"error: NuGet audit report is not valid JSON: {exc}") from None
    if not isinstance(report, dict):
        raise SystemExit("error: NuGet audit report must be a JSON object.")
    return report


def collect_vulnerabilities(report: dict) -> list[str]:
    """Return one actionable line per reported vulnerability."""
    errors: list[str] = []
    projects = report.get("projects")
    if not isinstance(projects, list) or not projects:
        return ["report.projects must be a non-empty list."]

    for project in projects:
        if not isinstance(project, dict):
            errors.append(f"project entry is not an object: {project!r}.")
            continue
        path = project.get("path")
        if not isinstance(path, str) or not path:
            errors.append(f"project entry is missing a path: {project!r}.")
            continue
        frameworks = project.get("frameworks", [])
        if frameworks is None:
            continue
        if not isinstance(frameworks, list):
            errors.append(f"{path}: frameworks must be a list.")
            continue
        for framework in frameworks:
            if not isinstance(framework, dict):
                errors.append(f"{path}: framework entry is not an object.")
                continue
            name = framework.get("framework")
            if not isinstance(name, str) or not name:
                errors.append(f"{path}: framework entry is missing a name.")
                continue
            for group in GROUPS:
                packages = framework.get(group, [])
                if packages is None:
                    continue
                if not isinstance(packages, list):
                    errors.append(f"{path} ({name}): {group} must be a list.")
                    continue
                for package in packages:
                    if not isinstance(package, dict):
                        errors.append(f"{path} ({name}): package entry is not an object.")
                        continue
                    package_id = package.get("id")
                    resolved = package.get("resolvedVersion", "unknown")
                    vulnerabilities = package.get("vulnerabilities", [])
                    if vulnerabilities is None:
                        continue
                    if not isinstance(vulnerabilities, list):
                        errors.append(
                            f"{path} ({name}): {package_id} vulnerabilities must be a list."
                        )
                        continue
                    for vulnerability in vulnerabilities:
                        if not isinstance(vulnerability, dict):
                            errors.append(
                                f"{path} ({name}): {package_id} vulnerability is not an object."
                            )
                            continue
                        severity = vulnerability.get("severity", "unknown")
                        advisory = vulnerability.get("advisoryurl", "no advisory URL")
                        errors.append(
                            f"{path} ({name}): {package_id} {resolved} has a "
                            f"{severity} severity vulnerability: {advisory}"
                        )
    return errors


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("report", type=Path, help="JSON from dotnet list package --vulnerable.")
    args = parser.parse_args(argv)

    errors = collect_vulnerabilities(load_report(args.report))
    if errors:
        print("NuGet audit failed:", file=sys.stderr)
        for error in errors:
            print(f"  - {error}", file=sys.stderr)
        return 1

    print("NuGet audit passed: no vulnerable direct or transitive packages.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
