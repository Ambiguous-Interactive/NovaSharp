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
  consumed, `read(0)` tests for end of file, negative counts read to the end,
  and 5.3+ counts must be integers. `*L` keeps an unterminated last line
  unchanged instead of appending `\n`.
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
| Runtime DLL (`netstandard2.1`) | 882,688 B | 884,224 B |
| `new Script(Lua54, Complete)` retained | 71,926 B | 71,934 B |
| `new Script(Lua54, Complete)` allocated | 120,222 B | 105,633 B |

Retained and allocated bytes come from
`ScriptConstructionRetainsLessThanTheA5Budget` with its budget temporarily set
to 1 B so it prints them; three runs each were identical. The 8 retained bytes
are the per-script file-method array. The DLL grew 1.5 KB: the hand-written
descriptor, iterator, and format parser outweigh the deleted wrapper. The
size win in #339 comes from deleting the reflection machinery itself, which
nothing in the runtime now needs for its own userdata.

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

## Adversarial review

## Follow-ups

## Reflection

- `git checkout --` on a file with uncommitted work destroyed the previous
  session's rewrite of `FileUserDataDescriptorTUnitTests`. It was rebuilt from
  the compiled test assembly with `ilspycmd`. Snapshot uncommitted work to a
  patch before any command that discards working-tree changes.
- The corpus extractor only sees `.DoString(` calls and infers versions from
  any `Lua51` token near the snippet and from `|` in Lua strings. A shared
  `Run(code)` helper hid four snippets, and the extracted headers came out as
  `5.1` or `none`; they were curated to `5.1+` after running each fixture on
  every reference interpreter (#300 tracks the heuristics).
