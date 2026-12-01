#!/usr/bin/env python3
"""Guard VM opcode and Lua-call hot paths against new allocation traps."""

from __future__ import annotations

import argparse
import os
import re
import sys
from dataclasses import dataclass
from pathlib import Path


REPO_ROOT = Path(__file__).resolve().parents[2]


@dataclass(frozen=True)
class Rule:
    rule_id: str
    pattern: re.Pattern[str]
    description: str


@dataclass(frozen=True)
class AllowedMatch:
    rule_id: str
    path: str
    symbol: str
    pattern: re.Pattern[str]
    reason: str


@dataclass(frozen=True)
class Finding:
    path: str
    line_number: int
    symbol: str
    rule: Rule
    line: str


TARGET_TYPED_RETURN_NEW_PATTERN = re.compile(r"(?:\breturn|=>)\s+new\s*\(")
TARGET_TYPED_RETURN_ARRAY_NEW_PATTERN = re.compile(r"(?:\breturn|=>)\s+new\s*\[\s*\]")
CALLBACK_INVOKE_START_PATTERN = re.compile(r"\w+(?:\.\w+)*\.Invoke\s*\(\s*$")
CALLBACK_INVOKE_OPEN_PATTERN = re.compile(r"\w+(?:\.\w+)*\.Invoke\s*\(")
CALLBACK_CONTEXT_NAMED_ARGUMENT_PATTERN = re.compile(
    r"\b(?:context|executionContext)\s*:\s*new\s*\("
)
IMPLICIT_ARRAY_NEW_PATTERN = re.compile(r"\bnew\s*\[\s*\]")
QUALIFIED_LUAVALUE = r"(?:(?:global::)?(?:\w+\.)*)?LuaValue"
QUALIFIED_LIST_LUAVALUE = (
    rf"(?:(?:global::)?System\.Collections\.Generic\.)?List\s*<\s*{QUALIFIED_LUAVALUE}\s*>"
)
LUAVALUE_MEMBER_PATTERN = re.compile(rf"\b{QUALIFIED_LUAVALUE}\.")
MULTILINE_ARRAY_ALLOCATION_START_PATTERN = re.compile(
    rf"^(?:\{{|new\s+{QUALIFIED_LUAVALUE}\s*\[|new\s*\[)"
)
MULTILINE_ARRAY_ASSIGNMENT_PATTERN = re.compile(
    rf"{QUALIFIED_LUAVALUE}\s*\[\s*\]\s+\w+\s*=\s*$"
)
MULTILINE_DECLARATION_COLLECTION_START_PATTERN = re.compile(
    rf"{QUALIFIED_LUAVALUE}\s*\[\s*\]\s+\w+\s*=\s*\["
)
RETURN_COLLECTION_START_PATTERN = re.compile(r"\breturn\s*\[")
RETURN_COLLECTION_EXPRESSION_PATTERN = re.compile(
    r"\breturn\s*\[\s*(?!\s*\])[^\]]*\]"
)
COLLECTION_EXPRESSION_CONTENT_PATTERN = re.compile(r"[^\s;,]")
ALLOCATION_FREE_ARRAY_EXPRESSION_PATTERN = re.compile(
    rf"^\s*(?:\bArray\.Empty\s*<\s*{QUALIFIED_LUAVALUE}\s*>\s*\(\s*\)|\bdefault\b|\bnull\b)\s*;?\s*$"
)
TARGET_TYPED_NEW_EXPRESSION_PATTERN = re.compile(
    r"^\s*(?:(?:context|executionContext)\s*:\s*)?new\s*\("
)
RAW_STRING_PREFIX_PATTERN = re.compile(r"\$*\"{3,}")
CONTEXT_BEFORE_LINES = 5
CONTEXT_AFTER_LINES = 7

RULES = [
    Rule(
        "new-list-luavalue",
        re.compile(
            rf"\b(?:"
            rf"new\s+{QUALIFIED_LIST_LUAVALUE}\s*\(|"
            rf"{QUALIFIED_LIST_LUAVALUE}\s+\w+\s*=\s*new\s*\(|"
            rf"(?:List|IList|ICollection)\s*<\s*{QUALIFIED_LUAVALUE}\s*>\s+\w+\s*=\s*\[|"
            rf"(?:IEnumerable|IReadOnlyList|IReadOnlyCollection)\s*<\s*{QUALIFIED_LUAVALUE}\s*>\s+\w+\s*=\s*\[(?!\s*\]))"
        ),
        "new List<LuaValue> in a VM opcode/call path allocates a collection.",
    ),
    Rule(
        "new-luavalue-array",
        re.compile(
            rf"\b(?:new\s+{QUALIFIED_LUAVALUE}\s*\[|"
            rf"{QUALIFIED_LUAVALUE}\s*\[\s*\]\s+\w+\s*=\s*new\s*\[\s*\]|"
            rf"{QUALIFIED_LUAVALUE}\s*\[\s*\]\s+\w+\s*=\s*\{{|"
            rf"{QUALIFIED_LUAVALUE}\s*\[\s*\]\s+\w+\s*=\s*\[\s*(?!\s*\])[^\]]*\]|"
            rf"new\s*\[\s*\]\s*\{{[^;\n]*\b{QUALIFIED_LUAVALUE}\.)"
        ),
        "new LuaValue[] in a VM opcode/call path allocates an argument or return buffer.",
    ),
    Rule(
        "new-script-execution-context",
        re.compile(
            r"\b(?:new\s+(?:[\w.]+\.)?ScriptExecutionContext\s*\(|"
            r"(?:[\w.]+\.)?ScriptExecutionContext\s+\w+\s*=\s*new\s*\(|"
            r"\w+(?:\.\w+)*\.Invoke\s*\(\s*(?:\w+\s*:\s*)?new\s*\(|"
            r"\w+(?:\.\w+)*\.Invoke\s*\([^;\n]*\b(?:context|executionContext)\s*:\s*new\s*\()"
        ),
        "new ScriptExecutionContext in a VM opcode/call path allocates callback context.",
    ),
]

RULES_BY_ID = {rule.rule_id: rule for rule in RULES}

TARGET_FILE_GLOBS = [
    "src/runtime/WallstopStudios.NovaSharp.Interpreter/DataTypes/CallbackFunction.cs",
    "src/runtime/WallstopStudios.NovaSharp.Interpreter/Execution/ScriptExecutionContext.cs",
    "src/runtime/WallstopStudios.NovaSharp.Interpreter/Execution/VM/**/*.cs",
]

