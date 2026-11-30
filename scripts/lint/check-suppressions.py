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
import tempfile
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
IDENTIFIER_PATTERN = r"(?:\w|\\u[0-9A-Fa-f]{4}|\\U[0-9A-Fa-f]{8})+"
ATTRIBUTE_SECTION_PATTERN = re.compile(
    r"\s*(?:(?:assembly|module|return|field|method|param|property|type|event)"
    r"\s*:\s*)?"
    rf"(?P<name>@?{IDENTIFIER_PATTERN}(?:(?:::|\.)@?{IDENTIFIER_PATTERN})*)\s*\("
)
USING_ALIAS_PATTERN = re.compile(
    rf"\busing\s+(?P<alias>@?{IDENTIFIER_PATTERN})\s*=\s*"
    rf"(?P<target>(?:global::)?(?:{IDENTIFIER_PATTERN}(?:::|\.))*{IDENTIFIER_PATTERN})\s*;"
)
GLOBAL_USING_ALIAS_PATTERN = re.compile(
    rf"\bglobal\s+using\s+(?P<alias>@?{IDENTIFIER_PATTERN})\s*=\s*"
    rf"(?P<target>(?:global::)?(?:{IDENTIFIER_PATTERN}(?:::|\.))*{IDENTIFIER_PATTERN})\s*;"
)
SUPPRESSION_ATTRIBUTE_NAMES = frozenset(
    {"SuppressMessage", "SuppressMessageAttribute"}
)
ATTRIBUTE_LIST_START_PREDECESSORS = "{};](,=:?>[<"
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
    paren_depth = 0
    bracket_depth = 0
    ternary_depth = 0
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
        if depth == 0 and paren_depth == 0 and bracket_depth == 0 and character == "?":
            if index + 1 < len(text) and text[index + 1] in ".[?":
                index += 2
                continue
            ternary_depth += 1
            index += 1
            continue
        if character == ":":
            if index + 1 < len(text) and text[index + 1] == ":":
                index += 2
                continue
            if depth > 0 or paren_depth > 0 or bracket_depth > 0:
                index += 1
                continue
            if ternary_depth > 0:
                ternary_depth -= 1
                index += 1
                continue
            end = text.find("}" * close_count, index + 1)
            if end < 0:
                _blank(buffer, index, len(text))
                return len(text)
            _blank(buffer, index, end)
            return end + close_count
        if character == "(":
            paren_depth += 1
        elif character == ")":
            if paren_depth > 0:
                paren_depth -= 1
        elif character == "[":
            bracket_depth += 1
        elif character == "]":
            if bracket_depth > 0:
                bracket_depth -= 1
        elif character == "{":
            depth += 1
        elif character == "}":
            if (
                depth == 0
                and paren_depth == 0
                and bracket_depth == 0
                and text.startswith("}" * close_count, index)
            ):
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


INACTIVE_IF_PATTERN = re.compile(
    r"#\s*if\s+\(?\s*false\s*\)?\s*(?://.*|/\*.*\*/)?\s*"
)


PRAGMA_WARNING_DISABLE_PATTERN = re.compile(
    r"#\s*pragma\s+warning\s+disable\b"
)


def _preprocessor_value(expression: str) -> bool | None:
    """Evaluate literal true/false preprocessor expressions; None means unknown."""
    expression = expression.split("//", 1)[0].split("/*", 1)[0].strip()
    if not expression or "=" in expression:
        return None
    normalized = expression.replace("true", "True").replace("false", "False")
    normalized = (
        normalized.replace("&&", " and ")
        .replace("||", " or ")
        .replace("!", " not ")
    )
    if re.fullmatch(r"[\s()TrueFalsenotandor]+", normalized) is None:
        return None
    try:
        return bool(eval(normalized, {"__builtins__": {}}, {}))
    except (SyntaxError, TypeError, ValueError):
        return None


def _next_branch_directive(text: str, index: int) -> int:
    """Return the next #elif/#else/#endif line start, or EOF."""
    cursor = text.find("\n", index)
    while cursor >= 0:
        line_start = cursor + 1
        line_end = text.find("\n", line_start)
        line_end = len(text) if line_end < 0 else line_end
        line = text[line_start:line_end].lstrip()
        if line.startswith("#"):
            directive = line[1:].lstrip()
            if re.match(r"(?:elif|else|endif)\b", directive):
                return line_start
        cursor = line_end
        if cursor >= len(text):
            break
    return len(text)


