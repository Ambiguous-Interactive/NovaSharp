#!/usr/bin/env python3
"""Require every C# suppression to name its rule and explain why it is correct.

Scans repository source for ``#pragma warning disable`` directives and
``[SuppressMessage]`` attributes. A suppression is valid only when it names the
suppressed analyzer or compiler rule and carries a justification of at least
``MIN_JUSTIFICATION_LENGTH`` characters:

* a pragma justification is a same-line ``//`` or ``/* */`` comment;
* an attribute justification is a literal ``Justification`` argument.

The audit exists because a suppression is the one place where a rule's failure
is deliberately ignored; an unexplained suppression silently weakens every
future build. See ``docs/quality/analyzer-policy.md``.
"""

from __future__ import annotations

import argparse
import json
import os
import re
import subprocess
import sys
from dataclasses import dataclass, field
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[2]
SOURCE_DIRECTORY = "src"
SKIPPED_DIRECTORY_NAMES = {"bin", "obj"}
MIN_JUSTIFICATION_LENGTH = 12
SCHEMA_VERSION = 1

PRAGMA_PATTERN = re.compile(
    r"^[ \t]*#[ \t]*pragma[ \t]+warning[ \t]+disable[ \t]*(?P<ids>[^\r\n]*)",
    re.MULTILINE,
)
ATTRIBUTE_SECTION_PATTERN = re.compile(
    r"\s*(?:(?:assembly|module|return|field|method|param|property|type|event)"
    r"\s*:\s*)?"
    r"(?P<name>\w+(?:(?:::|\.)\w+)*)\s*\("
)
USING_ALIAS_PATTERN = re.compile(
    r"^[ \t]*(?:global\s+)?using\s+(?P<alias>\w+)\s*=\s*(?:global::)?"
    r"(?:System\.)?Diagnostics\.CodeAnalysis\.SuppressMessage(?:Attribute)?\s*;",
    re.MULTILINE,
)
GLOBAL_USING_ALIAS_PATTERN = re.compile(
    r"^[ \t]*global\s+using\s+(?P<alias>\w+)\s*=\s*(?:global::)?"
    r"(?:System\.)?Diagnostics\.CodeAnalysis\.SuppressMessage(?:Attribute)?\s*;",
    re.MULTILINE,
)
SUPPRESSION_ATTRIBUTE_NAMES = frozenset(
    {"SuppressMessage", "SuppressMessageAttribute"}
)
ATTRIBUTE_LIST_START_PREDECESSORS = "{};](,=:?><"
ATTRIBUTE_LIST_START_KEYWORDS = frozenset({"return", "throw", "yield", "case", "else"})
BYTE_ORDER_MARK = "\ufeff"


def is_ci() -> bool:
    return os.environ.get("GITHUB_ACTIONS") == "true" or os.environ.get("CI") == "true"


def emit_error(file_path: str, line_number: int, message: str) -> None:
    if is_ci():
        print(f"::error file={file_path},line={line_number}::{message}")
    print(f"{file_path}:{line_number}: {message}", file=sys.stderr)


@dataclass(frozen=True)
class Suppression:
    """One suppression found in source."""

    path: str
    line: int
    kind: str
    rules: tuple[str, ...]
    justification: str | None


@dataclass(frozen=True)
class Violation:
    """One suppression that breaks the policy."""

    suppression: Suppression
    message: str


@dataclass
class Report:
    """Aggregate audit result."""

    scanned_files: int = 0
    suppressions: list[Suppression] = field(default_factory=list)
    violations: list[Violation] = field(default_factory=list)

    def rule_counts(self) -> dict[str, int]:
        counts: dict[str, int] = {}
        for suppression in self.suppressions:
            for rule in suppression.rules:
                counts[rule] = counts.get(rule, 0) + 1
        return dict(sorted(counts.items()))

    def to_json(self) -> dict:
        return {
            "schemaVersion": SCHEMA_VERSION,
            "scannedFiles": self.scanned_files,
            "suppressionCount": len(self.suppressions),
            "ruleCounts": self.rule_counts(),
            "violations": [
                {
                    "path": violation.suppression.path,
                    "line": violation.suppression.line,
                    "kind": violation.suppression.kind,
                    "rules": list(violation.suppression.rules),
                    "message": violation.message,
                }
                for violation in self.violations
            ],
        }