ALLOWLIST = [
    AllowedMatch(
        "new-luavalue-array",
        "src/runtime/WallstopStudios.NovaSharp.Interpreter/DataTypes/CallbackFunction.cs",
        "InvokeLegacySpan",
        re.compile(r"new\s+LuaValue\s*\[\s*args\.Length\s*\]"),
        "Legacy callback fallback copies escaped arguments until A5 span callbacks replace this path.",
    ),
    AllowedMatch(
        "new-luavalue-array",
        "src/runtime/WallstopStudios.NovaSharp.Interpreter/Execution/ScriptExecutionContext.cs",
        "CreateCallMetamethodArguments",
        re.compile(r"new\s+LuaValue\s*\[\s*args\.Length\s*\+\s*1\s*\]"),
        "Callable metamethod slow path materializes adjusted arguments until A5 stack windows land.",
    ),
    AllowedMatch(
        "new-luavalue-array",
        "src/runtime/WallstopStudios.NovaSharp.Interpreter/Execution/VM/Processor/Processor.cs",
        "ToTuple",
        re.compile(r"new\s+LuaValue\s*\[\s*_count\s*\]"),
        "Escaped tuple materialization remains allowed for coroutine resume and vararg tuple cases.",
    ),
    AllowedMatch(
        "new-luavalue-array",
        "src/runtime/WallstopStudios.NovaSharp.Interpreter/Execution/VM/Processor/Processor.cs",
        "ToTuple",
        re.compile(r"fixedValues\s*=\s*\{"),
        "Escaped tuple materialization remains allowed for coroutine resume and vararg tuple cases.",
    ),
    AllowedMatch(
        "new-luavalue-array",
        "src/runtime/WallstopStudios.NovaSharp.Interpreter/Execution/VM/Processor/Processor.cs",
        "ToTuple",
        re.compile(r"fixedSevenValues\s*=\s*\{"),
        "Escaped tuple materialization remains allowed for coroutine resume and vararg tuple cases.",
    ),
    AllowedMatch(
        "new-luavalue-array",
        "src/runtime/WallstopStudios.NovaSharp.Interpreter/Execution/VM/Processor/Processor.cs",
        "CreateTupleFromSpan",
        re.compile(r"new\s+LuaValue\s*\[\s*values\.Length\s*\]"),
        "Escaped tuple materialization remains allowed for caller-owned spans with more than five values.",
    ),
    AllowedMatch(
        "new-luavalue-array",
        "src/runtime/WallstopStudios.NovaSharp.Interpreter/Execution/VM/Processor/ProcessorInstructionLoop.cs",
        "ExecRet",
        re.compile(r"new\s+LuaValue\s*\[\]\s*\{\s*continuationArgument\s*\}"),
        "Continuation resume materializes a one-value escaped argument until A5 removes this allocation.",
    ),
    AllowedMatch(
        "new-luavalue-array",
        "src/runtime/WallstopStudios.NovaSharp.Interpreter/Execution/VM/Processor/ProcessorUtilityFunctions.cs",
        "InternalAdjustTuple",
        re.compile(r"new\s+LuaValue\s*\[\s*baseLen\s*\]"),
        "Tuple expansion returns escaped multi-result arrays by design until a return-buffer API lands.",
    ),
    AllowedMatch(
        "new-luavalue-array",
        "src/runtime/WallstopStudios.NovaSharp.Interpreter/Execution/VM/Processor/ProcessorUtilityFunctions.cs",
        "InternalAdjustTuple",
        re.compile(r"new\s+LuaValue\s*\[\s*values\.Count\s*\]"),
        "Tuple expansion returns escaped multi-result arrays by design until a return-buffer API lands.",
    ),
    AllowedMatch(
        "new-script-execution-context",
        "src/runtime/WallstopStudios.NovaSharp.Interpreter/Execution/VM/Processor/ProcessorInstructionLoop.cs",
        "ProcessingLoopCore",
        re.compile(r"new\s+ScriptExecutionContext\s*\("),
        "xpcall error-handler decoration allocates callback context on a slow path.",
    ),
    AllowedMatch(
        "new-script-execution-context",
        "src/runtime/WallstopStudios.NovaSharp.Interpreter/Execution/VM/Processor/ProcessorInstructionLoop.cs",
        "PerformMessageDecorationBeforeUnwind",
        re.compile(r"ScriptExecutionContext\s+ctx\s*=\s*new\s*\("),
        "xpcall message-handler decoration allocates callback context on a slow path.",
    ),
    AllowedMatch(
        "new-script-execution-context",
        "src/runtime/WallstopStudios.NovaSharp.Interpreter/Execution/VM/Processor/ProcessorInstructionLoop.cs",
        "CloseValue",
        re.compile(r"ScriptExecutionContext\s+context\s*=\s*new\s*\("),
        "Lua 5.4 close-metamethod CLR callback path allocates context until A5 span callbacks remove it.",
    ),
    AllowedMatch(
        "new-list-luavalue",
        "src/runtime/WallstopStudios.NovaSharp.Interpreter/Execution/VM/Processor/ProcessorInstructionLoop.cs",
        "CreateArgsListForFunctionCall",
        re.compile(r"List\s*<\s*LuaValue\s*>\s+values\s*=\s*new\s*\(\s*numargs\s*\)"),
        "Tuple expansion currently materializes an escaped argument list until A5 stack windows land.",
    ),
    AllowedMatch(
        "new-list-luavalue",
        "src/runtime/WallstopStudios.NovaSharp.Interpreter/Execution/VM/Processor/ProcessorInstructionLoop.cs",
        "CreateArgsListForFunctionCall",
        re.compile(
            r"List\s*<\s*LuaValue\s*>\s+expandedValues\s*=\s*new\s*\(\s*numargs\s*-\s*1\s*\+\s*tupleLength\s*\)"
        ),
        "Tuple expansion currently materializes an escaped argument list until A5 stack windows land.",
    ),
    AllowedMatch(
        "new-script-execution-context",
        "src/runtime/WallstopStudios.NovaSharp.Interpreter/Execution/VM/Processor/ProcessorInstructionLoop.cs",
        "InternalExecCall",
        re.compile(r"ScriptExecutionContext\s+context\s*=\s*new\s*\("),
        "CLR callback invocation allocates context until A5 span-based callback APIs remove it.",
    ),
    AllowedMatch(
        "new-script-execution-context",
        "src/runtime/WallstopStudios.NovaSharp.Interpreter/Execution/VM/Processor/ProcessorInstructionLoop.cs",
        "InternalExecCall",
        re.compile(r"ScriptExecutionContext\s+continuationContext\s*=\s*new\s*\("),
        "CLR-tail continuation invocation allocates context until A5 span-based callback APIs remove it.",
    ),
    AllowedMatch(
        "new-script-execution-context",
        "src/runtime/WallstopStudios.NovaSharp.Interpreter/Execution/VM/Processor/ProcessorInstructionLoop.cs",
        "ExecRet",
        re.compile(r"ScriptExecutionContext\s+executionContext\s*=\s*new\s*\("),
        "Continuation invocation allocates context until A5 removes hot continuation context materialization.",
    ),
    AllowedMatch(
        "new-script-execution-context",
        "src/runtime/WallstopStudios.NovaSharp.Interpreter/Execution/VM/Processor/ProcessorDebugger.cs",
        "RefreshDebugger",
        re.compile(r"ScriptExecutionContext\s+context\s*=\s*new\s*\("),
        "Debugger refresh is an instrumented non-hot path.",
    ),
]

METHOD_PATTERN = re.compile(
    r"^\s*(?:(?:public|private|internal|protected)\s+)+"
    r"(?:(?:static|readonly|unsafe|sealed|override|virtual|async|extern|partial|new)\s+)*"
    r"(?P<return_type>[\w<>\[\],.?:]+(?:\s+[\w<>\[\],.?:]+)*)\s+"
    r"(?P<name>\w+)\s*\("
)

