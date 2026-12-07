# Session 267 — Reflection-free runtime userdata and Lua-exact file reads

Issues: [#339](https://github.com/Ambiguous-Interactive/NovaSharp/issues/339)
(step 2: runtime-owned userdata) and
[#175](https://github.com/Ambiguous-Interactive/NovaSharp/issues/175)
(line iterators and read formats). The review loop also found and fixed a
pattern-matching bug on `main`, listed as an upstream backlog item in the
issue audit.

Pull request: [#375](https://github.com/Ambiguous-Interactive/NovaSharp/pull/375).

## Inventory and baseline

The GitHub MCP `list_issues` call returned 100 open issues across pages that
ended with an empty page, so pagination was exhausted even though a full page
equalled the page size. There were no open pull requests, so no dependency or
draft PRs were waiting. `main` at `74603937` was green.

The branch carried the previous session's uncommitted start on #339: a
hand-written `FileUserDataDescriptor` with shared per-script file methods, and
opaque descriptors for `dynamic` expressions and JSON null. This session
finished that work and fixed the `read`/`lines` divergences it exposed.

## Slice

- **Runtime-owned userdata bypass the reflection registry.** `io` file
  handles use `FileUserDataDescriptor`: one set of method functions per
  script, which take the file from argument 1 (`f.write(g, s)` writes to `g`,
  `f.write == g.write`), a Lua `FILE* expected` error for other receivers,
  `__close`, and `tostring` text. There is still no file metatable (#212).
  Prepared `dynamic` expressions and JSON null use
  `OpaqueUserDataDescriptor`, which behaves like userdata without a metatable.
  `EnumerableWrapper` and `EventFacade` carry static descriptors.
  `UserData`'s static constructor no longer registers any type, and
  `AnonWrapper` is deleted. JSON null no longer exposes the reflection-only
  `IsNull()` member; `json.isnull(v)` is the check.
- **`read` follows reference `g_read`.** Formats follow the version: 5.1 and
  5.2 require the leading `*` (`invalid option` without it), 5.3+ make it
  optional, `L` exists from 5.2, and unknown formats raise `invalid format`.
  Previously 5.3+ rejected `n`, `l`, `L`, and `a`. Reading stops at the first
  failed format, which returns nil, so `read('*n', '*n', '*l')` on `12 abc`
  returns `12, nil` rather than three values. A failed number keeps what it
  consumed, and `read(0)` tests for end of file. Counts truncate toward zero
  on 5.1 and 5.2 and must be integers from 5.3; a negative count reads to the
  end on 5.1 and raises that version's allocator error from 5.2. `*L` keeps
  an unterminated last line unchanged instead of appending `\n`. Numbers stop
  where `read_number` stops: C `isspace` only, decimal digits in a hex
  exponent, and from 5.3 a 200-character limit. A non-string format is an
  `invalid option` on 5.1 and 5.2.
- **Files not opened for the operation fail like reference.** Reading a
  write-only file and writing a read-only one threw an unhandled
  `NullReferenceException` that escaped `pcall` (the write case also on
  `main`). Both now return what reference Lua returns on Linux,
  `nil, "Bad file descriptor", 9` (plus the bytes written for a 5.5 write),
  and a line iterator raises the message. `*a` still counts as a success, so
  later formats are checked. On 5.1/5.2, glibc's `fscanf` fails `*n` without
  setting the error flag, so that read returns only `nil` and the 5.2 line
  iterator ends. The message and number come from the C library (MSVC's
  leaves errno unset on reads). Writes still check every argument, except on
  5.5, which stops at the first failed write.
- **Argument checks follow the version.** `lines` rejects more than 17
  formats on 5.2 and 250 from 5.3. A method called on a non-file reports
  `calling 'read' on bad self`. `seek` offsets and `setvbuf` sizes truncate on
  5.1, and offsets must be integers from 5.2. `io.lines` on a missing file
  reports `cannot open file 'x' (No such file or directory)` from 5.2 and a
  bad argument on 5.1, and `io.open` reports a missing directory as a missing
  file. `io.input`, `io.output`, and `io.close` check their argument as
  `tofile` does: a closed file fails, other values are `FILE* expected`, and
  `io.close(nil)` is a bad argument. A numeric file name converts as
  `tostring` does (`8`, not `8.0`, on 5.1/5.2), and `io.flush` ignores its
  arguments.
- **Patterns limit recursion depth, not steps.** KopiLua's `match` never gave
  back the depth it took, so any pattern that backtracked through about 200
  characters failed with `pattern too complex` on every version, including
  the trim idiom `^%s*(.-)%s*$` and `(.-),`. It now restores the depth as
  Lua 5.2+ do, and skips a `*` or `-` item that matches nothing without
  recursing, as reference 5.2+ does for every optional item, so only nesting 200
  calls deep fails. Lua 5.1 has no limit;
  NovaSharp keeps it there because a .NET stack overflow cannot be caught.
  A `gmatch`/`gsub`/`find`/`match` loop timed the same before and after.
- **`lines` returns one lazy function** (#175). `io.lines()` and
  `file:lines()` returned a callable userdata plus two values over an eagerly
  read list, and ignored formats. `FileLineIterator` now reads per call with
  the formats (from 5.2; 5.1 ignores them), returns no values at end of file,
  closes only a file it opened, raises `file is already closed` after a
  close, and reports format errors from the `for iterator`. `io.lines(name)`
  returns the file as the generic `for`'s closing value on 5.4+, so `break`
  closes it. Lua 5.1 rejects an explicit `io.lines(nil)` with
  `FILE* expected, got nil`.

## Measurements

Same machine, `main` worktree at `74603937` against this branch, Release.

| Metric | `main` | This branch |
| --- | ---: | ---: |
| Runtime DLL (`netstandard2.1`) | 882,688 B | 887,296 B |
| `new Script(Lua54, Complete)` retained | 71,926 B | 71,934 B |
| `new Script(Lua54, Complete)` allocated | 120,222 B | 105,633 B |

Retained and allocated bytes come from
`ScriptConstructionRetainsLessThanTheA5Budget` with its budget temporarily set
to 1 B so it prints them; three runs each were identical. The 8 retained bytes
are the per-script file-method array. The DLL grew 4.5 KB: the hand-written
descriptor, iterator, format parser, and version-specific argument checks
outweigh the deleted wrapper. The
size win in #339 comes from deleting the reflection machinery itself, which
nothing in the runtime now needs for its own userdata.
`build-unity-package.sh` passed before and after the review fixes; the
interpreter DLL is the only package file that changed. The review fixes left
retained and allocated bytes unchanged, and the third round's fixes left the
DLL size unchanged.

## Verification

- Red on `main` (its CLI against the reference-captured scripts, 5.1 and
  5.4): the format-spelling script fails before printing (`File callback
  target is unavailable` from `f.read(f, ...)`); stop-at-failure printed
  `3,12,nil, abc 1,+ ...`; `io.lines()` returned `userdata;3` and rejected
  `io.lines(nil, '*n')` with `string expected, got nil`; the borrowed-iterator
  script did not finish within 15 s; and the break/error script printed
  `attempt to pcall a non-function` where 5.4 reports `invalid format`.
- `IoReadFormatsTUnitTests`: five data-driven tests on every version whose
  expected strings are reference Lua 5.1–5.5 output, each with an extracted
  fixture tagged `5.1+`.
- Tests that pinned non-reference behaviour now match reference: `*L` and
  `lines` formats on 5.1, failed-number rewinding, `invalid format` for
  `*z`, and the detached-method test (`f.write(f, ...)` instead of bound
  methods).
- `UserDataTUnitTests.RuntimeUserDataUsesDescriptorsOutsideTheRegistry` and
  `FileUserDataDescriptorTUnitTests` check the descriptors and that no runtime
  type is registered. `FileMethodLookupsAndWritesDoNotAllocate` holds method
  lookup plus `f:write('')` under 1 B per iteration.
- The first commit (non-io userdata) builds alone and passes the Json,
  Dynamic, Enumerable, Event, UserData, and Io classes.
- Full quick suite: 17,006 of 17,006 passed at the docs commit, 17,031 of
  17,031 after the first review's fixes, 17,046 of 17,046 after the second
  round, and 17,056 of 17,056 after the third and fourth.
- The pattern test fails 5 of 5 without either KopiLua change. Before the third
  round's io fixes, the CLI showed every divergence its new tests cover.
- Review fixes: every probe script matched reference Lua 5.1–5.5 before it
  became a test. `FilesThatCannotBeWrittenReportErrors` crashes the commit
  before the fixes with an unhandled `NullReferenceException`.
- Reference comparison of every fixture on 5.1–5.5 (local `lua5.4` is 5.4.4):
  no mismatch from this change. Two 5.4 mismatches,
  `OperationsUseVersionedIndexingAndLength` and
  `GenericForClosingValueFollowsLexicalExitOrder`, give identical NovaSharp
  output on `main` and come from 5.4.4 versus CI's 5.4.7. The both-error
  ratchet changed only for `io.stdin[1] = 42` and `io.stdout[1] = 42`: `main`
  reported `attempt to index a number value`, and the branch names a
  `userdata` (5.1/5.2) or `FILE*` (5.3+) value as reference does. The ratchet
  update touches only those ten entries. After the review fixes the same
  comparison gave the same two 5.4 mismatches and nothing else, and the
  ratchet was unchanged (1,320 entries). The second round gave the same
  result over 2,703 fixtures, and the third over 2,705.

## Adversarial review

A zero-knowledge verifier and an adversarial reviewer each received the
neutral handoff for `3426050b`. They ran in parallel, so the reviewer did not
see the verifier's evidence first; that limits their independence. Both
returned `REQUEST_CHANGES`. Every reproducible finding in the touched code was
fixed with reference-captured tests:

- Reading a write-only file crashed the process (above), and writing a
  read-only one did the same; both found by probing after the review.
- Count truncation and negative counts on 5.1–5.5, non-string formats on 5.1
  and 5.2, hex exponent digits, C `isspace`, and the 5.3+ numeral limit.
- `lines` format limits, bad-self wording, `seek`/`setvbuf` integer checks,
  and the `io.lines` open error.
- Six fixtures returned values without printing them, so the comparison only
  proved they did not error. They now print normalized results (argument
  numbers, parenthesized details, booleans).

A second round ran in order: a fresh verifier on `2cae3c96` first, then an
adversarial reviewer that also had the verifier's report. The verifier found
one regression from the first round: file methods checked their arguments
before reporting `attempt to use a closed file`, which reference `tofile`
reports first. It also found these remaining gaps, now fixed with
reference-captured tests:

- A failed write returns the bytes written as a fourth value on 5.5.
- Negative-count errors carry a position on 5.3 and 5.5. On 5.2 the message
  depends on the count: within 42 bytes of `SIZE_MAX` (`MAX_SIZET` there is
  `~0 - 2`, and a userdata header is 40 bytes) is `block too big`, and
  anything else is `not enough memory`.
- `f.close()` with no argument closes the default output on 5.2 and reports
  `got nil` on 5.1.
- A standard file's close returns two values, not three.
- `io.input` and `io.output` on a file they cannot open threw an unhandled
  .NET exception (also on `main`); they now raise the version's open error.

The reviewer then found that several compared fixtures would fail CI's
Windows or macOS comparison legs, because reference output there comes from a
different C library:

- Windows `os.tmpname` does not create the file, so opening it for reading
  fails. Fixtures now create the file first.
- MSVC leaves errno unset when reading a write-only file, so that fixture
  compares only the shape of each result.
- BSD `fscanf` pushes back a lone sign.
- ARM64 converts a NaN count to 0.
- macOS `fflush` on a read-only file may fail.

The C# tests still assert NovaSharp's exact Linux/x86-64 values through an
`exact` global that the fixture does not print. The same review led to two
CLR-only fixtures that printed nothing being retagged `novasharp-only`, and
to corrections to the documentation's claims.

A third round sent a fresh verifier to `8bd9b9c8` with both reports. It
confirmed every claimed fix and found no runtime regression, but found that a
new fixture stripped positions with the lazy pattern `^.-:`, which NovaSharp
rejected as too complex once the fixture path passed about 195 characters.
That exposed the pattern bug above. It also found that `io.input` and
`io.output` accepted closed files and named numeric files `8.0` on 5.1/5.2,
and that the documentation claimed Linux results for a 5.1/5.2 `*n` read
that NovaSharp did not yet give. All are fixed. Probing next to them found
the `*a` continuation, the `FILE*` argument errors, and `io.flush`.

A fourth verifier on `d0efeafa` confirmed all of those and ran about 45
write-only read combinations, every default-file argument type, and errors
caught mid-match; all matched reference. It found one remaining depth
difference: an empty `*` or `-` item still cost a level, so 200 optional
items, such as a 100-field CSV pattern, failed where reference matches. That
is fixed. Its other findings are older and are filed as issues (below). A fifth verifier approved that fix after comparing about 3.3 million
generated pattern results per version against the previous build and
reference: only depth errors changed.

Documented rather than fixed: a runtime userdata handed back to the CLR as
`object` still goes through `ClrToScriptConversions`, which hosts cannot
reach and #339 step 3 deletes; and 5.1–5.3 expose metatable fields such as
`f.__index` through file handles, which belongs to #212.

## Pull request review

CI on [#375](https://github.com/Ambiguous-Interactive/NovaSharp/pull/375) at `58a65de5` passed every job: .NET tests on
Linux, Windows, and macOS; the Lua comparison for 5.1–5.5 on all three; lint,
coverage, analyzers, CSharpier, benchmarks, and the Unity package.

The OpenAI review left three findings:

- Huge read counts: fixed. Lua 5.2 and later allocate a count's buffer before
  reading, so a count the machine cannot allocate fails. Counts of 2^47 or more
  (NovaSharp's threshold: the user address space of x86-64 Linux without
  five-level paging, Windows, and macOS; CodeRabbit noted that larger address
  spaces exist) now raise
  the version's allocator error, and on 5.5 `math.maxinteger` is `resulting
  string too large` as `newbuffsize` checks. Smaller counts still read what
  the file holds, because whether reference can allocate them depends on the
  machine's memory and overcommit policy (this machine allocates 2^46 and
  fails 2^47). `ReadCountErrorsFollowEachAllocator` was red on 5.2–5.5 first;
  its fixture prints only counts of 2^52 or more and asserts the 2^47 boundary
  through a global it does not print.
- JSON null's `IsNull()` method: kept removed. It was a reflection side effect
  of registering `JsonNull`, nothing in the repository calls it, `json.isnull`
  is the supported check, and the PR lists the break.
- Lua 5.1 pattern depth: filed as [#376](https://github.com/Ambiguous-Interactive/NovaSharp/issues/376). Reference 5.1
  matches 100,000 nested items and crashes at 200,000; an unlimited .NET port
  would crash the host instead, so lifting the limit needs an iterative
  matcher. The compatibility table now marks the row partial.

CodeRabbit reviewed `58a65de5` and requested changes:

- `read(math.maxinteger)` on 5.4: already fixed by the huge-count change.
- Fixed with tests that were red first:
  - A host stream that throws while reading escaped `read` and its line
    iterators; `ReadFormats` now returns `nil`, the message, and `-1` as
    `write` and `close` do, and an iterator raises the message.
  - A 5.5 write that throws now also returns the bytes written before it.
  - `seek` offsets and `setvbuf` sizes rejected numeral strings such as
    `'0x2'`; they now convert with the version's grammar, matching reference
    5.1–5.5.
  - `ReadNumberFromContent` ignored its tests' versions. They now run on each
    version, and the incomplete-exponent test covers only 5.3+, because 5.1
    and 5.2 follow the C library's `fscanf` ([#366](https://github.com/Ambiguous-Interactive/NovaSharp/issues/366)).
  - The `lua-fixture-creation` skill assumed a changed snippet lands in
    `_1`; a test with several snippets uses the next free slot.
- Answered without code changes:
  - A runtime userdata returned through a CLR `object` callback cannot reach
    hosts: generated bindings reject `object` (`NS0002`) and callbacks pass
    `LuaValue` handles. `CallbacksReturnRuntimeUserdataUnchanged` checks the
    public path; #339 step 3 deletes the internal one.
  - Windows text-mode counted reads lose or add a `\r` at read boundaries.
    This predates the PR (any `read(n)` whose last character is `\r`), and
    Linux tests cannot reach it: [#377](https://github.com/Ambiguous-Interactive/NovaSharp/issues/377).
  - Missing-file tests use a reserved absolute path and the name `1234567`,
    because their fixtures also run under reference Lua and compare the path.
  - The out-of-scope check asked to split the PR; this session ships one
    pull request by request.

An independent verifier then checked the fixes against reference 5.1–5.5:

- `seek` and `setvbuf` still accepted `'1,0'`, `'(1)'`, and `'1-'`: when the
  version's grammar rejected a string, `GetOptionalInteger` fell back to
  `CheckType` with `AutoConvert`, which parses with .NET's `NumberStyles.Any`.
  The fallback now only raises `number expected, got string`, and the fixture
  prints all three on every version (red on 5 of 5 first).
- A write past the file-size limit throws `ArgumentOutOfRangeException`
  through `pcall` on `main` as well: [#378](https://github.com/Ambiguous-Interactive/NovaSharp/issues/378).
- On 5.5, reference also counts the part of the failing value that fit;
  NovaSharp counts whole values, and the compatibility row says so.
- Its re-check approved the fix and found that bytes 133 and 160 count as
  whitespace in numerals, source code, and `\z` on every version, through
  .NET's `char.IsWhiteSpace`: [#379](https://github.com/Ambiguous-Interactive/NovaSharp/issues/379).

The reviews of `2a162a70`:

- OpenAI: a write that threw returned at once, so on 5.1–5.4 `f:write('x',
  {})` to `/dev/full` returned the failure where reference raises a bad
  argument for the table. Writes now catch per value, write nothing more, and
  check the rest before 5.5 (red on 5.1–5.4 first, then matched against
  `/dev/full` on 5.1–5.5). The 5.2 `io.stdout.close == io.close` identity is
  [#380](https://github.com/Ambiguous-Interactive/NovaSharp/issues/380): module registration order makes a clean fix larger
  than this PR. The closed default output message is #368 (it raises, with the
  wrong text), line reads ending at `\r` are #367, and the masked 5.1 depth
  result now prints `not-compared-see-#376` instead of `unlimited`.
- CodeRabbit: 2^47 is NovaSharp's threshold, not every machine's address
  space (five-level paging allows 2^56); the docs and code comment now say so.
  Luacheck's unused loop variable is renamed; the `boundary` global is
  deliberate, because the C# test reads it.
- The verifier approved the write fix after 19 argument mixes on 5.1–5.5 and
  found that failed bytes stay queued in the .NET writer and `flush` raises:
  [#381](https://github.com/Ambiguous-Interactive/NovaSharp/issues/381).

The OpenAI reviews of `05550e7f` and `1e610466`:

- `io.write()` with no values on a closed default output returned the handle,
  because only writing a value reached the closed check. `io.read`,
  `io.write`, and `io.flush` now look up the default file as `getiofile`
  does and raise the version's message, which also fixes #368 (red on 5 of 5
  first; the fixture matches reference 5.1–5.5).
- The 5.5 byte count stays `str.Length`, so it is measured in the same units
  as the script's `#s`, as reference's count is. It covers whole values only:
  reference also counts the part of the failing value that was written, so a
  script cannot resume every partial write from it. A text file opened with
  the default encoding receives UTF-8, so for non-ASCII text the count is
  smaller than the bytes written, until #201 makes strings bytes.
- Answered with the earlier decisions: JSON null's reflection-only `IsNull()`
  stays removed, the 5.1 pattern depth limit is #376, and the BSD `fscanf`
  difference for a lone `+` on 5.1/5.2 belongs with #366, because NovaSharp
  follows glibc there.

The reviews of `8cbc9a4b` through `0fbd03d0`:

- A test passed a fixed path under a missing directory to `io.output`, which
  truncates an existing file; the test and fixture now assert first that the
  path does not exist. The path stays fixed, because the compared messages
  include it.
- Two read-format tests removed a file while an owned line iterator still held
  it open: one discarded the iterator, and one broke out of it, which closes
  the file only from 5.4. On Windows the removal fails and leaves the file
  behind. Both now read to the end and compare `os.remove`'s result; both
  fixtures match reference 5.1–5.5.
- The userdata callback test inlined its Lua, so the corpus had no fixture for
  it; it now loads a NovaSharp-only fixture like the class's other callback
  tests, and a mutated fixture fails it.
- The docs now give `io.lines(name)`'s four 5.4 results, the units of the 5.5
  write count, UTF-8 as the default rather than the only text encoding, and
  the .NET string limit on one read.

## Follow-ups

Filed, all labelled `bug`:

- [#362](https://github.com/Ambiguous-Interactive/NovaSharp/issues/362): `io.open` modes `a`, `ab`, and `a+` always fail, `r+` creates
  missing files, and `w+` rejects them.
- [#363](https://github.com/Ambiguous-Interactive/NovaSharp/issues/363): a call whose last argument returns no values binds the callee's
  missing parameter to `Void` instead of `nil` (`local r = h(1, none())`,
  tail calls too).
- [#364](https://github.com/Ambiguous-Interactive/NovaSharp/issues/364): on 5.3+, `gsub` and `gmatch` do not skip an empty match where the
  previous match ended (`lastmatch`), so `string.gsub('abc', '.-$', '-')`
  makes two replacements where reference makes one.
- [#365](https://github.com/Ambiguous-Interactive/NovaSharp/issues/365): `io` failures return .NET messages and errno `-1` (or no errno)
  instead of `strerror` text and the C errno; `seek` failures raise instead
  of returning `nil, msg, errno`; `io.open('')` returns .NET text.
- [#366](https://github.com/Ambiguous-Interactive/NovaSharp/issues/366): 5.1/5.2 `*n` reads through `fscanf`, which accepts `inf`, `nan`,
  and partial numerals that NovaSharp rejects.
- [#367](https://github.com/Ambiguous-Interactive/NovaSharp/issues/367): line reads end at `\r` and `\r\n` as well as `\n`.
- [#368](https://github.com/Ambiguous-Interactive/NovaSharp/issues/368): a closed default input or output reports the wrong message. Fixed
  in this PR after the third OpenAI review.
- [#369](https://github.com/Ambiguous-Interactive/NovaSharp/issues/369): `io.tmpfile` files are never deleted.
- [#370](https://github.com/Ambiguous-Interactive/NovaSharp/issues/370): `io.type()` with no argument, and directories opened with
  `io.open` or `io.lines`.
- [#371](https://github.com/Ambiguous-Interactive/NovaSharp/issues/371): Lua 5.5's `#{nil,1,2,3}` is 4 in reference and 0 in NovaSharp.
- [#372](https://github.com/Ambiguous-Interactive/NovaSharp/issues/372): `gmatch` returns one `nil` after its last match, `find` with
  `init` past the end matches on 5.2+, `gsub` ignores `__index` on a
  replacement table, and two pattern errors use older wording.
- [#373](https://github.com/Ambiguous-Interactive/NovaSharp/issues/373): argument errors say `coroutine` for threads and ignore `__name`
  from 5.3, and a yield inside a library callback says `CLR-call` instead of
  `C-call`.
- [#374](https://github.com/Ambiguous-Interactive/NovaSharp/issues/374): the CLI aborts with an unhandled .NET exception (exit 134) when a
  script raises an error.
- [#376](https://github.com/Ambiguous-Interactive/NovaSharp/issues/376): Lua 5.1 patterns fail at 200 nested items, where
  reference 5.1 has no recursion limit.
- [#377](https://github.com/Ambiguous-Interactive/NovaSharp/issues/377): Windows text-mode counted reads drop or add a
  carriage return at read boundaries.
- [#378](https://github.com/Ambiguous-Interactive/NovaSharp/issues/378): a write past the file-size limit throws a .NET
  exception through `pcall` instead of returning `nil, File too large, 27`.
- [#379](https://github.com/Ambiguous-Interactive/NovaSharp/issues/379): bytes 133 and 160 count as whitespace in
  numerals, source code, and `\z` escapes.
- [#380](https://github.com/Ambiguous-Interactive/NovaSharp/issues/380): Lua 5.2's file `close` method is not the same
  function as `io.close`.
- [#381](https://github.com/Ambiguous-Interactive/NovaSharp/issues/381): a failed write stays queued and is retried, and
  `flush` raises instead of returning `nil, msg, errno`.

Not filed: counts below 2^47 that a machine cannot allocate fail in reference
but read in NovaSharp. Where that happens depends on the machine.

Already tracked: `and`/`or` returning every value of a multi-value operand
(`select('#', true and f() or nil)` is 3 where reference gives 1) is
[#326](https://github.com/Ambiguous-Interactive/NovaSharp/issues/326).

## Reflection

- The first numeral-string fix kept a lenient fallback after the strict
  parse, so strings the strict parse rejected came back through .NET's
  parser. A conversion fix needs negative probes too: strings .NET parses and
  Lua rejects (`'1,0'`, `'(1)'`, `'1-'`, `'nan'` on 5.2+).
- The first run of the extended read-count test passed before the fix:
  `quick.sh -m` without `--full` reused the old test assembly, as the
  `tunit-test-writing` skill warns. A test that passes before its fix means
  the build is stale or the test misses the change; the CLI showed the
  divergence, and `--full` gave the expected red.
- `git checkout --` on a file with uncommitted work destroyed the previous
  session's rewrite of `FileUserDataDescriptorTUnitTests`. It was rebuilt from
  the compiled test assembly with `ilspycmd`. Snapshot uncommitted work to a
  patch before any command that discards working-tree changes.
- The corpus extractor only sees `.DoString(` calls and infers versions from
  any `Lua51` token near the snippet and from `|` in Lua strings. A shared
  `Run(code)` helper hid four snippets, and the extracted headers came out as
  `5.1` or `none`; they were curated to `5.1+` after running each fixture on
  every reference interpreter (reported on #223).
- When a test's Lua changes, the extractor writes the new body to a fresh
  `_1` slot instead of replacing the curated fixture
  ([#317](https://github.com/Ambiguous-Interactive/NovaSharp/issues/317)).
  Move it over the old file and re-extract; the `lua-fixture-creation` skill
  now says so.
- A fixture that returns values without printing them compares nothing.
  Every extracted snippet should print the values its test asserts.
- Probing the symmetric case of a confirmed bug (read-only writes after
  write-only reads) found a second crash the review had not.
- Reference output for `io` failures depends on the C library and CPU, and CI
  compares on Linux, Windows, and macOS (ARM64). Before adding an `io`
  fixture, ask which values come from `errno`, `fscanf`, `tmpnam`, or
  float-to-integer conversion, and compare only the platform-independent
  facts.
- A generator that replaced test methods found each method's end by searching
  for the next matching assertion, and deleted two tests whose assertion
  differed. Checking every method against `HEAD` caught it before a commit.
  Delimit methods by their attributes, and compare method sets after any
  scripted rewrite.
- A fixture that failed only in a verifier worktree with a long path was a
  real runtime bug, not a fragile test: the pattern limit counted steps. When
  a result depends on input length, measure where it starts to fail before
  changing the test.
