# Session 258 — `string.pack`/`unpack` integer fidelity

Issues: [#308](https://github.com/Ambiguous-Interactive/NovaSharp/issues/308).
Related: [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108),
[#223](https://github.com/Ambiguous-Interactive/NovaSharp/issues/223).

## Inventory and baseline

`gh issue list --state open --limit 100` returned 73 non-PR issues with no `Link`
pagination header, so pagination is exhausted on the first request (page size 100).
`gh pr list --state open` returned no pull requests. Latest `main` commit
`f5fd7c75` was green for Tests, Benchmarks, CSharpier, and Pages.

Gameplay-impact ranking keeps Lua-visible data corruption first, then host API
shape, Unity compatibility, and throughput. `string.pack`/`unpack` is the binary
serialization surface games use for save files, network packets, and asset blobs;
`#308` reports silent integer-to-float subtype loss plus a CLR exception escaping
into script code. Frame-lifecycle work from
[#307](https://github.com/Ambiguous-Interactive/NovaSharp/issues/307) was measured
first and deferred: bisecting `CallStackItem.Reset` fields, the local-scope clear,
the processor-local retention lock, and the entire `Reset` call moved `fib(30)`
by at most ~1% (378→377 ms), so the remaining A5 gap is not in frame reset.

## Reference behaviour

`lstrlib.c` (`unpackint`/`packint`) reads and writes integers as exact
two's-complement bit patterns and only range-checks fields narrower than
`lua_Integer`:

- Every integer format (`b B h H l L j J T i[n] I[n]`) yields the **integer**
  subtype, including `j`/`J`/`l`/`L`/`T`/`I8` at `math.maxinteger`.
- Full-width signed and unsigned fields accept negative values:
  `string.pack("J", -1)` is eight `FF` bytes and unpacks to `-1`.
- Unsigned fields narrower than 8 bytes reject negatives (`"unsigned overflow"`);
  signed fields narrower than 8 bytes reject out-of-range values
  (`"integer overflow"`).
- Fields wider than 8 bytes must be a pure sign/zero extension in every extra
  octet, otherwise `unpack` reports
  `"<n>-byte integer does not fit into Lua Integer"`.
- `string.pack("i16", -1)` sign-extends every extra octet; `"I16"` zero-extends.

Measured against `lua5.3`, `lua5.4`, and `lua5.5` on this host.

## Slice

`StringPackModule` now shares one integer path:

- `PackInteger`/`ValidatePackRange` apply Lua's exact signed/unsigned limits and
  only for widths below `lua_Integer`.
- `WriteInteger` writes the low 64 bits as an unsigned shift and sign-extends the
  extra octets for signed formats wider than a Lua integer.
- `CreateUnpackedInteger`/`ReadUnpackedInteger` return `LuaValue.FromInteger`
  for every integer format, sign-extend narrow signed fields, and enforce the
  extension-octet rule for wide fields.
- `ReadLengthPrefix` prevents the `s` length prefix from wrapping into a
  negative `int` and leaking `ArgumentOutOfRangeException` from `Substring`.
- Format parsing now matches `getnum`/`getdetails`: explicit zero widths are
  rejected for `i`/`I`/`s`/`!`, `c0` stays legal, `X` validates its source option
  (including rejecting `c`), and alignments must be powers of two.
- Lua 5.3 accepts an unterminated `z` value (reads to the end of the data); Lua
  5.4+ keeps reporting `unfinished string for format 'z'`, and both validate the
  cursor before searching so repeated `z` fields cannot leak a CLR exception.
- Argument errors use reference Lua's wording and name the *current* argument
  (`got nil` for `luaL_check*`, `bad argument #N to 'pack' (...)` for range and
  string failures, `missing size for format option 'c'`, `data string too short`,
  `unfinished string for format 'z'`).
- Numerals follow `getnum`: Lua 5.3/5.4 stop at `(INT_MAX - 9) / 10` and leave
  trailing digits as format options, Lua 5.5 accumulates into the `long` range,
  and `packsize` returns an integer total with a `format result too large`
  overflow guard.
- `CheckAvailable` compares against the remaining length instead of adding, so a
  `2^31-1` `s4` prefix reports `data string too short` rather than overflowing.
- Native `long`/`size_t` stay 64-bit on every host (documented in
  `StringPackModule`); the fixtures therefore assert only fixed-width formats.

## Verification

- Red→green: the four new TUnit tests reported **12 failures** on unmodified
  `f5fd7c75` and pass on the branch.
- `./scripts/test/quick.sh` — **16,887 passed, 0 failed**.
- Focused `StringPackModule` — 84/84 across Lua 5.3/5.4/5.5.
- Lua corpus with reference interpreters and `--enforce` semantics:
  - 5.1: 1,075 match / 237 both-error / **0 mismatch**
  - 5.2: 865 / 179 / **0**
  - 5.3: 1,057 / 293 / **0**
  - 5.4: 1,179 / 302 / 2 — the two pre-existing local-reference cases
    (`TableLibraryIndexedAccessTUnitTests`, `ValueSlotSemanticsTUnitTests`)
    reproduce identically on unmodified `main`.
  - 5.5: 1,232 / 314 / **0**
  On 5.4 the baseline had **5** mismatches and 302 NovaSharp passes; the branch
  removes three of those mismatches and adds four passing fixtures.
- The four new fixtures pass under reference Lua 5.3/5.4/5.5 and NovaSharp
  5.3/5.4/5.5 with identical output and exit code 0.
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity package
  built.
- `python3 scripts/quality/test_build_gates.py` — 15/15.
- `python3 tools/test_lua_fixture_metadata.py` — 6/6.
- `dotnet tool run csharpier check .` — 868 files clean.

## Remaining

- Lua 5.3's wrapped `s` length prefix (`0xFFFFFFFFFFFFFFFF`) reproduces the
  reference `memory allocation error: block too big`; 5.4+ keeps
  `bad argument #2 to 'unpack' (data string too short)`.
- Lua 5.5 renders an out-of-range width as `integral size (-2147483648)`
  because the reference casts `size_t` through `int`; NovaSharp reports the
  true value (`integral size (2147483648)`). The error kind and limits match.
- The A5 frame-lifecycle experiment from #307 is not the remaining throughput
  cost; packed instruction/chunk storage (A2) remains the next measured step.

## Deferred

`PLAN.md` was not changed in this PR: its queue edits are kept here instead so
the session PR stays scoped to the runtime fix. Session 258's measured result is
that `CallStackItem.Reset` and the retention lock move `fib(30)` by at most ~1%,
so A2 packed instruction/chunk storage is the next measured A5 step rather than
the rejected full inline-frame experiment. The corpus extractor heuristics listed
below also belong in a future PLAN refresh.

## Follow-ups

- [#300](https://github.com/Ambiguous-Interactive/NovaSharp/issues/300) and
  [#223](https://github.com/Ambiguous-Interactive/NovaSharp/issues/223): the
  extractor still infers `@expects-error`/`@novasharp-only` from unrelated
  context. Two new fixtures needed curated header edits before regeneration.
- [#99](https://github.com/Ambiguous-Interactive/NovaSharp/issues/99): the
  injected-variable heuristic matched the single-letter local `s` in a new
  fixture.