LOCAL_FUNCTION_PATTERN = re.compile(
    r"^\s*(?:static\s+)?"
    r"(?P<return_type>[\w<>\[\],.?:]+(?:\s+[\w<>\[\],.?:]+)*)\s+"
    r"(?P<name>\w+)\s*\("
)
LOCAL_FUNCTION_EXCLUDED_PREFIXES = {
    "await",
    "case",
    "catch",
    "do",
    "else",
    "fixed",
    "for",
    "foreach",
    "if",
    "lock",
    "new",
    "return",
    "switch",
    "throw",
    "try",
    "using",
    "while",
    "yield",
}

PROPERTY_PATTERN = re.compile(
    r"^\s*(?:(?:public|private|internal|protected)\s+)+"
    r"(?:(?:static|readonly|unsafe|sealed|override|virtual|abstract|new|required)\s+)*"
    r"(?P<return_type>[\w<>\[\],.?:]+(?:\s+[\w<>\[\],.?:]+)*)\s+"
    r"(?P<name>\w+)\s*(?:=>|\{)"
)


def is_ci() -> bool:
    return os.environ.get("GITHUB_ACTIONS") == "true" or os.environ.get("CI") == "true"


def strip_comments_and_strings(
    line: str,
    inside_block_comment: bool,
    raw_string_quote_count: int,
    inside_verbatim_string: bool,
) -> tuple[str, bool, int, bool]:
    output: list[str] = []
    index = 0
    while index < len(line):
        if inside_verbatim_string:
            end_index = find_verbatim_string_end(line, index)
            if end_index < 0:
                return "".join(output), inside_block_comment, raw_string_quote_count, True
            output.append('""')
            index = end_index + 1
            inside_verbatim_string = False
            continue

        if raw_string_quote_count > 0:
            delimiter = '"' * raw_string_quote_count
            end_index = line.find(delimiter, index)
            if end_index < 0:
                return "".join(output), inside_block_comment, raw_string_quote_count, False
            output.append('""')
            index = end_index + raw_string_quote_count
            raw_string_quote_count = 0
            continue

        if inside_block_comment:
            end_index = line.find("*/", index)
            if end_index < 0:
                return "".join(output), True, raw_string_quote_count, inside_verbatim_string
            index = end_index + 2
            inside_block_comment = False
            continue

        char = line[index]
        next_char = line[index + 1] if index + 1 < len(line) else ""
        verbatim_string_prefix_length = get_verbatim_string_prefix_length(line, index)
        if verbatim_string_prefix_length > 0:
            content_start = index + verbatim_string_prefix_length
            end_index = find_verbatim_string_end(line, content_start)
            output.append('""')
            if end_index < 0:
                return "".join(output), inside_block_comment, raw_string_quote_count, True
            index = end_index + 1
            continue

        raw_string_match = RAW_STRING_PREFIX_PATTERN.match(line, index)
        if raw_string_match is not None:
            delimiter_start = raw_string_match.group(0).find('"')
            quote_count = len(raw_string_match.group(0)) - delimiter_start
            delimiter = '"' * quote_count
            content_start = raw_string_match.end()
            end_index = line.find(delimiter, content_start)
            output.append('""')
            if end_index < 0:
                return "".join(output), inside_block_comment, quote_count, inside_verbatim_string
            index = end_index + quote_count
            continue

        if char == "/" and next_char == "/":
            break
        if char == "/" and next_char == "*":
            inside_block_comment = True
            index += 2
            continue
        if char in ("'", '"'):
            index = skip_csharp_string_or_char(line, index)
            output.append('""' if char == '"' else "''")
            continue

        output.append(char)
        index += 1

    return "".join(output), inside_block_comment, raw_string_quote_count, inside_verbatim_string


def get_verbatim_string_prefix_length(line: str, index: int) -> int:
    if line.startswith('@"', index):
        return 2
    if line.startswith('$@"', index) or line.startswith('@$"', index):
        return 3
    return 0


def find_verbatim_string_end(line: str, index: int) -> int:
    while index < len(line):
        if line[index] == '"':
            if index + 1 < len(line) and line[index + 1] == '"':
                index += 2
                continue
            return index
        index += 1
    return -1


def skip_csharp_string_or_char(line: str, index: int) -> int:
    quote = line[index]
    index += 1
    while index < len(line):
        char = line[index]
        if char == "\\":
            index += 2
            continue
        if char == quote:
            return index + 1
        index += 1
    return index


def normalize_type_name(type_name: str) -> str:
    return "".join(type_name.split()).rstrip("?").replace("global::", "")


def type_matches(type_name: str, expected_name: str) -> bool:
    normalized = normalize_type_name(type_name)
    return normalized == expected_name or normalized.endswith(f".{expected_name}")


def type_is_list_luavalue(type_name: str) -> bool:
    normalized = normalize_type_name(type_name)
    return (
        re.fullmatch(
            r"(?:[\w.]+\.)?List<(?:(?:[\w]+\.)*)?LuaValue>",
            normalized,
        )
        is not None
    )


def normalize_context(lines: list[str], line_index: int) -> str:
    start = max(0, line_index - CONTEXT_BEFORE_LINES)
    end = min(len(lines), line_index + CONTEXT_AFTER_LINES + 1)
    return " ".join(" ".join(line.strip().split()) for line in lines[start:end])


