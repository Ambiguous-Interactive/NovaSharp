# Session 298 — engine-owned file lifecycle, stderr diagnostics, and CLI error reporting

Closes [#343](https://github.com/Ambiguous-Interactive/NovaSharp/issues/343),
[#342](https://github.com/Ambiguous-Interactive/NovaSharp/issues/342), and
[#374](https://github.com/Ambiguous-Interactive/NovaSharp/issues/374). Also
files [#448](https://github.com/Ambiguous-Interactive/NovaSharp/issues/448) for
`debug.debug` return-value echo. No public facade API or Unity payload
dependency changed.

## Backlog and CI review

- Open issues at start: 126, inventoried through the final REST page (pages
  1–3, with page 4 empty). No open or draft pull requests.
- `main` CI was green at `dfb1c622` (Tests, CSharpier, Benchmarks, and Pages all
  `success`).
- Highest gameplay-impact open issues remain weak tables (#415), `io.open`
  append/update modes (#362), the remaining io/string parity cluster, and the
  host-process crash fixes already closed in sessions 296–297. This session took
  the engine lifecycle/diagnostics lane and the CLI abort bug.

## Change

- **Engine-owned file lifecycle (#343):** `FileUserData` now registers itself on
  an intrusive doubly-linked list owned by `Script`, so closing a handle
  removes it without allocating per write and without retaining closed handles.
  `LuaEngine.Dispose` closes every script-opened file (`io.open`, `io.tmpfile`,
  `io.input(path)`, `io.output(path)`, `io.lines(path)`), flushing buffered
  output before releasing the handle, then flushes standard streams as before.
  Host-supplied standard streams are not tracked and stay open. Close failures
  are ignored like reference Lua's state close.
- **Diagnostics to stderr (#342):** added `StandardStreamOutput`, shared by the
  `bit32` compatibility warning, Lua `warn`, and `debug.debug` errors. The
  `bit32` warning no longer reaches `DebugPrint`/stdout. `LuaEngine` now wires
  `StandardInput` into `debug.debug` and writes its prompt to `StandardError`;
  when the `io` module is absent, stdin is read unbuffered so later `loadfile`
  reads do not lose buffered bytes.
- **CLI script errors (#374):** `Program` catches `InterpreterException` for
  script and `-e` execution, reports `<program>: <message>` plus a Lua-style
  `stack traceback:` to stderr through `ScriptErrorReporter`, and sets exit
  code 1. Script/inline modes use reference line-only error locations. Non-string
  error objects format as `(error object is a <type> value)`; string/number
  errors match reference text. Syntax errors report without a traceback.
- Updated `docs/HostApi.md` and `LuaEngineOptions` XML docs for stream routing,
  file-close lifetime, and `debug.debug` standard input/error behavior.

## Coverage

- `NovaSharpFacadeSmokeTUnitTests` + fixtures:
  `DisposeClosesBufferedScriptOpenedFile.lua`,
  `DisposeClosesReplacedDefaultOutputFile.lua`,
  `Bit32CompatibilityWarningWritesStandardError.lua`, and
  `DebugDebugReadsStandardInputAndWritesErrorsToStandardError.lua`.
- `IoModuleTUnitTests`: tracked open handles are released on `close` and
  `Script.CloseOpenFiles` closes handles and flushes output.
- `DebugModuleTUnitTests`: `debug.debug` errors go to `StandardError`, not
  `DebugPrint`; prompt/null-exit paths remain covered.
- Updated `Bit32CompatibilityWarningTUnitTests` and both `ScriptCallTUnitTests`
  suites to assert stderr routing and empty print output.
- `CliIntegrationTUnitTests`: process-level CLI test checks exit code 1, stderr
  message and traceback, no unhandled exception, for string and non-string
  errors.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 17,459 passed, 0 failed, 0 skipped.
- Lua fixture comparison with `scripts/tests/compare-lua-outputs.py --enforce`:
  - 5.1: 1,135 match / 236 both-error, 0 mismatches.
  - 5.2: 933 match / 178 both-error, 0 mismatches.
  - 5.3: 1,124 match / 292 both-error, 0 mismatches.
  - 5.4: 1,252 match / 302 both-error, only the two known devcontainer
    reference artifacts (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength`
    and `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder`).
  - 5.5: 1,305 match / 314 both-error, 0 mismatches.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,239
  snippets, 534 NovaSharp-only, 1,705 comparable;
  `python3 tools/test_lua_fixture_metadata.py` — 6/6 passed.
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 UPM package
  builds with the unchanged runtime DLL payload and verified analyzer metadata.
- `bash ./scripts/dev/pre-commit.sh` — passed.

## Residual

- [#448](https://github.com/Ambiguous-Interactive/NovaSharp/issues/448):
  `debug.debug` still echoes return values to `DebugPrint` instead of discarding
  them like reference Lua's `db_debug`.
- [#343](https://github.com/Ambiguous-Interactive/NovaSharp/issues/343) tracked
  output-capable handles; the implementation closes all script-owned handles,
  matching reference state close, while leaving host standard streams open.