def _blank(buffer: list[str], start: int, end: int) -> None:
    for index in range(start, end):
        if buffer[index] not in "\r\n":
            buffer[index] = " "


def _copy_masked_code(
    text: str, buffer: list[str], start: int, end: int
) -> None:
    """Mask a code region while leaving its non-literal syntax visible."""
    if end <= start:
        return
    buffer[start:end] = list(mask_non_code(text[start:end]))


def _mask_string(
    text: str, buffer: list[str], start: int, verbatim: bool, interpolated: bool
) -> int:
    """Mask a regular, verbatim, or interpolated string whose quote is at ``start``.

    Literal text is blanked. Interpolation holes are masked as code so nested
    strings and comments cannot terminate the outer literal, while suppressions
    on expressions inside the hole stay visible to the attribute scanner.
    """
    index = start + 1
    literal_start = index
    while index < len(text):
        character = text[index]
        if character == "\\" and not verbatim:
            index += 2
            continue
        if character == '"':
            if verbatim and index + 1 < len(text) and text[index + 1] == '"':
                index += 2
                continue
            _blank(buffer, literal_start, index + 1)
            buffer[start] = '"'
            buffer[index] = '"'
            return index + 1
        if interpolated and character == "{":
            if index + 1 < len(text) and text[index + 1] == "{":
                index += 2
                continue
            _blank(buffer, literal_start, index)
            hole_start = index + 1
            hole_end = _skip_interpolation_hole(text, buffer, hole_start, 1)
            _copy_masked_code(text, buffer, hole_start, hole_end - 1)
            literal_start = hole_end
            index = hole_end
            continue
        if interpolated and character == "}":
            if index + 1 < len(text) and text[index + 1] == "}":
                index += 2
                continue
        index += 1

    _blank(buffer, literal_start, len(text))
    buffer[start] = '"'
    return len(text)


def _skip_interpolation_hole(
    text: str, buffer: list[str], index: int, close_count: int
) -> int:
    """Return the index after a raw-string interpolation hole closes."""
    depth = 0
    while index < len(text):
        character = text[index]
        if character == '"':
            if text.startswith('"""', index):
                index = _mask_raw_string(text, buffer, index, 0)
            else:
                index = _mask_string(
                    text, buffer, index, verbatim=False, interpolated=False
                )
            continue
        if character in "$@":
            run_end = index
            while run_end < len(text) and text[run_end] in "$@":
                run_end += 1
            if run_end < len(text) and text[run_end] == '"':
                prefix = text[index:run_end]
                if text.startswith('"""', run_end):
                    index = _mask_raw_string(
                        text, buffer, run_end, prefix.count("$")
                    )
                else:
                    index = _mask_string(
                        text,
                        buffer,
                        run_end,
                        verbatim="@" in prefix,
                        interpolated="$" in prefix,
                    )
                continue
            index = run_end
            continue
        if character == "'":
            index = _mask_character(text, buffer, index)
            continue
        if character == "/" and index + 1 < len(text) and text[index + 1] == "/":
            end = text.find("\n", index)
            end = len(text) if end < 0 else end
            _blank(buffer, index, end)
            index = end
            continue
        if character == "/" and index + 1 < len(text) and text[index + 1] == "*":
            end = text.find("*/", index + 2)
            end = len(text) if end < 0 else end + 2
            _blank(buffer, index, end)
            index = end
            continue
        if character == "{":
            depth += 1
        elif character == "}":
            if depth == 0 and text.startswith("}" * close_count, index):
                return index + close_count
            if depth > 0:
                depth -= 1
        index += 1
    return index


