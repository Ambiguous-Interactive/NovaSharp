# Session 267 — Reflection-free runtime userdata and Lua-exact file reads

Issues: [#339](https://github.com/Ambiguous-Interactive/NovaSharp/issues/339)
(step 2: runtime-owned userdata) and
[#175](https://github.com/Ambiguous-Interactive/NovaSharp/issues/175)
(line iterators and read formats).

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
  `f.write == g.write`), a Lua `FILE* expected` error for other receivers, and
  `__close`/`__tostring`. Prepared `dynamic` expressions and JSON null use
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
  `main`). Both now return `nil, "Bad file descriptor", 9`, and a line
  iterator raises the message. Writes still check every argument, except on
  5.5, which stops at the first failed write.
- **Argument checks follow the version.** `lines` rejects more than 17
  formats on 5.2 and 250 from 5.3. A method called on a non-file reports
  `calling 'read' on bad self`. `seek` offsets and `setvbuf` sizes truncate on
  5.1, and offsets must be integers from 5.2. `io.lines` on a missing file
  reports `cannot open file 'x' (No such file or directory)` from 5.2 and a
  bad argument on 5.1, and `io.open` reports a missing directory as a missing
  file.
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
| Runtime DLL (`netstandard2.1`) | 882,688 B | 886,784 B |
| `new Script(Lua54, Complete)` retained | 71,926 B | 71,934 B |
| `new Script(Lua54, Complete)` allocated | 120,222 B | 105,633 B |

Retained and allocated bytes come from
`ScriptConstructionRetainsLessThanTheA5Budget` with its budget temporarily set
to 1 B so it prints them; three runs each were identical. The 8 retained bytes
are the per-script file-method array. The DLL grew 4 KB: the hand-written
descriptor, iterator, format parser, and version-specific argument checks
outweigh the deleted wrapper. The
size win in #339 comes from deleting the reflection machinery itself, which
nothing in the runtime now needs for its own userdata.
`build-unity-package.sh` passed before and after the review fixes; the
interpreter DLL is the only package file that changed. The review fixes left
retained and allocated bytes unchanged.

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
- Full quick suite: 17,006 of 17,006 passed at the docs commit, and 17,031
  of 17,031 after the review fixes.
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
  ratchet was unchanged (1,320 entries).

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

Documented rather than fixed: a runtime userdata handed back to the CLR as
`object` still goes through `ClrToScriptConversions`, which hosts cannot
reach and #339 step 3 deletes; and 5.1–5.3 expose metatable fields such as
`f.__index` through file handles, which belongs to #212.

## Follow-ups

To file as issues:

- Line reads end at `\r` and `\r\n` as well as `\n`.
- `io.open` and other file failures return .NET messages and errno `-1` (or
  no errno) instead of `strerror` text and the C errno.
- 5.1/5.2 `*n` reads through `fscanf`, which accepts `inf`, `nan`, and
  partial numerals that NovaSharp rejects.
- `seek` failures such as `f:seek('set', -1)` should return
  `nil, msg, errno` rather than raise.
- A closed default input reports `standard input file is closed` (5.1–5.3)
  and `default input file is closed` (5.4+) in reference.
- `io.tmpfile` files are never deleted.

Already tracked: `and`/`or` returning every value of a multi-value operand
(`select('#', true and f() or nil)` is 3 where reference gives 1) is
[#326](https://github.com/Ambiguous-Interactive/NovaSharp/issues/326).

## Reflection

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