def matching_rules(
    code: str,
    current_return_type: str | None,
    pending_callback_invoke_context: bool = False,
    inside_callback_invoke: bool = False,
    pending_implicit_array_initializer: bool = False,
    pending_multiline_array_assignment: bool = False,
    deferred_collection_start: int | None = None,
    force_array_rule: bool = False,
    member_declaration_context: bool = False,
    allow_return_collection: bool = True,
    return_scan_code: str | None = None,
) -> list[Rule]:
    rules_by_id = {rule.rule_id: rule for rule in RULES if rule.pattern.search(code)}
    is_member_declaration = (
        member_declaration_context
        or METHOD_PATTERN.match(code) is not None
        or PROPERTY_PATTERN.match(code) is not None
    )

    if deferred_collection_start is not None:
        # A multi-line collection expression is tracked by analyze_lines; remove only
        # that match so allocations earlier on the same line stay reportable.
        rules_by_id.pop("new-luavalue-array", None)
        if (
            RULES_BY_ID["new-luavalue-array"]
            .pattern.search(code[:deferred_collection_start])
            is not None
        ):
            rules_by_id["new-luavalue-array"] = RULES_BY_ID["new-luavalue-array"]

    if TARGET_TYPED_RETURN_NEW_PATTERN.search(code) and current_return_type is not None:
        if type_matches(current_return_type, "ScriptExecutionContext"):
            rules_by_id["new-script-execution-context"] = RULES_BY_ID[
                "new-script-execution-context"
            ]
        elif type_is_list_luavalue(current_return_type):
            rules_by_id["new-list-luavalue"] = RULES_BY_ID["new-list-luavalue"]

    if TARGET_TYPED_RETURN_ARRAY_NEW_PATTERN.search(code) and current_return_type is not None:
        if type_matches(current_return_type, "LuaValue[]"):
            rules_by_id["new-luavalue-array"] = RULES_BY_ID["new-luavalue-array"]

    if current_return_type is not None and type_matches(current_return_type, "LuaValue[]"):
        scan_code = return_scan_code if return_scan_code is not None else code
        member_arrow_allocates = False
        if is_member_declaration:
            member_arrow_start = find_member_arrow_collection_start(code)
            if member_arrow_start is not None:
                _, member_arrow_content, _ = scan_collection_expression(
                    code[member_arrow_start:], 1
                )
                member_arrow_allocates = (
                    COLLECTION_EXPRESSION_CONTENT_PATTERN.search(member_arrow_content)
                    is not None
                )

        if (
            allow_return_collection
            and RETURN_COLLECTION_EXPRESSION_PATTERN.search(scan_code)
        ) or member_arrow_allocates:
            rules_by_id["new-luavalue-array"] = RULES_BY_ID["new-luavalue-array"]

    if pending_callback_invoke_context and TARGET_TYPED_NEW_EXPRESSION_PATTERN.match(code):
        rules_by_id["new-script-execution-context"] = RULES_BY_ID[
            "new-script-execution-context"
        ]

    if inside_callback_invoke and CALLBACK_CONTEXT_NAMED_ARGUMENT_PATTERN.search(code):
        rules_by_id["new-script-execution-context"] = RULES_BY_ID[
            "new-script-execution-context"
        ]

    if pending_implicit_array_initializer and LUAVALUE_MEMBER_PATTERN.search(code):
        rules_by_id["new-luavalue-array"] = RULES_BY_ID["new-luavalue-array"]

    if (
        pending_multiline_array_assignment
        and MULTILINE_ARRAY_ALLOCATION_START_PATTERN.search(code.strip())
        and not ALLOCATION_FREE_ARRAY_EXPRESSION_PATTERN.search(code)
    ):
        rules_by_id["new-luavalue-array"] = RULES_BY_ID["new-luavalue-array"]

    if force_array_rule:
        rules_by_id["new-luavalue-array"] = RULES_BY_ID["new-luavalue-array"]

    return list(rules_by_id.values())


def update_callback_invoke_depth(current_depth: int, code: str) -> int:
    if current_depth > 0:
        return max(0, current_depth + code.count("(") - code.count(")"))

    invoke_match = CALLBACK_INVOKE_OPEN_PATTERN.search(code)
    if invoke_match is None:
        return 0

    invoke_argument_text = code[invoke_match.end() - 1 :]
    return max(0, invoke_argument_text.count("(") - invoke_argument_text.count(")"))


def update_pending_implicit_array_initializer(current_pending: bool, code: str) -> bool:
    if current_pending:
        return ";" not in code

    if not IMPLICIT_ARRAY_NEW_PATTERN.search(code):
        return False

    return LUAVALUE_MEMBER_PATTERN.search(code) is None and ";" not in code


def update_pending_multiline_array_assignment(current_pending: bool, code: str) -> bool:
    if current_pending:
        return False

    return MULTILINE_ARRAY_ASSIGNMENT_PATTERN.search(code) is not None


def scan_collection_expression(code: str, depth: int) -> tuple[int, str, int]:
    """Tracks one collection-expression fragment.

    Returns the remaining depth, the content before the closing bracket, and the
    index just after that bracket (or the end of the line when still open).
    Content stops at the bracket that closes the tracked expression, so trailing
    braces or statements after an empty collection are not mistaken for elements.
    """
    for index, char in enumerate(code):
        if char == "[":
            depth += 1
        elif char == "]":
            depth -= 1
            if depth == 0:
                return 0, code[:index], index + 1

    return depth, code, len(code)


def find_lambda_block_start(code: str, member_declaration: bool) -> int | None:
    """Finds a lambda block on this line.

    Returns the index of the opening brace, -1 when the brace is expected on the
    next line, or None when the line does not open a lambda block.
    """
    arrows = [match.start() for match in re.finditer(r"=>", code)]
    for arrow_index in arrows:
        rest = code[arrow_index + 2 :]
        stripped_rest = rest.lstrip()
        if not stripped_rest:
            if member_declaration and len(arrows) == 1:
                continue
            return -1
        if stripped_rest.startswith("{"):
            return len(code) - len(stripped_rest)

    return None


def find_member_arrow_collection_start(code: str) -> int | None:
    """Finds a member's expression body that starts a collection expression."""
    arrow_index = code.find("=>")
    if arrow_index < 0:
        return None

    rest = code[arrow_index + 2 :]
    stripped_rest = rest.lstrip()
    if not stripped_rest.startswith("["):
        return None

    return len(code) - len(stripped_rest) + 1


def mask_lambda_return_ranges(
    code: str,
    brace_depth: int,
    lambda_scope_depths: list[int],
    same_line_block_start: int | None,
) -> str:
    """Replaces lambda bodies with spaces so only member returns remain visible."""
    ranges: list[tuple[int, int]] = []
    if same_line_block_start is not None and same_line_block_start >= 0:
        depth = 0
        end = len(code) - 1
        for index in range(same_line_block_start, len(code)):
            if code[index] == "{":
                depth += 1
            elif code[index] == "}":
                depth -= 1
                if depth == 0:
                    end = index
                    break
        ranges.append((same_line_block_start, end))

    if lambda_scope_depths and brace_depth >= lambda_scope_depths[0]:
        depth = brace_depth
        end = len(code) - 1
        for index, char in enumerate(code):
            if char == "{":
                depth += 1
            elif char == "}":
                depth -= 1
                if depth < lambda_scope_depths[0]:
                    end = index
                    break
        ranges.append((0, end))

    if not ranges:
        return code

    masked = list(code)
    for start, end in ranges:
        for index in range(max(0, start), min(len(masked), end + 1)):
            masked[index] = " "
    return "".join(masked)


def find_collection_start(
    code: str,
    search_from: int,
    current_return_type: str | None,
    member_declaration: bool,
    return_marker: bool,
    pending_multiline_array_assignment: bool,
    allow_return: bool = True,
    return_scan_code: str | None = None,
) -> int | None:
    """Finds the next collection expression start at or after search_from."""
    candidates: list[int] = []
    match = MULTILINE_DECLARATION_COLLECTION_START_PATTERN.search(code, search_from)
    if match is not None:
        candidates.append(match.end())

    if current_return_type is not None and type_matches(current_return_type, "LuaValue[]"):
        scan_code = return_scan_code if return_scan_code is not None else code
        if allow_return:
            match = RETURN_COLLECTION_START_PATTERN.search(scan_code, search_from)
            if match is not None:
                candidates.append(match.end())
        if member_declaration and search_from == 0:
            member_arrow_start = find_member_arrow_collection_start(code)
            if member_arrow_start is not None:
                candidates.append(member_arrow_start)

    if search_from == 0:
        stripped_start = code.lstrip()
        return_marker_applies = (
            allow_return
            and return_marker
            and current_return_type is not None
            and type_matches(current_return_type, "LuaValue[]")
        )
        if stripped_start.startswith("[") and (
            return_marker_applies or pending_multiline_array_assignment
        ):
            candidates.append(len(code) - len(stripped_start) + 1)

    return min(candidates) if candidates else None