def _mask_raw_string(
    text: str, buffer: list[str], start: int, dollar_count: int
) -> int:
    quote_count = 0
    while start + quote_count < len(text) and text[start + quote_count] == '"':
        quote_count += 1
    delimiter = '"' * quote_count
    if dollar_count == 0:
        closing = text.find(delimiter, start + quote_count)
        end = len(text) if closing < 0 else closing + quote_count
        _blank(buffer, start, end)
        for offset in range(quote_count):
            buffer[start + offset] = '"'
        if closing >= 0:
            for offset in range(quote_count):
                buffer[end - quote_count + offset] = '"'
        return end

    index = start + quote_count
    literal_start = index
    while index < len(text):
        if text.startswith(delimiter, index):
            end = index + quote_count
            _blank(buffer, literal_start, end)
            for offset in range(quote_count):
                buffer[start + offset] = '"'
                buffer[end - quote_count + offset] = '"'
            return end
        if text.startswith("{" * dollar_count, index):
            _blank(buffer, literal_start, index)
            hole_start = index + dollar_count
            hole_end = _skip_interpolation_hole(
                text, buffer, hole_start, dollar_count
            )
            _copy_masked_code(text, buffer, hole_start, hole_end - dollar_count)
            literal_start = hole_end
            index = hole_end
            continue
        index += 1

    _blank(buffer, literal_start, len(text))
    for offset in range(quote_count):
        buffer[start + offset] = '"'
    return len(text)


def _mask_character(text: str, buffer: list[str], start: int) -> int:
    index = start + 1
    while index < len(text):
        if text[index] == "\\":
            index += 2
            continue
        if text[index] == "'":
            index += 1
            break
        index += 1
    _blank(buffer, start, min(index, len(text)))
    return index


def mask_non_code(text: str) -> str:
    """Return ``text`` with comments and literals replaced by spaces.

    Length and line breaks are preserved so offsets and line numbers stay valid.
    """
    buffer = list(text)
    index = 0
    while index < len(text):
        character = text[index]
        if character == "/" and index + 1 < len(text) and text[index + 1] == "/":
            end = text.find("\n", index)
            end = len(text) if end < 0 else end
            _blank(buffer, index, end)
            index = end
            continue
        if character == "/" and index + 1 < len(text) and text[index + 1] == "*":
            end = text.find("*/", index + 2)
            end = len(text) if end < 0 else end + 2
            _blank(buffer, index, end)
            index = end
            continue
        if character == '"':
            if text.startswith('"""', index):
                index = _mask_raw_string(text, buffer, index, 0)
            else:
                index = _mask_string(
                    text, buffer, index, verbatim=False, interpolated=False
                )
            continue
        if character in "$@":
            run_end = index
            while run_end < len(text) and text[run_end] in "$@":
                run_end += 1
            if run_end < len(text) and text[run_end] == '"':
                prefix = text[index:run_end]
                if text.startswith('"""', run_end):
                    index = _mask_raw_string(
                        text, buffer, run_end, prefix.count("$")
                    )
                else:
                    index = _mask_string(
                        text,
                        buffer,
                        run_end,
                        verbatim="@" in prefix,
                        interpolated="$" in prefix,
                    )
                continue
            index = run_end
            continue
        if character == "'":
            index = _mask_character(text, buffer, index)
            continue
        index += 1
    return "".join(buffer)


def _matching_parenthesis(masked: str, open_index: int) -> int:
    depth = 0
    for index in range(open_index, len(masked)):
        if masked[index] == "(":
            depth += 1
        elif masked[index] == ")":
            depth -= 1
            if depth == 0:
                return index
    return -1


def _split_arguments(masked: str, original: str) -> list[tuple[str, str]]:
    arguments: list[tuple[str, str]] = []
    masked_argument: list[str] = []
    original_argument: list[str] = []
    depth = 0
    for index, character in enumerate(masked):
        if character in "([{":
            depth += 1
        elif character in ")]}":
            depth -= 1
        if character == "," and depth == 0:
            arguments.append(("".join(masked_argument), "".join(original_argument)))
            masked_argument = []
            original_argument = []
            continue
        masked_argument.append(character)
        original_argument.append(original[index])
    arguments.append(("".join(masked_argument), "".join(original_argument)))
    return arguments