def mask_non_code(text: str) -> str:
    """Return ``text`` with comments, literals, and inactive branches blanked.

    Length and line breaks are preserved so offsets and line numbers stay valid.
    Conditional directives are tracked far enough to keep inactive text from
    being lexed; unknown conditions scan every branch conservatively.
    """
    buffer = list(text)
    conditional_stack: list[dict[str, bool]] = []

    def active() -> bool:
        return all(frame["active"] for frame in conditional_stack)

    def apply_directive(line: str) -> str | None:
        stripped = line.lstrip()
        if not stripped.startswith("#"):
            return None
        directive = stripped[1:].lstrip()
        match = re.match(r"(if|elif|else|endif)\b(.*)$", directive)
        if match is None:
            return None
        keyword = match.group(1)
        expression = match.group(2)
        if keyword == "if":
            parent_active = active()
            value = _preprocessor_value(expression)
            if not parent_active:
                conditional_stack.append({"active": False, "taken": True})
            elif value is False:
                conditional_stack.append({"active": False, "taken": False})
            elif value is True:
                conditional_stack.append({"active": True, "taken": True})
            else:
                conditional_stack.append({"active": True, "taken": False})
        elif keyword == "elif":
            if not conditional_stack:
                return keyword
            parent_active = all(
                frame["active"] for frame in conditional_stack[:-1]
            )
            frame = conditional_stack[-1]
            if not parent_active or frame["taken"]:
                frame["active"] = False
            else:
                value = _preprocessor_value(expression)
                if value is False:
                    frame["active"] = False
                elif value is True:
                    frame["active"] = True
                    frame["taken"] = True
                else:
                    frame["active"] = True
        elif keyword == "else":
            if not conditional_stack:
                return keyword
            parent_active = all(
                frame["active"] for frame in conditional_stack[:-1]
            )
            frame = conditional_stack[-1]
            frame["active"] = parent_active and not frame["taken"]
            frame["taken"] = True
        elif keyword == "endif":
            if conditional_stack:
                conditional_stack.pop()
        return keyword

    index = 0
    while index < len(text):
        at_line_start = index == 0 or text[index - 1] == "\n"
        if at_line_start:
            line_end = text.find("\n", index)
            line_end = len(text) if line_end < 0 else line_end
            next_line = line_end + 1 if line_end < len(text) else len(text)
            line = text[index:line_end]
            stripped = line.lstrip()
            if stripped.startswith("#"):
                keyword = apply_directive(line)
                if keyword is not None:
                    _blank(buffer, index, line_end)
                    index = next_line
                    continue
                if PRAGMA_WARNING_DISABLE_PATTERN.match(stripped):
                    if not active():
                        _blank(buffer, index, line_end)
                        index = next_line
                        continue
                else:
                    _blank(buffer, index, line_end)
                    index = next_line
                    continue
                # An active pragma line falls through to the character lexer so
                # its justification comment and rule IDs are handled normally.
            if not active():
                _blank(buffer, index, line_end)
                index = next_line
                continue

        character = text[index]
        if character == "/" and index + 1 < len(text) and text[index + 1] == "/":
            end = text.find("\n", index)
            end = len(text) if end < 0 else end
            _blank(buffer, index, end)
            index = end
            continue
        if character == "/" and index + 1 < len(text) and text[index + 1] == "*":
            end = text.find("*/", index + 2)
            boundary = _next_branch_directive(text, index)
            if end < 0 or boundary < end:
                end = boundary
            else:
                end += 2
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


INVALID_RULE_VALUES = frozenset(
    {
        "null",
        "default",
        "string.Empty",
        "String.Empty",
        "System.String.Empty",
        "global::System.String.Empty",
    }
)


CONST_STRING_PATTERN = re.compile(
    r"\bconst\s+string\s+(?P<name>\w+)\s*=\s*"
    r"(?P<literal>\"(?:[^\"\\]|\\.)*\")\s*;"
)


def _collect_string_constants(text: str) -> dict[str, str]:
    return {
        match.group("name"): _decode_regular_string(
            match.group("literal")[1:-1]
        )
        for match in CONST_STRING_PATTERN.finditer(text)
    }