def run_self_tests() -> None:
    cases = [
        ("LuaValue value = new();", None, set()),
        ("LuaValue.NewNumber(1);", None, set()),
        ("LuaValue.NewInteger(1);", None, set()),
        (
            "NovaSharp.LuaValue.NewNumber(1);",
            None,
            set(),
        ),
        (
            "global::NovaSharp.LuaValue.NewInteger(1);",
            None,
            set(),
        ),
        ("return new(DataType.Nil, null);", "LuaValue", set()),
        (
            "return new(this, callback, sourceRef);",
            "ScriptExecutionContext",
            {"new-script-execution-context"},
        ),
        (
            "callback.Invoke(new(this, callback, sourceRef), args);",
            None,
            {"new-script-execution-context"},
        ),
        (
            "callback.Invoke(context: new(this, callback, sourceRef), args);",
            None,
            {"new-script-execution-context"},
        ),
        (
            "context: new(this, callback, sourceRef),",
            None,
            {"new-script-execution-context"},
            False,
            True,
        ),
        (
            "new(this, callback, sourceRef),",
            None,
            {"new-script-execution-context"},
            True,
        ),
        (
            "context: new(this, callback, sourceRef),",
            None,
            {"new-script-execution-context"},
            True,
        ),
        ("LuaValue[] values = new[] { LuaValue.Nil };", None, {"new-luavalue-array"}),
        ("LuaValue[] values = { LuaValue.Nil };", None, {"new-luavalue-array"}),
        ("LuaValue[] values = { };", None, {"new-luavalue-array"}),
        ("LuaValue[] values = [LuaValue.Nil];", None, {"new-luavalue-array"}),
        ("LuaValue[] values = [value];", None, {"new-luavalue-array"}),
        ("LuaValue[] values = [];", None, set()),
        ("LuaValue[] values = [ ];", None, set()),
        ("return [LuaValue.Nil];", "LuaValue[]", {"new-luavalue-array"}),
        ("return [value];", "LuaValue[]", {"new-luavalue-array"}),
        ("return [];", "LuaValue[]", set()),
        ("return [ ];", "LuaValue[]", set()),
        (
            "private static LuaValue[] Make() => [LuaValue.Nil];",
            "LuaValue[]",
            {"new-luavalue-array"},
        ),
        ("private static LuaValue[] Make() => [];", "LuaValue[]", set()),
        ("private static int[] Make() => [0];", "int[]", set()),
        ("{", None, {"new-luavalue-array"}, False, False, False, True),
        (
            "Array.Empty<LuaValue>();",
            None,
            set(),
            False,
            False,
            False,
            True,
        ),
        ("List<LuaValue> values = [LuaValue.Nil];", None, {"new-list-luavalue"}),
        ("List<LuaValue> values = [];", None, {"new-list-luavalue"}),
        ("IList<LuaValue> values = [value];", None, {"new-list-luavalue"}),
        ("ICollection<LuaValue> values = [];", None, {"new-list-luavalue"}),
        ("IEnumerable<LuaValue> values = [];", None, set()),
        ("IEnumerable<LuaValue> values = [ ];", None, set()),
        ("IEnumerable<LuaValue> values = [value];", None, {"new-list-luavalue"}),
        ("existingValues;", None, set(), False, False, False, True),
        ("default;", None, set(), False, False, False, True),
        ("[value];", None, {"new-luavalue-array"}, False, False, False, False, False, True),
        ("[ ];", None, set(), False, False, False, False, False, False),
        ("[default];", None, {"new-luavalue-array"}, False, False, False, False, False, True),
        ("LuaValue.Nil,", None, {"new-luavalue-array"}, False, False, True),
        ("return new[] { LuaValue.Nil };", "LuaValue[]", {"new-luavalue-array"}),
        ("private static LuaValue Make() => new(DataType.Nil, null);", "LuaValue", set()),
        (
            "private static List<LuaValue> Make() => new();",
            "List<LuaValue>",
            {"new-list-luavalue"},
        ),
        (
            "private static System.Collections.Generic.List<NovaSharp.LuaValue> Make() => new();",
            "System.Collections.Generic.List<NovaSharp.LuaValue>",
            {"new-list-luavalue"},
        ),
        ("_valueStack.Push(new(DataType.Number, null));", None, set()),
        (
            "new global::NovaSharp.LuaValue();",
            None,
            set(),
        ),
        (
            "System.Collections.Generic.List<LuaValue> values = new();",
            None,
            {"new-list-luavalue"},
        ),
        (
            "System.Collections.Generic.List<NovaSharp.LuaValue> values = new();",
            None,
            {"new-list-luavalue"},
        ),
        (
            "new System.Collections.Generic.List<LuaValue>();",
            None,
            {"new-list-luavalue"},
        ),
        ("FixedCallArguments args = new(func);", "LuaValue", set()),
    ]

    for case in cases:
        code = case[0]
        return_type = case[1]
        expected_rule_ids = case[2]
        pending_callback_invoke_context = case[3] if len(case) > 3 else False
        inside_callback_invoke = case[4] if len(case) > 4 else False
        pending_implicit_array_initializer = case[5] if len(case) > 5 else False
        pending_multiline_array_assignment = case[6] if len(case) > 6 else False
        deferred_collection_start = case[7] if len(case) > 7 else None
        force_array_rule = case[8] if len(case) > 8 else False
        actual_rule_ids = {
            rule.rule_id
            for rule in matching_rules(
                code,
                return_type,
                pending_callback_invoke_context,
                inside_callback_invoke,
                pending_implicit_array_initializer,
                pending_multiline_array_assignment,
                deferred_collection_start,
                force_array_rule,
            )
        }
        if actual_rule_ids != expected_rule_ids:
            raise AssertionError(
                f"lint self-test failed for {code!r}: "
                f"expected {sorted(expected_rule_ids)}, got {sorted(actual_rule_ids)}"
            )

    multiline_cases = [
        (
            "multiline_array_initializer",
            [
                "LuaValue[] values =",
                "{",
                "    LuaValue.Nil,",
                "};",
            ],
            ["new-luavalue-array"],
        ),
        (
            "multiline_array_assignment_is_allocation_free",
            [
                "LuaValue[] values =",
                "Array.Empty<LuaValue>();",
            ],
            [],
        ),
        (
            "split_empty_collection_expression",
            [
                "LuaValue[] values = [",
                "];",
            ],
            [],
        ),
        (
            "split_empty_assignment_collection_expression",
            [
                "LuaValue[] values =",
                "[",
                "];",
            ],
            [],
        ),
        (
            "split_empty_return_collection_expression",
            [
                "return [",
                "];",
            ],
            [],
        ),
        (
            "split_empty_arrow_collection_expression",
            [
                "private static LuaValue[] Make() => [",
                "];",
            ],
            [],
        ),
        (
            "multiline_collection_expression_variables",
            [
                "LuaValue[] values = [",
                "    value,",
                "];",
            ],
            ["new-luavalue-array"],
        ),
        (
            "multiline_assignment_collection_expression",
            [
                "LuaValue[] values =",
                "[",
                "    value,",
                "];",
            ],
            ["new-luavalue-array"],
        ),
        (
            "multiline_return_collection_expression",
            [
                "private static LuaValue[] Make()",
                "{",
                "    return [",
                "        LuaValue.Nil,",
                "    ];",
                "}",
            ],
            ["new-luavalue-array"],
        ),
        (
            "multiline_arrow_collection_expression",
            [
                "private static LuaValue[] Make() => [",
                "    value,",
                "];",
            ],
            ["new-luavalue-array"],
        ),
        (
            "multiline_collection_expression_comments_are_ignored",
            [
                "LuaValue[] values = [",
                "    // LuaValue.Nil,",
                "];",
            ],
            [],
        ),
        (
            "empty_collection_followed_by_block",
            [
                "private static LuaValue[] Empty()",
                "{",
                "    return [];",
                "}",
            ],
            [],
        ),
        (
            "split_return_marker_collection_expression",
            [
                "private static LuaValue[] Make()",
                "{",
                "    return",
                "        [LuaValue.Nil];",
                "}",
            ],
            ["new-luavalue-array"],
        ),
        (
            "split_return_marker_empty_collection_expression",
            [
                "private static LuaValue[] Make()",
                "{",
                "    return",
                "        [];",
                "}",
            ],
            [],
        ),
        (
            "split_return_marker_ignores_non_luavalue_array",
            [
                "private static int[] Make()",
                "{",
                "    return",
                "        [1];",
                "}",
            ],
            [],
        ),
        (
            "split_arrow_marker_collection_expression",
            [
                "private static LuaValue[] Make() =>",
                "    [value];",
            ],
            ["new-luavalue-array"],
        ),
        (
            "member_arrow_on_next_line_collection_expression",
            [
                "private static LuaValue[] Make()",
                "    => [value];",
            ],
            ["new-luavalue-array"],
        ),
        (
            "member_arrow_on_next_line_empty_collection_expression",
            [
                "private static LuaValue[] Make()",
                "    => [];",
            ],
            [],
        ),
        (
            "same_line_allocation_before_split_empty_collection",
            [
                "LuaValue[] first = new LuaValue[1]; LuaValue[] second = [",
                "];",
            ],
            ["new-luavalue-array"],
        ),
        (
            "second_collection_expression_after_closed_empty_expression",
            [
                "LuaValue[] first = []; LuaValue[] second = [",
                "    LuaValue.Nil,",
                "];",
            ],
            ["new-luavalue-array"],
        ),
        (
            "second_collection_expression_after_closed_expression_on_same_line",
            [
                "LuaValue[] first = [LuaValue.Nil]; LuaValue[] second = [",
                "    LuaValue.Nil,",
                "];",
            ],
            ["new-luavalue-array", "new-luavalue-array"],
        ),
        (
            "lambda_collection_expression_inside_luavalue_method",
            [
                "private static LuaValue[] Make()",
                "{",
                "    Func<int, int[]> ints = x => [x];",
                "    return [];",
                "}",
            ],
            [],
        ),
        (
            "lambda_block_return_inside_luavalue_method",
            [
                "private static LuaValue[] Make()",
                "{",
                "    Func<int[]> ints = () => { return [1]; };",
                "    return [];",
                "}",
            ],
            [],
        ),
        (
            "multiline_lambda_block_return_inside_luavalue_method",
            [
                "private static LuaValue[] Make()",
                "{",
                "    Func<int[]> ints = () =>",
                "    {",
                "        return [1];",
                "    };",
                "    return [];",
                "}",
            ],
            [],
        ),
        (
            "luavalue_return_after_lambda_block",
            [
                "private static LuaValue[] Make()",
                "{",
                "    Func<int[]> ints = () => { return [1]; };",
                "    return [LuaValue.Nil];",
                "}",
            ],
            ["new-luavalue-array"],
        ),
        (
            "luavalue_return_after_lambda_on_same_line",
            [
                "private static LuaValue[] Make()",
                "{",
                "    Func<int[]> ints = () => { return [1]; }; return [LuaValue.Nil];",
                "}",
            ],
            ["new-luavalue-array"],
        ),
        (
            "luavalue_return_after_lambda_inside_preceding_block",
            [
                "private static LuaValue[] Make(bool flag)",
                "{",
                "    if (flag) { Func<int[]> ints = () => {",
                "        return [1];",
                "    };",
                "    return [LuaValue.Nil];",
                "    }",
                "    return [];",
                "}",
            ],
            ["new-luavalue-array"],
        ),
        (
            "local_function_return_inside_luavalue_method",
            [
                "private static LuaValue[] Make()",
                "{",
                "    int[] Local()",
                "    {",
                "        return [1];",
                "    }",
                "    return [];",
                "}",
            ],
            [],
        ),
        (
            "luavalue_local_function_return",
            [
                "private static void Make()",
                "{",
                "    LuaValue[] Local()",
                "    {",
                "        return [LuaValue.Nil];",
                "    }",
                "}",
            ],
            ["new-luavalue-array"],
        ),
        (
            "split_local_function_arrow",
            [
                "private static void Make()",
                "{",
                "    LuaValue[] Local()",
                "        => [LuaValue.Nil];",
                "}",
            ],
            ["new-luavalue-array"],
        ),
        (
            "split_local_function_arrow_next_line",
            [
                "private static void Make()",
                "{",
                "    LuaValue[] Local() =>",
                "        [LuaValue.Nil];",
                "}",
            ],
            ["new-luavalue-array"],
        ),
        (
            "int_local_function_split_arrow",
            [
                "private static LuaValue[] Make()",
                "{",
                "    int[] Local()",
                "        => [1];",
                "    return [];",
                "}",
            ],
            [],
        ),
        (
            "expression_bodied_luavalue_property",
            [
                "private static LuaValue[] Values => [LuaValue.Nil];",
            ],
            ["new-luavalue-array"],
        ),
        (
            "empty_expression_bodied_luavalue_property",
            [
                "private static LuaValue[] Values => [];",
            ],
            [],
        ),
        (
            "expression_bodied_int_property_after_luavalue_method",
            [
                "private static LuaValue[] Make() => [];",
                "private static int[] Counts => [0];",
            ],
            [],
        ),
        (
            "nested_lambda_arrow_in_member_expression_body",
            [
                "private static LuaValue[] Make() => Convert((int x) => [x]);",
            ],
            [],
        ),
        (
            "multiline_implicit_luavalue_array",
            [
                "var values = new[]",
                "{",
                "    LuaValue.Nil,",
                "};",
            ],
            ["new-luavalue-array"],
        ),
        (
            "multiline_named_callback_context",
            [
                "callback.Invoke(",
                "    args: args,",
                "    context: new(this, callback, sourceRef));",
            ],
            ["new-script-execution-context"],
        ),
        (
            "target_typed_list_return",
            [
                "private static System.Collections.Generic.List<NovaSharp.LuaValue> Make() => new();",
            ],
            ["new-list-luavalue"],
        ),
        (
            "global_target_typed_list_return",
            [
                "private static global::System.Collections.Generic.List<global::NovaSharp.LuaValue> Make() => new();",
            ],
            ["new-list-luavalue"],
        ),
        (
            "comments_and_strings_are_ignored",
            [
                "// new LuaValue[] { LuaValue.Nil }",
                "string text = \"new List<LuaValue>()\";",
                "/* new ScriptExecutionContext(",
                "new LuaValue[] { LuaValue.Nil } */",
            ],
            [],
        ),
        (
            "verbatim_multiline_strings_are_ignored",
            [
                "string script = @\"",
                "new LuaValue[] { LuaValue.Nil };",
                "new List<LuaValue>();",
                "\";",
            ],
            [],
        ),
        (
            "interpolated_verbatim_multiline_strings_are_ignored",
            [
                "string script = $@\"",
                "new List<LuaValue>();",
                "\";",
            ],
            [],
        ),
        (
            "verbatim_strings_with_escaped_quotes_are_ignored",
            [
                "string script = @\"prefix \"\" quoted new List<LuaValue>(); \"\" suffix\";",
            ],
            [],
        ),
        (
            "raw_multiline_strings_are_ignored",
            [
                "string script = \"\"\"",
                "new LuaValue[] { LuaValue.Nil };",
                "new List<LuaValue>();",
                "\"\"\";",
            ],
            [],
        ),
        (
            "interpolated_raw_multiline_strings_are_ignored",
            [
                "string script = $$\"\"\"",
                "new List<LuaValue>();",
                "\"\"\";",
            ],
            [],
        ),
    ]

    for name, lines, expected_rule_ids in multiline_cases:
        findings, _ = analyze_lines(f"__selftest__/{name}.cs", lines, set())
        actual_rule_ids = [finding.rule.rule_id for finding in findings]
        if actual_rule_ids != expected_rule_ids:
            raise AssertionError(
                f"lint self-test failed for {name}: "
                f"expected {expected_rule_ids}, got {actual_rule_ids}"
            )