_ESCAPE_CHARACTERS = {
    "'": "'",
    '"': '"',
    "\\": "\\",
    "0": "\0",
    "a": "\a",
    "b": "\b",
    "f": "\f",
    "n": "\n",
    "r": "\r",
    "t": "\t",
    "v": "\v",
}


def _decode_regular_string(value: str) -> str:
    """Decode C# regular-string escapes so length checks use the literal value."""
    result: list[str] = []
    index = 0
    while index < len(value):
        character = value[index]
        if character != "\\":
            result.append(character)
            index += 1
            continue
        if index + 1 >= len(value):
            result.append("\\")
            break
        escape = value[index + 1]
        if escape in _ESCAPE_CHARACTERS:
            result.append(_ESCAPE_CHARACTERS[escape])
            index += 2
            continue
        if escape in "uU":
            length = 4 if escape == "u" else 8
            digits = value[index + 2 : index + 2 + length]
            if len(digits) == length and all(
                digit in "0123456789abcdefABCDEF" for digit in digits
            ):
                code_point = int(digits, 16)
                if code_point <= 0x10FFFF:
                    result.append(chr(code_point))
                    index += 2 + length
                    continue
        if escape == "x":
            match = re.match(r"[0-9a-fA-F]{1,4}", value[index + 2 :])
            if match is not None:
                result.append(chr(int(match.group(0), 16)))
                index += 2 + len(match.group(0))
                continue
        result.append(escape)
        index += 2
    return "".join(result)


def _decode_raw_string(content: str) -> str:
    """Remove C# multiline raw-string indentation before measuring its value."""
    if "\n" not in content and "\r" not in content:
        return content
    lines = content.replace("\r\n", "\n").replace("\r", "\n").split("\n")
    if lines and lines[0] == "":
        lines = lines[1:]
    closing_indent = ""
    if lines and lines[-1].strip() == "":
        closing_indent = lines[-1]
        lines = lines[:-1]
    decoded: list[str] = []
    for line in lines:
        if closing_indent and line.startswith(closing_indent):
            decoded.append(line[len(closing_indent) :])
        else:
            decoded.append(line)
    return "\n".join(decoded)


def _string_expression(masked: str, original: str) -> str | None:
    """Read a string literal, or a ``+`` concatenation of literals."""
    parts: list[str] = []
    index = 0
    while True:
        while index < len(masked) and masked[index].isspace():
            index += 1
        prefix_start = index
        while index < len(masked) and masked[index] in "@$":
            index += 1
        prefix = masked[prefix_start:index]
        if index >= len(masked) or masked[index] != '"':
            return None
        if "$" in prefix:
            return None
        quote_count = 0
        while index + quote_count < len(masked) and masked[index + quote_count] == '"':
            quote_count += 1
        if quote_count >= 3:
            delimiter = '"' * quote_count
            closing = masked.find(delimiter, index + quote_count)
            if closing < 0:
                return None
            parts.append(
                _decode_raw_string(original[index + quote_count : closing])
            )
            index = closing + quote_count
        else:
            closing = masked.find('"', index + 1)
            if closing < 0:
                return None
            content = original[index + 1 : closing]
            parts.append(
                content.replace('""', '"') if "@" in prefix else _decode_regular_string(content)
            )
            index = closing + 1
        while index < len(masked) and masked[index].isspace():
            index += 1
        if index < len(masked) and masked[index] == "+":
            index += 1
            continue
        break
    if masked[index:].strip():
        return None
    return "".join(parts)


def _line_number(text: str, offset: int) -> int:
    return text.count("\n", 0, offset) + 1


