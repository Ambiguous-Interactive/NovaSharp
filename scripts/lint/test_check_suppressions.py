#!/usr/bin/env python3
"""Focused tests for check-suppressions.py."""

from __future__ import annotations

import codecs
import importlib.util
import json
import os
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

SCRIPT_PATH = Path(__file__).with_name("check-suppressions.py")
SPEC = importlib.util.spec_from_file_location("check_suppressions", SCRIPT_PATH)
if SPEC is None or SPEC.loader is None:
    raise RuntimeError(f"Could not load {SCRIPT_PATH}")
MODULE = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = MODULE
SPEC.loader.exec_module(MODULE)


def suppression_source(*lines: str) -> str:
    return "\n".join(lines) + "\n"


class SuppressionAuditTests(unittest.TestCase):
    def setUp(self) -> None:
        self.directory = tempfile.TemporaryDirectory()
        self.root = Path(self.directory.name)

    def tearDown(self) -> None:
        self.directory.cleanup()

    def write(self, name: str, content: str) -> Path:
        path = self.root / "src" / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(content, encoding="utf-8")
        return path

    def test_accepts_justified_pragma_and_attribute(self) -> None:
        self.write(
            "Justified.cs",
            suppression_source(
                "#pragma warning disable RS0030 // Enum names intentionally fall back to ToString().",
                "[assembly: SuppressMessage(",
                '    "Naming",',
                '    "CA1711:Identifiers should not have incorrect suffix",',
                '    Justification = "The public enum suffix is part of the shipped host API.")]',
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual([], report.violations)
        self.assertEqual(2, len(report.suppressions))
        self.assertEqual({"RS0030": 1, "CA1711": 1}, report.rule_counts())

    def test_accepts_concatenated_and_qualified_justifications(self) -> None:
        self.write(
            "Qualified.cs",
            suppression_source(
                "[System.Diagnostics.CodeAnalysis.SuppressMessage(",
                '    "Design",',
                '    "CA1034:Nested types should not be visible",',
                '    Justification = "The nested type is required by the '
                + 'parser contract."',
                "    + \" The shape mirrors upstream Lua.\")]",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual([], report.violations)

    def test_accepts_raw_string_and_named_check_id(self) -> None:
        self.write(
            "Raw.cs",
            suppression_source(
                "\ufeff[assembly: global::System.Diagnostics.CodeAnalysis.SuppressMessage(",
                '    category: "Design",',
                '    checkId: "CA1024",',
                '    Justification = """A raw string is still a literal justification.""")]',
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual([], report.violations)
        self.assertEqual(("CA1024",), report.suppressions[0].rules)

    def test_accepts_pragma_after_byte_order_mark(self) -> None:
        self.write(
            "Bom.cs",
            suppression_source(
                "\ufeff#pragma warning disable RS0030 // Undefined enum values intentionally fall back to ToString().",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual([], report.violations)
        self.assertEqual(1, len(report.suppressions))

    def test_rejects_pragma_after_byte_order_mark_without_justification(self) -> None:
        self.write(
            "BomBad.cs",
            suppression_source("\ufeff#pragma warning disable RS0030"),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual(1, report.violations[0].suppression.line)

    def test_detects_aliased_suppression_attributes(self) -> None:
        self.write(
            "Alias.cs",
            suppression_source(
                "using SM = System.Diagnostics.CodeAnalysis.SuppressMessageAttribute;",
                '[SM("Design", "CA1024")]',
                "class Sample { }",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual(("CA1024",), report.suppressions[0].rules)

    def test_accepts_aliased_justified_suppression_attribute(self) -> None:
        self.write(
            "AliasGood.cs",
            suppression_source(
                "using SM = System.Diagnostics.CodeAnalysis.SuppressMessageAttribute;",
                '[SM("Design", "CA1024", Justification = "The method preserves the public API.")]',
                "class Sample { }",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual([], report.violations)

    def test_detects_lambda_attribute_lists_after_expression(self) -> None:
        self.write(
            "Lambda.cs",
            suppression_source(
                "using System;",
                'class Sample { Func<int> value = [SuppressMessage("Design", "CA1024")] () => 1; }',
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual(("CA1024",), report.suppressions[0].rules)

    def test_detects_lambda_attribute_lists_after_arrow_and_return(self) -> None:
        self.write(
            "LambdaPositions.cs",
            suppression_source(
                "using System;",
                "class Sample",
                "{",
                '    Func<int> Expr() => [SuppressMessage("Design", "CA1024")] () => 1;',
                "    Func<int> Return()",
                "    {",
                '        return [SuppressMessage("Design", "CA1024")] () => 2;',
                "    }",
                "}",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(2, len(report.violations))

    def test_measures_decoded_escape_length(self) -> None:
        self.write(
            "Escapes.cs",
            suppression_source(
                '[assembly: SuppressMessage("Design", "CA1024", Justification = "\\u0061\\u0062")]',
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))

    def test_accepts_decoded_escape_justification_of_minimum_length(self) -> None:
        self.write(
            "EscapesGood.cs",
            suppression_source(
                '[assembly: SuppressMessage("Design", "CA1024", Justification = '
                '"\\u0061\\u0062\\u0063\\u0064\\u0065\\u0066\\u0067\\u0068\\u0069\\u006a\\u006b\\u006c")]',
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual([], report.violations)

    def test_scans_source_below_a_directory_named_obj(self) -> None:
        nested_root = self.root / "obj"
        source = nested_root / "src"
        source.mkdir(parents=True)
        (source / "Bad.cs").write_text(
            "#pragma warning disable RS0030\n", encoding="utf-8"
        )
        report = MODULE.scan_tree(nested_root)
        self.assertEqual(1, report.scanned_files)
        self.assertEqual(1, len(report.violations))

    def test_ignores_suppression_shapes_in_verbatim_interpolated_strings(self) -> None:
        self.write(
            "VerbatimInterpolation.cs",
            suppression_source(
                'class Sample { string text = $@"value {Format("/*")}"; }',
                "#pragma warning disable RS0030 // Undefined enum values intentionally fall back to ToString().",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual([], report.violations)
        self.assertEqual(1, len(report.suppressions))
        self.assertEqual(("RS0030",), report.suppressions[0].rules)

    def test_ignores_suppression_shapes_in_raw_interpolation_holes(self) -> None:
        self.write(
            "RawInterpolation.cs",
            suppression_source(
                'class Sample { string text = $"{Format("""/*""")}"; }',
                "#pragma warning disable RS0030 // Undefined enum values intentionally fall back to ToString().",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual([], report.violations)
        self.assertEqual(1, len(report.suppressions))
        self.assertEqual(("RS0030",), report.suppressions[0].rules)

    def test_interpolated_raw_hole_comments_do_not_hide_later_suppressions(self) -> None:
        self.write(
            "RawHole.cs",
            suppression_source(
                'class Sample { string text = $""" { /* """ */ 1 } """; }',
                "#pragma warning disable RS0030 // Undefined enum values intentionally fall back to ToString().",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual([], report.violations)
        self.assertEqual(1, len(report.suppressions))
        self.assertEqual(("RS0030",), report.suppressions[0].rules)

    def test_detects_generic_type_parameter_suppressions(self) -> None:
        self.write(
            "GenericParameter.cs",
            suppression_source(
                'class Sample<[SuppressMessage("Design", "CA1024")] T> { }',
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual(("CA1024",), report.suppressions[0].rules)

    def test_detects_global_suppression_aliases_across_files(self) -> None:
        self.write(
            "GlobalUsings.cs",
            suppression_source(
                "global using SM = System.Diagnostics.CodeAnalysis.SuppressMessageAttribute;",
            ),
        )
        self.write(
            "UsesGlobalAlias.cs",
            suppression_source(
                '[SM("Design", "CA1024")]',
                "class Sample { }",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual(("CA1024",), report.suppressions[0].rules)

    def test_accepts_justified_global_suppression_alias(self) -> None:
        self.write(
            "GlobalUsings.cs",
            suppression_source(
                "global using SM = System.Diagnostics.CodeAnalysis.SuppressMessageAttribute;",
            ),
        )
        self.write(
            "UsesGlobalAlias.cs",
            suppression_source(
                '[SM("Design", "CA1024", Justification = "The method preserves the public API.")]',
                "class Sample { }",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual([], report.violations)

    def test_measures_multiline_raw_value_without_indentation(self) -> None:
        self.write(
            "RawIndent.cs",
            suppression_source(
                "[assembly: SuppressMessage(",
                '    "Design",',
                '    "CA1024",',
                '    Justification = """',
                "                                                    a",
                "                                                    b",
                '                                                    """)]',
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))

    def test_detects_suppressions_inside_interpolation_holes(self) -> None:
        self.write(
            "HoleAttribute.cs",
            suppression_source(
                "using System;",
                'class Sample { string text = $"{(Func<int>)([SuppressMessage("Design", "CA1024")] () => 1)}"; }',
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual(("CA1024",), report.suppressions[0].rules)

    def test_accepts_justified_suppressions_inside_interpolation_holes(self) -> None:
        self.write(
            "HoleAttributeGood.cs",
            suppression_source(
                "using System;",
                'class Sample { string text = $"{(Func<int>)([SuppressMessage("Design", "CA1024", Justification = "The lambda preserves the public API.")] () => 1)}"; }',
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual([], report.violations)

    def test_detects_namespace_alias_qualified_suppressions(self) -> None:
        self.write(
            "NamespaceAlias.cs",
            suppression_source(
                "using CA = System.Diagnostics.CodeAnalysis;",
                '[CA::SuppressMessage("Design", "CA1024")]',
                "class Sample { }",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual(("CA1024",), report.suppressions[0].rules)

    def test_accepts_justified_namespace_alias_suppressions(self) -> None:
        self.write(
            "NamespaceAliasGood.cs",
            suppression_source(
                "using CA = System.Diagnostics.CodeAnalysis;",
                '[CA::SuppressMessage("Design", "CA1024", Justification = "The method preserves the public API.")]',
                "class Sample { }",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual([], report.violations)

    def test_global_alias_does_not_leak_across_projects(self) -> None:
        self.write("ProjA/ProjA.csproj", "<Project />\n")
        self.write(
            "ProjA/GlobalUsings.cs",
            suppression_source(
                "global using SM = System.Diagnostics.CodeAnalysis.SuppressMessageAttribute;",
            ),
        )
        self.write("ProjB/ProjB.csproj", "<Project />\n")
        self.write(
            "ProjB/UsesUnrelated.cs",
            suppression_source(
                '[SM("Design", "CA1024")]',
                "class Sample { }",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual([], report.violations)
        self.assertEqual([], report.suppressions)

    def test_global_alias_applies_within_its_project(self) -> None:
        self.write("ProjA/ProjA.csproj", "<Project />\n")
        self.write(
            "ProjA/GlobalUsings.cs",
            suppression_source(
                "global using SM = System.Diagnostics.CodeAnalysis.SuppressMessageAttribute;",
            ),
        )
        self.write(
            "ProjA/UsesAlias.cs",
            suppression_source(
                '[SM("Design", "CA1024")]',
                "class Sample { }",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual(("CA1024",), report.suppressions[0].rules)

    def test_detects_escaped_attribute_names(self) -> None:
        self.write(
            "Escaped.cs",
            suppression_source(
                '[@SuppressMessage("Design", "CA1024")]',
                "class Sample { }",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual(("CA1024",), report.suppressions[0].rules)

    def test_detects_inline_using_aliases(self) -> None:
        self.write(
            "InlineAlias.cs",
            suppression_source(
                'namespace N { using SM = System.Diagnostics.CodeAnalysis.SuppressMessageAttribute; [SM("Design", "CA1024")] class Sample { } }',
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual(("CA1024",), report.suppressions[0].rules)

    def test_accepts_in_position_named_category_before_positional_check_id(self) -> None:
        self.write(
            "InPosition.cs",
            suppression_source(
                '[SuppressMessage(category: "Design", "CA1024", Justification = "The method preserves the public API.")]',
                "class Sample { }",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual([], report.violations)
        self.assertEqual(("CA1024",), report.suppressions[0].rules)

    @unittest.skipUnless(shutil.which("git"), "git is required for staged-mode test")
    def test_staged_mode_audits_only_staged_files(self) -> None:
        subprocess.run(["git", "init", "-q"], cwd=self.root, check=True)
        subprocess.run(
            ["git", "config", "user.email", "tests@example.com"],
            cwd=self.root,
            check=True,
        )
        subprocess.run(
            ["git", "config", "user.name", "NovaSharp Tests"],
            cwd=self.root,
            check=True,
        )
        self.write("Good.cs", "class Sample { }\n")
        self.write("Bad.cs", "#pragma warning disable RS0030\n")
        subprocess.run(
            ["git", "add", "src/Good.cs"], cwd=self.root, check=True
        )
        command = [
            sys.executable,
            str(SCRIPT_PATH),
            "--root",
            str(self.root),
            "--staged",
        ]
        result = subprocess.run(
            command, check=False, capture_output=True, text=True
        )
        self.assertEqual(0, result.returncode, result.stderr)

        subprocess.run(["git", "add", "src/Bad.cs"], cwd=self.root, check=True)
        self.write(
            "Bad.cs",
            "#pragma warning disable RS0030 // Undefined enum values intentionally fall back to ToString().\n",
        )
        result = subprocess.run(
            command, check=False, capture_output=True, text=True
        )
        self.assertEqual(1, result.returncode)
        self.assertIn("src/Bad.cs:1:", result.stderr)

        subprocess.run(["git", "add", "src/Bad.cs"], cwd=self.root, check=True)
        result = subprocess.run(
            command, check=False, capture_output=True, text=True
        )
        self.assertEqual(0, result.returncode, result.stderr)

    def test_detects_namespace_alias_chain_suppressions(self) -> None:
        self.write(
            "NamespaceAliasChain.cs",
            suppression_source(
                "using CA = System.Diagnostics.CodeAnalysis;",
                "using SM = CA.SuppressMessageAttribute;",
                '[SM("Design", "CA1024")]',
                "class Sample { }",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual(("CA1024",), report.suppressions[0].rules)

    def test_ignores_collection_expressions_of_non_attribute_calls(self) -> None:
        self.write(
            "CollectionExpression.cs",
            suppression_source(
                "using System;",
                'class Sample { int[] F() => [SuppressMessage("Design", "CA1024")]; int SuppressMessage(string a, string b) => 1; }',
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual([], report.violations)
        self.assertEqual([], report.suppressions)

    def test_interpolation_format_text_does_not_hide_later_suppressions(self) -> None:
        self.write(
            "FormatText.cs",
            suppression_source(
                'class Sample { string text = $"{42:/*}"; }',
                "#pragma warning disable RS0030",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual(("RS0030",), report.suppressions[0].rules)

    def test_decodes_utf16_source(self) -> None:
        path = self.root / "src" / "Utf16.cs"
        path.parent.mkdir(parents=True)
        path.write_bytes(
            codecs.BOM_UTF16_LE
            + "#pragma warning disable RS0030\n".encode("utf-16-le")
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual(("RS0030",), report.suppressions[0].rules)

    def test_fails_on_undecodable_source(self) -> None:
        path = self.root / "src" / "Invalid.cs"
        path.parent.mkdir(parents=True)
        path.write_bytes(b"\xff\xff#pragma warning disable RS0030\n")
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertIn("could not decode C# source", report.violations[0].message)

    def test_records_unreadable_directories(self) -> None:
        self.write("Good.cs", "class Sample { }\n")

        def failing_walk(root, onerror=None):
            onerror(
                OSError(13, "Permission denied", str(Path(root) / "blocked"))
            )
            return
            yield

        with mock.patch.object(MODULE.os, "walk", failing_walk):
            report = MODULE.scan_tree(self.root)
        self.assertTrue(
            any(
                "could not traverse source directory" in violation.message
                for violation in report.violations
            )
        )

    def test_ignores_inactive_if_false_regions(self) -> None:
        self.write(
            "Inactive.cs",
            suppression_source(
                "#if false",
                '[SuppressMessage("Design", "CA1024")]',
                'var text = "unterminated;',
                "/* unterminated comment",
                "#endif",
                "#pragma warning disable RS0030",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual(("RS0030",), report.suppressions[0].rules)

    def test_ignores_region_directive_text(self) -> None:
        self.write(
            "Region.cs",
            suppression_source(
                "#region Don't remove this",
                "class Sample { }",
                "#endregion",
                "#pragma warning disable RS0030",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual(("RS0030",), report.suppressions[0].rules)

    def test_masks_false_elif_branches(self) -> None:
        self.write(
            "ElifFalse.cs",
            suppression_source(
                "#if false",
                "#elif false",
                "/* intentionally unclosed disabled comment",
                "#endif",
                "#pragma warning disable RS0030",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual(("RS0030",), report.suppressions[0].rules)

    def test_interpolation_alias_qualifier_is_not_format(self) -> None:
        self.write(
            "AliasQualifier.cs",
            suppression_source(
                'class Sample { string text = $"{(global::System.Func<int>)([SuppressMessage("Design", "CA1024")] () => 1)}"; }',
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual(("CA1024",), report.suppressions[0].rules)

    def test_interpolation_named_argument_colon_is_not_format(self) -> None:
        self.write(
            "NamedArgumentHole.cs",
            suppression_source(
                "using System;",
                'class Sample { static string M(string value) => value; string text = $"{M(value: (Func<int>)([SuppressMessage("Design", "CA1024")] () => 1))}"; }',
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual(("CA1024",), report.suppressions[0].rules)

    @unittest.skipUnless(shutil.which("git"), "git is required for staged-mode test")
    def test_staged_mode_ignores_unchanged_committed_source(self) -> None:
        subprocess.run(["git", "init", "-q"], cwd=self.root, check=True)
        subprocess.run(
            ["git", "config", "user.email", "tests@example.com"],
            cwd=self.root,
            check=True,
        )
        subprocess.run(
            ["git", "config", "user.name", "NovaSharp Tests"],
            cwd=self.root,
            check=True,
        )
        self.write("Old.cs", "#pragma warning disable RS0030\n")
        subprocess.run(["git", "add", "src/Old.cs"], cwd=self.root, check=True)
        subprocess.run(
            ["git", "commit", "-q", "-m", "baseline"], cwd=self.root, check=True
        )
        self.write("New.cs", "class Sample { }\n")
        subprocess.run(["git", "add", "src/New.cs"], cwd=self.root, check=True)
        result = subprocess.run(
            [
                sys.executable,
                str(SCRIPT_PATH),
                "--root",
                str(self.root),
                "--staged",
            ],
            check=False,
            capture_output=True,
            text=True,
        )
        self.assertEqual(0, result.returncode, result.stderr)

    def test_masks_inactive_else_of_literal_true(self) -> None:
        self.write(
            "IfTrueElse.cs",
            suppression_source(
                "#if true",
                "class Sample { }",
                "#else",
                "/* intentionally unclosed disabled comment",
                "#endif",
                "#pragma warning disable RS0030",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual(("RS0030",), report.suppressions[0].rules)

    def test_accepts_constant_rule_id_expressions(self) -> None:
        self.write(
            "ConstantRule.cs",
            suppression_source(
                '[SuppressMessage("Design", Rules.RuleId, Justification = "The method preserves the public API.")]',
                "class Sample { }",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual([], report.violations)
        self.assertEqual(("<constant>",), report.suppressions[0].rules)

    def test_rejects_null_and_empty_constant_rule_ids(self) -> None:
        for index, value in enumerate(("null", '""', "string.Empty")):
            self.write(
                f"InvalidRule{index}.cs",
                suppression_source(
                    f'[SuppressMessage("Design", {value}, Justification = "The method preserves the public API.")]',
                    "class Sample { }",
                ),
            )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(3, len(report.violations))

    def test_decodes_unicode_escapes_in_attribute_identifiers(self) -> None:
        self.write(
            "UnicodeIdentifier.cs",
            suppression_source(
                'using \\u0053M = System.Diagnostics.CodeAnalysis.SuppressMessageAttribute;',
                '[\\u0053M("Design", "CA1024")]',
                "class Sample { }",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual(("CA1024",), report.suppressions[0].rules)

    def test_recognizes_cr_only_line_endings(self) -> None:
        path = self.root / "src" / "CrOnly.cs"
        path.parent.mkdir(parents=True)
        path.write_bytes(b"class Sample\r{\r#pragma warning disable RS0030\r}\r")
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual(3, report.violations[0].suppression.line)

    def test_detects_escaped_alias_targets(self) -> None:
        self.write(
            "EscapedAliasTarget.cs",
            suppression_source(
                "using SM = System.Diagnostics.CodeAnalysis.Suppress\\u004dessageAttribute;",
                '[SM("Design", "CA1024")]',
                "class Sample { }",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual(("CA1024",), report.suppressions[0].rules)

    def test_unknown_branch_comment_does_not_hide_active_pragma(self) -> None:
        self.write(
            "UnknownBranch.cs",
            suppression_source(
                "#if WINDOWS",
                "/* unclosed inactive comment",
                "#else",
                "#pragma warning disable RS0030",
                "#endif",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual(("RS0030",), report.suppressions[0].rules)

    def test_rejects_empty_constant_rule_values(self) -> None:
        self.write(
            "EmptyConstant.cs",
            suppression_source(
                'const string Rule = "";',
                '[SuppressMessage("Design", Rule, Justification = "The method preserves the public API.")]',
                "class Sample { }",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))

    def test_resolves_nonempty_constant_rule_values(self) -> None:
        self.write(
            "ResolvedConstant.cs",
            suppression_source(
                'const string Rule = "CA1024";',
                '[SuppressMessage("Design", Rule, Justification = "The method preserves the public API.")]',
                "class Sample { }",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual([], report.violations)
        self.assertEqual(("CA1024",), report.suppressions[0].rules)

    def test_rejects_unjustified_pragma(self) -> None:
        self.write(
            "Missing.cs",
            suppression_source(
                "class Sample",
                "{",
                "#pragma warning disable RS0030",
                "}",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        violation = report.violations[0]
        self.assertEqual("src/Missing.cs", violation.suppression.path)
        self.assertEqual(3, violation.suppression.line)
        self.assertIn("RS0030", violation.message)
        self.assertIn("trailing // justification", violation.message)

    def test_rejects_pragma_without_rule_ids(self) -> None:
        self.write(
            "NoIds.cs",
            suppression_source(
                "#pragma warning disable // Suppressing everything is not allowed.",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertIn("must name the warning", report.violations[0].message)

    def test_rejects_short_justification(self) -> None:
        self.write(
            "Short.cs",
            suppression_source("#pragma warning disable RS0030 // because"),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertIn(repr("because"), report.violations[0].message)

    def test_rejects_attribute_without_justification(self) -> None:
        self.write(
            "Attribute.cs",
            suppression_source(
                '[SuppressMessage("Design", "CA1024:Use properties where appropriate")]',
                "class Sample { }",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertIn("[SuppressMessage(CA1024)]", report.violations[0].message)

    def test_rejects_attribute_without_rule_id(self) -> None:
        self.write(
            "NoCheckId.cs",
            suppression_source(
                '[SuppressMessage("Design", Justification = "A long enough reason exists.")]',
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertIn("CheckId", report.violations[0].message)

    def test_rejects_non_literal_justification(self) -> None:
        self.write(
            "NonLiteral.cs",
            suppression_source(
                '[SuppressMessage("Design", "CA1024", Justification = nameof(NonLiteral))]',
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertIn("literal Justification", report.violations[0].message)

    def test_ignores_suppression_shapes_in_comments_and_literals(self) -> None:
        self.write(
            "Ignored.cs",
            suppression_source(
                "// #pragma warning disable RS0030",
                "/* [SuppressMessage(\"Design\", \"CA1024\")] */",
                'class Sample { string text = "#pragma warning disable RS0030"; }',
                'class Other { string raw = """',
                "[SuppressMessage(\"Design\", \"CA1024\")]",
                '"""; }',
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual([], report.violations)
        self.assertEqual([], report.suppressions)

    def test_detects_suppressions_in_combined_attribute_lists(self) -> None:
        self.write(
            "Combined.cs",
            suppression_source(
                '[Obsolete, SuppressMessage("Design", "CA1024:Use properties where appropriate")]',
                "class Sample { }",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual("attribute", report.suppressions[0].kind)
        self.assertEqual(("CA1024",), report.suppressions[0].rules)

    def test_detects_multiline_attribute_lists(self) -> None:
        self.write(
            "Multiline.cs",
            suppression_source(
                "[",
                '    SuppressMessage("Design", "CA1024:Use properties where appropriate")',
                "]",
                "class Sample { }",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual("attribute", report.suppressions[0].kind)

    def test_detects_parameter_attribute_suppressions(self) -> None:
        self.write(
            "Parameter.cs",
            suppression_source(
                "class Sample",
                "{",
                "    void M([SuppressMessage(\"Design\", \"CA1024\")] int value) { }",
                "}",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertEqual(("CA1024",), report.suppressions[0].rules)

    def test_accepts_block_comment_justification_with_url(self) -> None:
        self.write(
            "Block.cs",
            suppression_source(
                "#pragma warning disable RS0030 /* See https://example.com/rules/rs0030 for the rationale. */",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual([], report.violations)
        self.assertIn(
            "https://example.com/rules/rs0030",
            report.suppressions[0].justification,
        )

    def test_ignores_suppression_shapes_in_interpolated_verbatim_strings(self) -> None:
        self.write(
            "Verbatim.cs",
            suppression_source(
                'class Sample { string text = @$"a ""#pragma warning disable RS0030"" b"; }',
                'class Other { string raw = $"""',
                '[SuppressMessage("Design", "CA1024")]',
                '"""; }',
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual([], report.violations)
        self.assertEqual([], report.suppressions)

    def test_interpolation_holes_do_not_hide_later_suppressions(self) -> None:
        self.write(
            "Interpolation.cs",
            suppression_source(
                'class Sample { string text = $"value {Format("/*", 1)}"; }',
                "#pragma warning disable RS0030 // Undefined enum values intentionally fall back to ToString().",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual([], report.violations)
        self.assertEqual(1, len(report.suppressions))
        self.assertEqual(("RS0030",), report.suppressions[0].rules)

    def test_ignores_suppression_shapes_inside_interpolation_holes(self) -> None:
        self.write(
            "InterpolationDecoy.cs",
            suppression_source(
                'class Sample { string text = $"{Format("[SuppressMessage(\\"Design\\", \\"CA1024\\")]")}"; }',
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual([], report.violations)
        self.assertEqual([], report.suppressions)

    def test_ignores_pragma_restore(self) -> None:
        self.write(
            "Restore.cs",
            suppression_source(
                "#pragma warning restore RS0030",
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual([], report.suppressions)

    def test_counts_each_rule_in_multi_id_pragma(self) -> None:
        self.write(
            "Multi.cs",
            suppression_source(
                "#pragma warning disable CA1000, RS0030 // Both rules are required by this shim.",
                '[SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "The array is shared by design.")]',
            ),
        )
        report = MODULE.scan_tree(self.root)
        self.assertEqual([], report.violations)
        self.assertEqual(
            {"CA1000": 1, "CA1819": 1, "RS0030": 1}, report.rule_counts()
        )

    def test_skips_build_output_directories(self) -> None:
        self.write("obj/Generated.cs", "#pragma warning disable RS0030\n")
        self.write("bin/Generated.cs", "#pragma warning disable RS0030\n")
        self.write("Real.cs", "class Sample { }\n")
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, report.scanned_files)
        self.assertEqual([], report.suppressions)

    def test_missing_source_directory_fails(self) -> None:
        report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertIn("source directory is missing", report.violations[0].message)

    def test_unreadable_source_fails(self) -> None:
        self.write("Unreadable.cs", "class Sample { }\n")
        with mock.patch.object(
            MODULE, "_read_source", side_effect=OSError("permission denied")
        ):
            report = MODULE.scan_tree(self.root)
        self.assertEqual(1, len(report.violations))
        self.assertIn("could not read C# source", report.violations[0].message)
        self.assertEqual("src/Unreadable.cs", report.violations[0].suppression.path)

    def test_json_report_lists_rule_counts_and_violations(self) -> None:
        self.write(
            "Report.cs",
            suppression_source(
                "#pragma warning disable RS0030 // Enum names intentionally fall back to ToString().",
                "#pragma warning disable CA1000",
            ),
        )
        result = subprocess.run(
            [sys.executable, str(SCRIPT_PATH), "--root", str(self.root), "--json"],
            check=False,
            capture_output=True,
            text=True,
            env={**os.environ, "GITHUB_ACTIONS": "true"},
        )
        self.assertEqual(1, result.returncode)
        report = json.loads(result.stdout)
        self.assertNotIn("::error", result.stdout)
        self.assertIn("src/Report.cs:2:", result.stderr)
        self.assertEqual(MODULE.SCHEMA_VERSION, report["schemaVersion"])
        self.assertEqual(1, report["scannedFiles"])
        self.assertEqual(2, report["suppressionCount"])
        self.assertEqual({"CA1000": 1, "RS0030": 1}, report["ruleCounts"])
        self.assertEqual(1, len(report["violations"]))
        self.assertEqual("src/Report.cs", report["violations"][0]["path"])

    def test_cli_passes_a_justified_tree(self) -> None:
        self.write(
            "Good.cs",
            suppression_source(
                "#pragma warning disable RS0030 // Enum names intentionally fall back to ToString().",
            ),
        )
        result = subprocess.run(
            [sys.executable, str(SCRIPT_PATH), "--root", str(self.root)],
            check=False,
            capture_output=True,
            text=True,
        )
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertIn("found 1 suppressions", result.stdout)

    def test_repository_tree_has_no_unjustified_suppressions(self) -> None:
        report = MODULE.scan_tree(MODULE.REPO_ROOT)
        self.assertEqual([], report.violations)


if __name__ == "__main__":
    unittest.main()