def is_allowed(
    path: str,
    symbol: str,
    rule: Rule,
    context: str,
    consumed_allowlist: set[int],
) -> tuple[int, AllowedMatch] | None:
    for index, allowed in enumerate(ALLOWLIST):
        if index in consumed_allowlist:
            continue

        if (
            allowed.rule_id == rule.rule_id
            and allowed.path == path
            and allowed.symbol == symbol
            and allowed.pattern.search(context)
        ):
            return index, allowed

    return None


def analyze_file(
    path: Path,
    consumed_allowlist: set[int],
) -> tuple[list[Finding], list[tuple[Finding, AllowedMatch]]]:
    relative_path = path.relative_to(REPO_ROOT).as_posix()
    try:
        lines = path.read_text(encoding="utf-8").splitlines()
    except OSError as ex:
        print(f"warning: could not read {relative_path}: {ex}", file=sys.stderr)
        return [], []

    return analyze_lines(relative_path, lines, consumed_allowlist)


def analyze_lines(
    relative_path: str,
    lines: list[str],
    consumed_allowlist: set[int],
) -> tuple[list[Finding], list[tuple[Finding, AllowedMatch]]]:
    findings: list[Finding] = []
    allowed_findings: list[tuple[Finding, AllowedMatch]] = []
    current_symbol = "<module>"
    current_return_type: str | None = None
    pending_callback_invoke_context = False
    callback_invoke_depth = 0
    pending_implicit_array_initializer = False
    pending_multiline_array_assignment = False
    pending_collection_expression_depth = 0
    reported_collection_expression = False
    pending_return_collection_marker = False
    pending_member_declaration = False
    pending_lambda_block = False
    lambda_scope_depths: list[int] = []
    pending_local_function_return_type: str | None = None
    pending_local_arrow_return_type: str | None = None
    local_function_scopes: list[tuple[int, str]] = []
    brace_depth = 0
    stripped_lines: list[str] = []
    inside_block_comment = False
    raw_string_quote_count = 0
    inside_verbatim_string = False

    for line in lines:
        (
            stripped_line,
            inside_block_comment,
            raw_string_quote_count,
            inside_verbatim_string,
        ) = strip_comments_and_strings(
            line,
            inside_block_comment,
            raw_string_quote_count,
            inside_verbatim_string,
        )
        stripped_lines.append(stripped_line)

    for line_index, line in enumerate(lines):
        line_number = line_index + 1
        code = stripped_lines[line_index]
        member_declaration = False
        method_match = METHOD_PATTERN.match(code)
        if method_match:
            current_symbol = method_match.group("name")
            current_return_type = method_match.group("return_type")
            member_declaration = True
        else:
            property_match = PROPERTY_PATTERN.match(code)
            if property_match:
                current_symbol = property_match.group("name")
                current_return_type = property_match.group("return_type")
                member_declaration = True

        if not code.strip():
            continue

        if pending_member_declaration:
            if code.lstrip().startswith("=>"):
                member_declaration = True
                pending_member_declaration = False
            elif "{" in code or ";" in code:
                pending_member_declaration = False

        if pending_lambda_block:
            if code.lstrip().startswith("{"):
                lambda_scope_depths.append(brace_depth + 1)
            pending_lambda_block = False

        lambda_block_start = find_lambda_block_start(code, member_declaration)
        if lambda_block_start == -1:
            pending_lambda_block = True
        elif lambda_block_start is not None:
            prefix = code[:lambda_block_start]
            lambda_scope_depths.append(
                brace_depth + 1 + prefix.count("{") - prefix.count("}")
            )

        local_function_match = None
        local_expression_return_type = None
        if not member_declaration:
            candidate = LOCAL_FUNCTION_PATTERN.match(code)
            if candidate is not None:
                candidate_return_type = candidate.group("return_type")
                first_token = candidate_return_type.split()[0].lower()
                if first_token not in LOCAL_FUNCTION_EXCLUDED_PREFIXES:
                    local_function_match = candidate

        local_expression_arrow = False
        if pending_local_function_return_type is not None:
            stripped_code = code.lstrip()
            if stripped_code.startswith("{"):
                prefix = code[: code.index("{")]
                local_function_scopes.append(
                    (
                        brace_depth + 1 + prefix.count("{") - prefix.count("}"),
                        pending_local_function_return_type,
                    )
                )
                pending_local_function_return_type = None
            elif stripped_code.startswith("=>"):
                local_expression_return_type = pending_local_function_return_type
                local_expression_arrow = True
                pending_local_function_return_type = None
            elif ";" in code:
                pending_local_function_return_type = None

        if pending_local_arrow_return_type is not None:
            if code.lstrip().startswith("["):
                local_expression_return_type = pending_local_arrow_return_type
                local_expression_arrow = True
                pending_return_collection_marker = True
            pending_local_arrow_return_type = None

        if local_function_match is not None:
            local_return_type = local_function_match.group("return_type")
            if "{" in code:
                brace_index = code.index("{")
                prefix = code[:brace_index]
                local_function_scopes.append(
                    (
                        brace_depth + 1 + prefix.count("{") - prefix.count("}"),
                        local_return_type,
                    )
                )
                local_expression_return_type = local_return_type
            elif "=>" in code:
                local_expression_return_type = local_return_type
                local_expression_arrow = True
            elif not any(token in code for token in ("{", "=>", ";")):
                pending_local_function_return_type = local_return_type

        effective_return_type = current_return_type
        if local_expression_return_type is not None:
            effective_return_type = local_expression_return_type
        elif (
            local_function_scopes
            and brace_depth >= local_function_scopes[-1][0]
        ):
            effective_return_type = local_function_scopes[-1][1]

        arrow_declaration = member_declaration or local_expression_arrow

        return_scan_code = mask_lambda_return_ranges(
            code,
            brace_depth,
            lambda_scope_depths,
            lambda_block_start,
        )

        return_marker = pending_return_collection_marker
        pending_return_collection_marker = False

        deferred_collection_start = None
        force_array_rule = False
        search_from = 0
        if pending_collection_expression_depth > 0:
            depth, content, end_index = scan_collection_expression(
                code, pending_collection_expression_depth
            )
            if (
                not reported_collection_expression
                and COLLECTION_EXPRESSION_CONTENT_PATTERN.search(content)
            ):
                force_array_rule = True
                reported_collection_expression = True
            pending_collection_expression_depth = depth
            if pending_collection_expression_depth == 0:
                reported_collection_expression = False
                search_from = end_index
            else:
                search_from = -1

        while search_from >= 0:
            collection_start = find_collection_start(
                code,
                search_from,
                effective_return_type,
                arrow_declaration,
                return_marker,
                pending_multiline_array_assignment,
                return_scan_code=return_scan_code,
            )
            if collection_start is None:
                break

            depth, content, end_index = scan_collection_expression(
                code[collection_start:], 1
            )
            if depth > 0:
                deferred_collection_start = collection_start
                pending_collection_expression_depth = depth
            if COLLECTION_EXPRESSION_CONTENT_PATTERN.search(content):
                force_array_rule = True
                reported_collection_expression = depth > 0
            elif depth > 0:
                reported_collection_expression = False

            if depth > 0:
                break
            search_from = collection_start + end_index

        context = normalize_context(stripped_lines, line_index)
        for rule in matching_rules(
            code,
            effective_return_type,
            pending_callback_invoke_context,
            callback_invoke_depth > 0,
            pending_implicit_array_initializer,
            pending_multiline_array_assignment,
            deferred_collection_start,
            force_array_rule,
            arrow_declaration,
            True,
            return_scan_code,
        ):
            finding = Finding(relative_path, line_number, current_symbol, rule, line.strip())
            allowed_match = is_allowed(
                relative_path,
                current_symbol,
                rule,
                context,
                consumed_allowlist,
            )
            if allowed_match is not None:
                allowed_index, allowed = allowed_match
                consumed_allowlist.add(allowed_index)
                allowed_findings.append((finding, allowed))
            else:
                findings.append(finding)
            break

        pending_callback_invoke_context = CALLBACK_INVOKE_START_PATTERN.search(code) is not None
        callback_invoke_depth = update_callback_invoke_depth(callback_invoke_depth, code)
        pending_implicit_array_initializer = update_pending_implicit_array_initializer(
            pending_implicit_array_initializer,
            code,
        )
        pending_multiline_array_assignment = update_pending_multiline_array_assignment(
            pending_multiline_array_assignment,
            code,
        )
        if local_expression_arrow and code.rstrip().endswith("=>"):
            pending_local_arrow_return_type = local_expression_return_type
            pending_return_collection_marker = True

        pending_return_collection_marker = pending_return_collection_marker or (
            return_scan_code.rstrip().endswith("return")
            or (
                member_declaration
                and code.rstrip().endswith("=>")
                and code.count("=>") == 1
            )
        )

        if member_declaration and not any(token in code for token in ("=>", "{", ";")):
            pending_member_declaration = True
        elif any(token in code for token in ("=>", "{", ";")):
            pending_member_declaration = False

        brace_depth += code.count("{") - code.count("}")
        while lambda_scope_depths and brace_depth < lambda_scope_depths[-1]:
            lambda_scope_depths.pop()
        while (
            local_function_scopes
            and brace_depth < local_function_scopes[-1][0]
        ):
            local_function_scopes.pop()

    return findings, allowed_findings