def _pragma_justification(line: str) -> str | None:
    line_comment = line.find("//")
    block_comment = line.find("/*")
    if block_comment >= 0 and (line_comment < 0 or block_comment < line_comment):
        end = line.find("*/", block_comment + 2)
        if end >= 0:
            return line[block_comment + 2 : end].strip()
        return None
    if line_comment >= 0:
        return line[line_comment + 2 :].strip()
    return None


def _scan_pragmas(path: str, original: str, masked: str) -> list[Suppression]:
    suppressions: list[Suppression] = []
    for match in PRAGMA_PATTERN.finditer(masked):
        line_start = original.rfind("\n", 0, match.start()) + 1
        line_end = original.find("\n", match.end())
        line_end = len(original) if line_end < 0 else line_end
        ids = re.split(r"[\s,]+", match.group("ids").strip())
        rules = tuple(identifier for identifier in ids if identifier)
        justification = _pragma_justification(original[line_start:line_end])
        suppressions.append(
            Suppression(
                path=path,
                line=_line_number(original, match.start()),
                kind="pragma",
                rules=rules,
                justification=justification,
            )
        )
    return suppressions


def _attribute_rules(
    masked_body: str, original_body: str
) -> tuple[tuple[str, ...], str | None]:
    rules: list[str] = []
    justification: str | None = None
    arguments = _split_arguments(masked_body, original_body)
    positional_index = 0
    for masked_argument, original_argument in arguments:
        stripped = masked_argument.strip()
        if not stripped:
            continue
        if "=" in stripped:
            equals = masked_argument.find("=")
            name = masked_argument[:equals].strip()
            value_masked = masked_argument[equals + 1 :]
            value_original = original_argument[equals + 1 :]
            if name == "CheckId":
                check_id = _string_expression(value_masked, value_original)
                if check_id:
                    rules = [check_id.split(":", 1)[0].strip()]
            elif name == "Justification":
                justification = _string_expression(value_masked, value_original)
            continue
        colon = masked_argument.find(":")
        if colon > 0 and re.fullmatch(r"\w+", masked_argument[:colon].strip()):
            name = masked_argument[:colon].strip()
            value_masked = masked_argument[colon + 1 :]
            value_original = original_argument[colon + 1 :]
            if name.lower() == "checkid":
                check_id = _string_expression(value_masked, value_original)
                if check_id:
                    rules = [check_id.split(":", 1)[0].strip()]
            elif name.lower() == "justification":
                justification = _string_expression(value_masked, value_original)
            continue
        if positional_index == 1:
            check_id = _string_expression(masked_argument, original_argument)
            if check_id:
                rules = [check_id.split(":", 1)[0].strip()]
        positional_index += 1
    return tuple(rule for rule in rules if rule), justification


def _matching_bracket(masked: str, open_index: int) -> int:
    depth = 0
    for index in range(open_index, len(masked)):
        if masked[index] == "[":
            depth += 1
        elif masked[index] == "]":
            depth -= 1
            if depth == 0:
                return index
    return -1


def _top_level_ranges(masked: str, start: int, end: int) -> list[tuple[int, int]]:
    ranges: list[tuple[int, int]] = []
    section_start = start
    depth = 0
    for index in range(start, end):
        character = masked[index]
        if character in "([{":
            depth += 1
        elif character in ")]}":
            depth -= 1
        elif character == "," and depth == 0:
            ranges.append((section_start, index))
            section_start = index + 1
    ranges.append((section_start, end))
    return ranges


def _attribute_list_starts(masked: str) -> list[int]:
    starts: list[int] = []
    for index, character in enumerate(masked):
        if character != "[":
            continue
        line_start = masked.rfind("\n", 0, index) + 1
        prefix = masked[line_start:index].lstrip(BYTE_ORDER_MARK)
        if not prefix.strip():
            starts.append(index)
            continue
        previous = len(prefix.rstrip()) - 1
        if previous >= 0 and prefix[previous] in ATTRIBUTE_LIST_START_PREDECESSORS:
            starts.append(index)
            continue
        keyword = re.search(r"(\w+)\s*$", prefix)
        if keyword is not None and keyword.group(1) in ATTRIBUTE_LIST_START_KEYWORDS:
            starts.append(index)
    return starts


