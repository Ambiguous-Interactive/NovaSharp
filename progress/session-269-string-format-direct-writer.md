# Session 269 — A direct `string.format` writer

Issues: [#385](https://github.com/Ambiguous-Interactive/NovaSharp/issues/385)
(`string.format` allocations), [#387](https://github.com/Ambiguous-Interactive/NovaSharp/issues/387)
(`%c` crash past `pcall`), and [#383](https://github.com/Ambiguous-Interactive/NovaSharp/issues/383)
(`#` flag on float conversions). New issue:
[#391](https://github.com/Ambiguous-Interactive/NovaSharp/issues/391) (`%p` on 5.4+).

## Inventory and baseline

The GitHub MCP `list_issues` call returned 100 open issues, then 21 on a second
page whose `hasNextPage` was false: 121 in all. There were no open pull
requests, so no dependency or draft PRs were waiting. `main` at `ab8a72bb` was
green: Tests, Benchmarks, CSharpier, and pages passed on push.

The session goal named performance, architecture, and Unity compatibility.
Deleting the reflection machinery (#339 step 3) touches 12,000 lines and 43
test files, which does not fit one session. `string.format` does: game HUD code
formats text every frame, and each call allocated about 1 KB of garbage. That
is steady pressure on Unity's non-moving Boehm GC.

## Slice

- **`string.format` writes straight into one pooled builder.**
  `CoreLib/StringLib/LuaStringFormat.cs` replaces KopiLua's `str_format`, which
  ran on the emulated `LuaState`. For each directive, the old code:
  1. built the directive in a `char[]`;
  2. turned it into a `string`;
  3. boxed the argument;
  4. formatted it with `Tools.StringFormat`, a sprintf emulation over `object`
     that used .NET composite format strings;
  5. copied the result into a second `char[]`;
  6. turned that back into a `string`.

  The new code instead:
  - reads the call's argument view directly;
  - scans each directive into a `FormatSpec` struct;
  - formats `long`, `ulong`, `double`, and strings into stack buffers, using
    `double.TryFormat` for decimal digits;
  - appends to a ZString builder.

  Numeric conversions and string arguments allocate only the result string.
  `%s` of a non-string, and `%q` of a Lua 5.1/5.2 number, first build one
  temporary string.
- **The scanner and checks follow each version's `lstrlib.c`.** Lua 5.1–5.3 use
  `scanformat`. Lua 5.4+ use `getformat` plus each conversion's `checkformat`,
  so `%5.c`, `%#c`, `%05s`, and `%1-d` give `invalid conversion specification`,
  and unknown conversions name the whole directive.
- **C semantics, version by version.** Each of these differed from reference on `main`:
  - `%c` writes the low byte of its code. `string.format('%c', -1)` threw an
    `OverflowException` that escaped `pcall` on every version (#387). Lua 5.3+
    require an integer.
  - The `#` flag keeps the point and `%g` trailing zeros, as in `%#g`,
    `%#.0f`, and `%#.0e` (#383).
  - NaN prints as `nan`/`-nan` by its sign bit. It used to print .NET's `NaN`.
  - NUL bytes:
    - Lua 5.1 drops an item's bytes from its first NUL, as its `strlen` does.
    - Lua 5.2 keeps `%c`'s NUL. Its `%s` stops at a NUL, as `sprintf` does.
    - Lua 5.3+ keep a bare `%s` whole and reject a NUL under modifiers with
      `string contains zeros`.
    - On `main`, every version cut every item at its first NUL.
  - Lua 5.1 and 5.2 convert floats for `%d`/`%x` as x86-64 C casts do, so
    `%d` of `2^63` is `-9223372036854775808`. Lua 5.2 raises its
    `not a (non-negative) number in proper range` errors when the cast changes
    the value.
  - `%q`:
    - Lua 5.1 escapes only CR and NUL among control characters.
    - Lua 5.2+ escape DEL as well as bytes below 32.
    - Lua 5.3+ write number, nil, and boolean literals, such as
      `0x1.5555555555555p-2`, `1e9999`, and `0x8000000000000000`.
    - Lua 5.3+ reject other types with `value has no literal form`.
  - `%a` rounds half to even, keeps a carry in the leading digit
    (`0x2.0p+0`), and writes subnormals as `0x0.hhhp-1022`, as glibc does.
- **Deleted code.**
  - KopiLua's `str_format` and its helpers: `Scanformat`, `Addquoted`, the hex
    float and infinity formatters, and the per-thread `form`/`buff` arrays.
  - `LuaBaseCLib.StringFormat`.
  - All of `Tools.cs`, which had no other runtime caller.
  - The tests of those helpers: `LuaStateInteropToolsTUnitTests` and nine
    `LuaBaseTUnitTests` sprintf cases. They tested positional `$`, `%n`,
    `%p`, `'`, and `h`/`l` modifiers, which Lua cannot reach.

  The runtime loses 1,200 lines.

## Measurements

Same machine, Release, `main` at `ab8a72bb` in a worktree against this branch.
Allocation figures are bytes per call over 512 calls, from `scratch/AllocProbe`.

| Probe | `main` | This branch |
| --- | ---: | ---: |
| `string.format('%04d:%0.3f:%s', i, i / 3, 'bench')` | 1,731 B | 59 B |
| `string.format('%d:%s', i, 'bench')` | 975 B | 40 B |
| `string.format('%04d', i)` | 823 B | 32 B |
| `string.format('%0.3f', i / 3)` | 742 B | 39 B |
| `string.format('%s', 'bench')` | 488 B | 32 B |
| `string.format('abc')` | 232 B | 32 B |
| `string.format('%5.1f%%', i / 7)` | 704 B | 40 B |
| `string.format('%-8s\|%08.3f', 'hp', i * 1.5)` | 1,367 B | 56 B |

Each branch figure is the result string alone.

CPU, from `scratch/CpuProbe` with the pinned A/B protocol
([CPU A/B probes](../docs/Performance.md#cpu-ab-probes)):
`DOTNET_TieredCompilation=0 taskset -c 2,3`, five rounds of 0.6 s, two
alternating passes per build. The table gives the best round.

| Scenario | `main` | This branch |
| --- | ---: | ---: |
| `StringFormat` | 758.5 µs, 886,752 B/run | 498.1 µs (−34%), 30,376 B/run |
| 512 × `'%04d:%0.3f:%s'` | 753.6 µs | 458.0 µs (−39%) |
| 512 × `'%d:%s'` | 411.9 µs | 278.1 µs (−32%) |
| `StringPatternOps` | 402.2 µs | 406.5 µs |
| `StringConcatChains` | 46.6 µs | 47.6 µs |

The last two do not call `string.format`. They stayed within the host's
run-to-run spread.

The `StringFormat` gate in `AllocationBaselineTUnitTests` now measures 48 B/op,
the result string, against a 64 B budget. It measured 992 B/op against a
1,536 B budget before.

## Verification

- **Differential matrix.** A generated script formats 14 flag sets × 5 widths
  × 8 precisions × 16 conversions against 43 values (integers, floats, ties,
  subnormals, infinities, NaNs, strings with NUL, booleans). It also runs 51
  malformed or edge directives. Every cell compares the result or the error
  text. Reference 5.1 names the function `'?'` under `pcall` and reference
  5.2+ name it `'string.format'` (#124), so the error names are normalized.

  | Version | Cells | `main` mismatches (without `%c`) | Branch mismatches |
  | --- | ---: | ---: | ---: |
  | 5.1 | 367,610 | 42,435 | 0 |
  | 5.2 | 367,610 | 57,567 | 0 |
  | 5.3 | 394,490 | 48,398 | 0 |
  | 5.4 | 394,490 | 64,421 | 4 (`%p`, #391) |
  | 5.5 | 394,490 | 64,421 | 4 (`%p`, #391) |

  `main` could not run the full matrix at all: its first `%c` of a negative
  number ended the process. Its counts come from the same matrix with `%c`
  removed. Its largest mismatch groups were `%g`/`%G` (default precision and
  exponent rules), the unsigned conversions, `%s` NUL handling, and NaN.
- **Regression tests.** `StringFormatConversionTUnitTests` has eight tests
  whose expectations are reference output for each version, generated from the
  captured reference runs. All eight fail on `main`.
  - `%c` byte wrapping;
  - the `#` flag;
  - non-finite values;
  - embedded NUL;
  - integer conversion of floats;
  - `%q` literals;
  - `%a` rounding and subnormals;
  - malformed-directive messages.

  Their fixtures were extracted to the corpus. The extractor tagged them `none`,
  `novasharp-only`, or `5.1`, because it reads `Lua51 =>` switch arms, `|`
  inside strings, and `[^ -~]` as version hints (#223). Their tags were set by
  hand to `all`, and to `5.2+` for `%a`.
- **Fixture comparison.** `run-lua-fixtures-fast.sh` and
  `compare-lua-outputs.py --enforce` pass on 5.1, 5.2, 5.3, and 5.5. On 5.4 the
  only mismatches are `OperationsUseVersionedIndexingAndLength` and
  `GenericForClosingValueFollowsLexicalExitOrder`, where the local reference
  `lua5.4` (5.4.4) fails and CI's 5.4.7 passes, as in sessions 267 and 268.
- **Existing tests updated to reference.**
  - `FormatHexWithNegativeInteger` now expects Lua 5.2's range error. Its
    fixture prints the result, so it is compared, and replaces a stale one.
  - `FormatNaNControlsPreserveSpelling` expects `nan`/`NAN` with either sign.
    `0/0` is negative on x86-64 and positive on ARM64.
  - `FormatQEscapesControlCharacters` and `FormatQMixedContentString` now
    follow 5.1's escapes.

## Adversarial review

An independent reviewer compared about 65,000 generated cases against
reference 5.1–5.5:

- random float formats up to precision 99;
- `%a` at every precision;
- 10,000 random directives;
- integer modes;
- `%q` over all 256 bytes;
- `__tostring` cases.

It found:

- **Lua 5.2 `%c` above 2^31.** Reference 5.2 converts to a 64-bit `lua_Integer`
  and keeps the low 32 bits. The branch clamped straight to `int`, so
  `%c` of `2^31 + 65` gave byte 0 instead of 65. Fixed, and
  `FormatCharacterConversionWrapsToAByte` now returns these cases.
- **Fixtures that only x86-64 Linux reproduces.** The `lua-comparison` job
  enforces on macOS arm64 and Windows MSVC as well. Before Lua 5.3, the casts
  of out-of-range floats are undefined in C:
  - arm64 saturates them;
  - Windows `long` is 32 bits, so 5.1 prints `ffffffff` for `%x` of -1.

  The sign of `0/0` and the spelling of NaN also vary by platform, and C leaves
  the leading digit of `%a` and its subnormal form to the library. These cases
  are now returned to the C# test rather than printed, as the existing `%a`
  fixtures already did. The printed parts use only behavior that C defines.
  The NaN padding check formats both signs and sorts them, so it passes
  whichever sign the host gives `0/0`.
- **PR CI on macOS and Windows found two more.**
  - Before Lua 5.4, `%05s` printed `00001` on macOS and Windows, because C
    leaves the `0` flag undefined for `%s`. It is now returned, not printed.
  - The Windows reference builds Lua 5.3+ as C89. Its `%a` fallback rejects
    modifiers, so the `%a` test now calls through `pcall`.

  The reviewer flagged the same two, independently.
- **The allocation gate on macOS arm64.** `StringFormat` measured 176 B/op on
  5.2 and 5.3. That is 512 × 48 B plus one 65,560 B array, the
  `char[32768]` that `ZStringBuilder.Create()` rents from
  `ArrayPool<char>.Shared`. Each gen-2 collection schedules the pool's trim on
  the finalizer thread, and under high memory pressure the trim drops every
  thread's cached arrays. The harness's second blocking collection had no wait
  after it, so a late trim could land inside the window. It now waits.
  This is one mechanism behind
  [#386](https://github.com/Ambiguous-Interactive/NovaSharp/issues/386).
  A 256 MB or 128 MB heap limit did not reproduce it locally. The reviewer did
  reproduce it with a standalone probe of the same collect, wait, collect,
  warm up, and measure sequence under `DOTNET_GCHighMemPercent=1`:

  | Run under high pressure | Windows charged 65,560 B |
  | --- | ---: |
  | Without the final wait, first run | 5 of 400 |
  | Without the final wait, second run | 14 of 400 |
  | With the final wait, both runs | 0 of 400 |

  At normal pressure, no window was charged either way. A gen-2 collection
  inside the window could still trigger a trim. If the failure recurs, take
  the minimum of several windows.
- **Two crashes past `pcall` that `main` shares.** A non-callable `__tostring`
  escapes `pcall(tostring, x)` ([#392](https://github.com/Ambiguous-Interactive/NovaSharp/issues/392)),
  and a `__tostring` that calls `string.format('%s', self)` overflows the .NET
  stack ([#393](https://github.com/Ambiguous-Interactive/NovaSharp/issues/393)).
  Both sit in VM re-entry paths outside `string.format`.
- **glibc's own `%#g` rounding.** Suppose rounding alone carries a fixed-style
  value up to exponent P, as with `%#.3g` of `999.9`. Then glibc keeps no
  fraction digits and prints `1.e+03`, where the C standard prints
  `1.00e+03`. The matrix had no such carry. Both PR review bots also flagged
  it, and reference Lua on Linux is the oracle, so the writer now follows
  glibc. Those cases are returned, not printed, because other libraries may
  follow the standard. A 22-case probe matches reference 5.4. The reviewer's
  float harnesses (15,000 random formats, `%a` at every precision, and 5,832
  matrix cells) show 0 differences on 5.1 and 5.4. The reviewer then ran a 61,074-case
  carry-boundary fuzz on each of 5.1–5.5 and a 10,937-case large-value probe.
  Neither showed a difference in `string.format`.
- **Pre-existing gaps.**
  - Hex and long numeral strings as number arguments (`'0x10'` for `%d`),
    which all of CoreLib shares
    ([#395](https://github.com/Ambiguous-Interactive/NovaSharp/issues/395)).
  - Method-call argument numbers (#124).
  - `__name` in `%s` on 5.3+.
- **Extra allocations.** `%s` of a number and `%q` of a 5.1/5.2 number still
  build one temporary string each.

## Pull request

[#394](https://github.com/Ambiguous-Interactive/NovaSharp/pull/394).

- **CI.** At e4c8396d, every check passed: 23 `Tests` jobs (one skipped),
  including `dotnet-tests` and `lua-comparison` 5.1–5.5 on Linux, macOS, and
  Windows, plus Benchmarks and CSharpier.
- **Bot review.** CodeRabbit and the OpenAI review raised 16 threads:
  - Fixed: `%#g` glibc carries, the allocation claim, NaN checks for both
    signs, and `%c` cases for #387.
  - Filed: [#395](https://github.com/Ambiguous-Interactive/NovaSharp/issues/395)
    for the numeral-string coercion all of CoreLib shares.
  - Declined with reference evidence:
    - per-host `long` width and CPU casts, so that scripts format the same
      text on every host;
    - printing `%a`;
    - checking `%a`'s argument before its spec, which reference does not do.

  CodeRabbit's stale change request was dismissed with links to the fixes.
- **Independent review.** The adversarial reviewer approved
  e6f75235 and cfb3959a.

## Follow-ups

- [#391](https://github.com/Ambiguous-Interactive/NovaSharp/issues/391): the
  Lua 5.4 `%p` conversion.
- Exact digits for `%.17g` and `%.20f` rely on `double.TryFormat`, which is
  exact on CoreCLR. Mono and IL2CPP still need a spot check. A comment on
  [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294) adds the
  case.
- `gsub`/`find`/`match` still run on the emulated `LuaState`, `CharPtr`, and a
  per-call `LuaLBuffer`. They are the next A6 string target in PLAN.md.