def find_target_files() -> list[Path]:
    files: set[Path] = set()
    for target in TARGET_FILE_GLOBS:
        matches = list(REPO_ROOT.glob(target))
        if matches:
            for match in matches:
                if match.is_file():
                    files.add(match)
        else:
            path = REPO_ROOT / target
            if path.is_file():
                files.add(path)

    return sorted(files)


def emit_ci_annotation(finding: Finding) -> None:
    if not is_ci():
        return

    message = finding.rule.description.replace("\n", " ")
    print(f"::error file={finding.path},line={finding.line_number}::{message}")


def print_report(
    findings: list[Finding],
    allowed_findings: list[tuple[Finding, AllowedMatch]],
    unused_allowlist: list[AllowedMatch],
    detailed: bool,
) -> None:
    print("VM hot-path allocation lint report")
    print("=" * 40)

    if findings:
        print()
        print("Violations:")
        for finding in findings:
            print(
                f"{finding.path}:{finding.line_number}: {finding.rule.rule_id}: "
                f"{finding.rule.description}"
            )
            print(f"  symbol: {finding.symbol}")
            print(f"  code: {finding.line}")
            emit_ci_annotation(finding)

    if detailed and allowed_findings:
        print()
        print("Allowlisted current allocations:")
        for finding, allowed in allowed_findings:
            print(
                f"{finding.path}:{finding.line_number}: {finding.rule.rule_id}: "
                f"{finding.symbol}"
            )
            print(f"  reason: {allowed.reason}")

    if unused_allowlist:
        print()
        print("Stale allowlist entries:")
        for allowed in unused_allowlist:
            print(f"{allowed.path}: {allowed.rule_id}: {allowed.symbol}")
            print(f"  reason: {allowed.reason}")

    print()
    if findings or unused_allowlist:
        if findings:
            print(f"Found {len(findings)} non-allowlisted VM hot-path allocation pattern(s).")
        if unused_allowlist:
            print(
                f"Found {len(unused_allowlist)} stale VM allocation allowlist entries; remove or update them."
            )
    else:
        print(
            f"[OK] No non-allowlisted VM hot-path allocation patterns found "
            f"({len(allowed_findings)} current allocation pattern(s) are explicitly allowlisted)."
        )


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Reject new allocation patterns in VM opcode and Lua-call hot paths."
    )
    parser.add_argument(
        "--detailed",
        action="store_true",
        help="Print allowlisted current allocations and their reasons.",
    )
    return parser.parse_args()


def main() -> int:
    args = parse_args()
    run_self_tests()
    findings: list[Finding] = []
    allowed_findings: list[tuple[Finding, AllowedMatch]] = []
    consumed_allowlist: set[int] = set()

    for path in find_target_files():
        file_findings, file_allowed = analyze_file(path, consumed_allowlist)
        findings.extend(file_findings)
        allowed_findings.extend(file_allowed)

    unused_allowlist = [
        allowed for index, allowed in enumerate(ALLOWLIST) if index not in consumed_allowlist
    ]
    print_report(findings, allowed_findings, unused_allowlist, args.detailed)
    return 1 if findings or unused_allowlist else 0


if __name__ == "__main__":
    raise SystemExit(main())