def _suppression_attribute_names(masked: str) -> frozenset[str]:
    aliases = {
        match.group("alias") for match in USING_ALIAS_PATTERN.finditer(masked)
    }
    return SUPPRESSION_ATTRIBUTE_NAMES | aliases


def _global_suppression_aliases(masked: str) -> set[str]:
    return {
        match.group("alias")
        for match in GLOBAL_USING_ALIAS_PATTERN.finditer(masked)
    }


def _scan_attributes(
    path: str, original: str, masked: str, names: frozenset[str]
) -> list[Suppression]:
    suppressions: list[Suppression] = []
    for list_start in _attribute_list_starts(masked):
        list_end = _matching_bracket(masked, list_start)
        if list_end < 0:
            continue
        for section_start, section_end in _top_level_ranges(
            masked, list_start + 1, list_end
        ):
            match = ATTRIBUTE_SECTION_PATTERN.match(
                masked, section_start, section_end
            )
            if match is None:
                continue
            name = re.split(r"::|\.", match.group("name"))[-1]
            if name not in names:
                continue
            opening = match.end() - 1
            closing = _matching_parenthesis(masked, opening)
            if closing < 0:
                suppressions.append(
                    Suppression(
                        path=path,
                        line=_line_number(original, match.start("name")),
                        kind="attribute",
                        rules=(),
                        justification=None,
                    )
                )
                continue
            rules, justification = _attribute_rules(
                masked[opening + 1 : closing], original[opening + 1 : closing]
            )
            suppressions.append(
                Suppression(
                    path=path,
                    line=_line_number(original, match.start("name")),
                    kind="attribute",
                    rules=rules,
                    justification=justification,
                )
            )
    return suppressions


def _validate(suppression: Suppression) -> Violation | None:
    if not suppression.rules:
        if suppression.kind == "pragma":
            message = (
                "#pragma warning disable must name the warning or analyzer rule "
                "IDs it suppresses."
            )
        else:
            message = (
                "[SuppressMessage] must name the analyzer rule ID in its CheckId "
                "argument."
            )
        return Violation(suppression, message)

    rules = ", ".join(suppression.rules)
    justification = (suppression.justification or "").strip()
    if len(justification) < MIN_JUSTIFICATION_LENGTH:
        if suppression.kind == "pragma":
            message = (
                f"#pragma warning disable {rules} needs a trailing // justification "
                f"comment of at least {MIN_JUSTIFICATION_LENGTH} characters."
            )
        else:
            message = (
                f"[SuppressMessage({rules})] needs a literal Justification argument "
                f"of at least {MIN_JUSTIFICATION_LENGTH} characters."
            )
        if justification:
            message += f" Found: {justification!r}."
        return Violation(suppression, message)
    return None