def _rule_identifier(
    masked: str, original: str, const_values: dict[str, str]
) -> str:
    check_id = _string_expression(masked, original)
    if check_id is not None:
        return check_id.split(":", 1)[0].strip()
    stripped = masked.strip().rstrip("!")
    if not stripped or stripped in INVALID_RULE_VALUES:
        return ""
    name = re.split(r"::|\.", stripped)[-1]
    if name in const_values:
        value = const_values[name]
        return value.split(":", 1)[0].strip() if value else ""
    return "<constant>"


def _attribute_rules(
    masked_body: str, original_body: str, const_values: dict[str, str]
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
                rule = _rule_identifier(
                    value_masked, value_original, const_values
                )
                if rule:
                    rules = [rule]
            elif name == "Justification":
                justification = _string_expression(value_masked, value_original)
            continue
        colon = masked_argument.find(":")
        if colon > 0 and re.fullmatch(r"\w+", masked_argument[:colon].strip()):
            name = masked_argument[:colon].strip()
            lowered = name.lower()
            value_masked = masked_argument[colon + 1 :]
            value_original = original_argument[colon + 1 :]
            if lowered == "checkid":
                rule = _rule_identifier(
                    value_masked, value_original, const_values
                )
                if rule:
                    rules = [rule]
                positional_index = max(positional_index, 2)
            elif lowered == "category":
                positional_index = max(positional_index, 1)
            elif lowered == "justification":
                justification = _string_expression(value_masked, value_original)
            continue
        if positional_index == 1:
            rule = _rule_identifier(masked_argument, original_argument, const_values)
            if rule:
                rules = [rule]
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


def _decode_identifier(identifier: str) -> str:
    identifier = identifier.replace("@", "")

    def replace(match: re.Match[str]) -> str:
        code_point = int(match.group(1) or match.group(2), 16)
        return chr(code_point) if code_point <= 0x10FFFF else match.group(0)

    return re.sub(
        r"\\u([0-9A-Fa-f]{4})|\\U([0-9A-Fa-f]{8})", replace, identifier
    )


def _alias_for_suppression(match: re.Match[str]) -> str | None:
    target = _decode_identifier(match.group("target"))
    if re.split(r"::|\.", target)[-1] not in SUPPRESSION_ATTRIBUTE_NAMES:
        return None
    return _decode_identifier(match.group("alias"))


def _suppression_attribute_names(masked: str) -> frozenset[str]:
    aliases = {
        alias
        for match in USING_ALIAS_PATTERN.finditer(masked)
        if (alias := _alias_for_suppression(match)) is not None
    }
    return SUPPRESSION_ATTRIBUTE_NAMES | aliases


def _global_suppression_aliases(masked: str) -> set[str]:
    return {
        alias
        for match in GLOBAL_USING_ALIAS_PATTERN.finditer(masked)
        if (alias := _alias_for_suppression(match)) is not None
    }


def _is_collection_expression(
    masked: str, list_start: int, list_end: int
) -> bool:
    """Distinguish an expression collection from a declaration attribute list."""
    section = masked[list_start + 1 : list_end]
    if re.match(
        r"\s*(?:assembly|module|return|field|method|param|property|type|event)\s*:",
        section,
    ):
        return False
    after = list_end + 1
    while after < len(masked) and masked[after].isspace():
        after += 1
    if after >= len(masked):
        return False
    return masked[after] in ";,)]}"


def _scan_attributes(
    path: str,
    original: str,
    masked: str,
    names: frozenset[str],
    const_values: dict[str, str],
) -> list[Suppression]:
    suppressions: list[Suppression] = []
    for list_start in _attribute_list_starts(masked):
        list_end = _matching_bracket(masked, list_start)
        if list_end < 0 or _is_collection_expression(masked, list_start, list_end):
            continue
        for section_start, section_end in _top_level_ranges(
            masked, list_start + 1, list_end
        ):
            match = ATTRIBUTE_SECTION_PATTERN.match(
                masked, section_start, section_end
            )
            if match is None:
                continue
            name = re.split(
                r"::|\.", _decode_identifier(match.group("name"))
            )[-1]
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
                masked[opening + 1 : closing],
                original[opening + 1 : closing],
                const_values,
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


def _read_source(path: Path) -> str:
    """Decode a C# source file from its BOM-detected encoding."""
    raw = path.read_bytes()
    if raw.startswith(b"\xef\xbb\xbf"):
        text = raw[3:].decode("utf-8")
    elif raw.startswith(b"\xff\xfe"):
        text = raw[2:].decode("utf-16-le")
    elif raw.startswith(b"\xfe\xff"):
        text = raw[2:].decode("utf-16-be")
    else:
        text = raw.decode("utf-8")
    return text.replace("\r\n", "\n").replace("\r", "\n")


def _iter_cs_files(source_root: Path, report: Report):
    """Yield C# files, recording directories that cannot be traversed."""
    traversal_errors: list[Violation] = []

    def onerror(error: OSError) -> None:
        filename = os.fsdecode(error.filename) if error.filename else source_root.as_posix()
        traversal_errors.append(
            Violation(
                Suppression(filename, 1, "scan", (), None),
                f"could not traverse source directory: {error}",
            )
        )

    for directory, dirnames, filenames in os.walk(source_root, onerror=onerror):
        dirnames[:] = sorted(
            name for name in dirnames if name not in SKIPPED_DIRECTORY_NAMES
        )
        for filename in sorted(filenames):
            if filename.endswith(".cs"):
                yield Path(directory) / filename
    report.violations.extend(traversal_errors)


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

    if restrict_paths is not None and not restrict_paths:
        return report

    for candidate in _iter_cs_files(source_root, report):
        relative = candidate.relative_to(root).as_posix()
        audited = restrict_paths is None or relative in restrict_paths
        if audited:
            report.scanned_files += 1
        try:
            text = _read_source(candidate)
        except UnicodeError as error:
            if audited:
                report.violations.append(
                    Violation(
                        Suppression(relative, 1, "scan", (), None),
                        f"could not decode C# source: {error}",
                    )
                )
            continue
        except OSError as error:
            if audited:
                report.violations.append(
                    Violation(
                        Suppression(relative, 1, "scan", (), None),
                        f"could not read C# source: {error}",
                    )
                )
            continue

        masked = mask_non_code(text)
        project = compilation_root(candidate.parent)
        if audited:
            cached_files.append((relative, text, masked, project))
        global_names_by_project.setdefault(project, set()).update(
            _global_suppression_aliases(masked)
        )

    for relative, text, masked, project in cached_files:
        project_names = global_names_by_project.get(project, set())
        attribute_names = _suppression_attribute_names(masked) | project_names
        const_values = _collect_string_constants(text)
        suppressions = _scan_pragmas(relative, text, masked)
        suppressions.extend(
            _scan_attributes(
                relative, text, masked, attribute_names, const_values
            )
        )
        report.suppressions.extend(suppressions)
        for suppression in suppressions:
            violation = _validate(suppression)
            if violation is not None:
                report.violations.append(violation)
    return report


def _staged_paths(root: Path) -> set[str] | None:
    try:
        result = subprocess.run(
            [
                "git",
                "diff",
                "--cached",
                "--name-only",
                "-z",
                "--diff-filter=ACMR",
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
        Path(path).as_posix() for path in result.stdout.split("\0") if path
    }


def _staged_snapshot(root: Path) -> tempfile.TemporaryDirectory | None:
    """Materialize the Git index so the audit reads exactly the staged content."""
    snapshot = tempfile.TemporaryDirectory(prefix="novasharp-suppressions-")
    try:
        result = subprocess.run(
            [
                "git",
                "checkout-index",
                "-a",
                "-f",
                f"--prefix={snapshot.name}/",
            ],
            cwd=root,
            check=False,
            capture_output=True,
            text=True,
        )
    except OSError as error:
        snapshot.cleanup()
        print(f"error: could not materialize the Git index: {error}", file=sys.stderr)
        return None
    if result.returncode != 0:
        snapshot.cleanup()
        print(
            f"error: git checkout-index failed: {result.stderr.strip()}",
            file=sys.stderr,
        )
        return None
    return snapshot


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

    root = arguments.root.resolve()
    snapshot: tempfile.TemporaryDirectory | None = None
    if arguments.staged:
        snapshot = _staged_snapshot(root)
        if snapshot is None:
            return 2
        try:
            restrict_paths = _staged_paths(root)
            if restrict_paths is None:
                return 2
            report = scan_tree(Path(snapshot.name), restrict_paths)
        finally:
            snapshot.cleanup()
    else:
        report = scan_tree(root)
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