def scan_tree(root: Path, restrict_paths: set[str] | None = None) -> Report:
    report = Report()
    source_root = root / SOURCE_DIRECTORY
    if not source_root.is_dir():
        report.violations.append(
            Violation(
                Suppression(
                    path=source_root.as_posix(),
                    line=1,
                    kind="scan",
                    rules=(),
                    justification=None,
                ),
                f"source directory is missing: {source_root}",
            )
        )
        return report
    if restrict_paths is not None and not restrict_paths:
        return report

    cached_files: list[tuple[str, str, str, Path]] = []
    project_cache: dict[Path, Path] = {}
    global_names_by_project: dict[Path, set[str]] = {}

    def compilation_root(directory: Path) -> Path:
        cached = project_cache.get(directory)
        if cached is not None:
            return cached
        current = directory
        while True:
            if next(current.glob("*.csproj"), None) is not None:
                project_cache[directory] = current
                return current
            if current == source_root:
                break
            current = current.parent
        project_cache[directory] = source_root
        return source_root

    for candidate in sorted(source_root.rglob("*.cs")):
        relative_to_source = candidate.relative_to(source_root)
        if any(part in SKIPPED_DIRECTORY_NAMES for part in relative_to_source.parts):
            continue
        relative = candidate.relative_to(root).as_posix()
        audited = restrict_paths is None or relative in restrict_paths
        if audited:
            report.scanned_files += 1
        try:
            text = candidate.read_text(encoding="utf-8", errors="replace")
        except OSError as error:
            if audited:
                report.violations.append(
                    Violation(
                        Suppression(relative, 1, "scan", (), None),
                        f"could not read C# source: {error}",
                    )
                )
            continue
        if text.startswith(BYTE_ORDER_MARK):
            text = " " + text[1:]

        masked = mask_non_code(text)
        project = compilation_root(candidate.parent)
        global_names_by_project.setdefault(project, set()).update(
            _global_suppression_aliases(masked)
        )
        if audited:
            cached_files.append((relative, text, masked, project))

    for relative, text, masked, project in cached_files:
        project_names = global_names_by_project.get(project, set())
        attribute_names = _suppression_attribute_names(masked) | project_names
        suppressions = _scan_pragmas(relative, text, masked)
        suppressions.extend(
            _scan_attributes(relative, text, masked, attribute_names)
        )
        report.suppressions.extend(suppressions)
        for suppression in suppressions:
            violation = _validate(suppression)
            if violation is not None:
                report.violations.append(violation)
    return report


def _staged_cs_paths(root: Path) -> set[str] | None:
    try:
        result = subprocess.run(
            [
                "git",
                "diff",
                "--cached",
                "--name-only",
                "--diff-filter=ACM",
                "--",
                "src/*.cs",
            ],
            cwd=root,
            check=False,
            capture_output=True,
            text=True,
        )
    except OSError as error:
        print(f"error: could not inspect the Git index: {error}", file=sys.stderr)
        return None
    if result.returncode != 0:
        print(
            f"error: git diff --cached failed: {result.stderr.strip()}",
            file=sys.stderr,
        )
        return None
    return {
        Path(line).as_posix() for line in result.stdout.splitlines() if line.strip()
    }


def _print_human_report(report: Report) -> None:
    print(
        f"Scanned {report.scanned_files} C# files; "
        f"found {len(report.suppressions)} suppressions."
    )
    rule_counts = report.rule_counts()
    if rule_counts:
        print("Suppressions by rule:")
        width = max(len(rule) for rule in rule_counts)
        for rule, count in rule_counts.items():
            print(f"  {rule:<{width}}  {count}")


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--root",
        type=Path,
        default=REPO_ROOT,
        help="Repository root containing the src/ directory (default: repository root).",
    )
    parser.add_argument(
        "--json",
        action="store_true",
        help="Print the machine-readable report instead of the human summary.",
    )
    parser.add_argument(
        "--staged",
        action="store_true",
        help="Audit only C# files staged in Git; global aliases are still read from the tree.",
    )
    arguments = parser.parse_args(argv)

    restrict_paths: set[str] | None = None
    if arguments.staged:
        restrict_paths = _staged_cs_paths(arguments.root.resolve())
        if restrict_paths is None:
            return 2

    report = scan_tree(arguments.root.resolve(), restrict_paths)
    if arguments.json:
        print(json.dumps(report.to_json(), indent=2))
    else:
        _print_human_report(report)

    if not report.violations:
        return 0

    for violation in report.violations:
        if arguments.json:
            print(
                f"{violation.suppression.path}:{violation.suppression.line}: "
                f"{violation.message}",
                file=sys.stderr,
            )
        else:
            emit_error(
                violation.suppression.path,
                violation.suppression.line,
                violation.message,
            )
    print(
        "Every suppression must name its rule and explain why the code is correct. "
        "See docs/quality/analyzer-policy.md.",
        file=sys.stderr,
    )
    return 1


if __name__ == "__main__":
    raise SystemExit(main())
