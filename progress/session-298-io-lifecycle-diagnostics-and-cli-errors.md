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
  a weak `Script`-owned list, so closing a handle removes it without allocating
  per write, closed handles are not retained, and the host GC can still collect
  an abandoned open handle. `LuaEngine.Dispose` closes every surviving
  script-opened file (`io.open`, `io.tmpfile`, `io.input(path)`,
  `io.output(path)`, `io.lines(path)`), flushing buffered output before
  releasing the handle, then flushes standard streams as before. Host-supplied
  standard streams are not tracked and stay open. Close failures still mark the
  stream handle closed, dispose reader/stream, and untrack it while returning
  the reference error tuple; engine-disposal close failures are ignored like
  reference Lua's state close.
- **Diagnostics to stderr (#342):** added `StandardStreamOutput`, shared by the
  `bit32` compatibility warning, Lua `warn`, and `debug.debug` errors. When `io`
  is loaded, diagnostics write through the same `io.stderr` handle so
  `setvbuf("full")` buffering preserves write order. The `bit32` warning no
  longer reaches `DebugPrint`/stdout. `LuaEngine` wires `StandardInput` and
  `StandardError` into `debug.debug` prompt/input handling (including prompt
  routing when only `StandardError` is supplied); when the `io` module is
  absent, stdin is read unbuffered so later `loadfile` reads do not lose
  buffered bytes.
- **CLI script errors (#374):** `Program` catches `InterpreterException` for
  script and `-e` execution, reports `<program>: <message>` plus a Lua-style
  `stack traceback:` to stderr through `ScriptErrorReporter`, and sets exit
  code 1. Script/inline modes use reference line-only error locations.
  Non-string error objects invoke `__tostring` like reference Lua's message
  handler (Lua 5.2+), fall back to `(error object is a <type> value)`, and
  match Lua 5.1's `(error object is not a string)`; string/number errors match
  reference text. Syntax errors report without a traceback.
- Updated `docs/HostApi.md` and `LuaEngineOptions` XML docs for stream routing,
  file-close lifetime, and `debug.debug` standard input/error behavior.

## Coverage

- `NovaSharpFacadeSmokeTUnitTests` + fixtures:
  `DisposeClosesBufferedScriptOpenedFile.lua`,
  `DisposeClosesReplacedDefaultOutputFile.lua`,
  `Bit32CompatibilityWarningWritesStandardError.lua`,
  `DebugDebugReadsStandardInputAndWritesErrorsToStandardError.lua`,
  `DebugDebugWritesPromptToStandardErrorWithoutStandardInput.lua`, and
  `WarnSharesBufferedStandardErrorOrder.lua`.
- `IoModuleTUnitTests`: tracked open handles are released on `close`,
  `Script.CloseOpenFiles` closes handles and flushes output, and dropped open
  handles are not retained by the script.
- `StreamFileUserDataBaseTUnitTests`: a close-time writer dispose failure still
  marks the handle closed, disposes its stream, and removes it from tracking.
- `DebugModuleTUnitTests`: `debug.debug` errors go to `StandardError`, not
  `DebugPrint`; prompt/null-exit paths remain covered.
- Updated `Bit32CompatibilityWarningTUnitTests` and both `ScriptCallTUnitTests`
  suites to assert stderr routing and empty print output.
- `CliIntegrationTUnitTests`: process-level CLI test checks exit code 1, stderr
  message and traceback, no unhandled exception, for string, plain-table, and
  `__tostring` error objects.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 17,506 passed, 0 failed, 0 skipped.
- Lua fixture comparison with `scripts/tests/compare-lua-outputs.py --enforce`:
  - 5.1: 1,135 match / 236 both-error, 0 mismatches.
  - 5.2: 933 match / 178 both-error, 0 mismatches.
  - 5.3: 1,124 match / 292 both-error, 0 mismatches.
  - 5.4: 1,253 match / 303 both-error, only the two known devcontainer
    reference artifacts (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength`
    and `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder`).
  - 5.5: 1,306 match / 315 both-error, 0 mismatches.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,244
  snippets, 537 NovaSharp-only, 1,707 comparable;
  `python3 tools/test_lua_fixture_metadata.py` — 6/6 passed.
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 UPM package
  builds with the unchanged runtime DLL payload and verified analyzer metadata.
- `bash ./scripts/dev/pre-commit.sh` — passed.

## Review follow-up

- Replaced the strong open-file tracking list with long weak references
  (`trackResurrection: true`) so abandoned handles can be collected while still
  being discoverable for disposal until finalization completes; added a
  `FileUserData` finalizer that flushes and closes abandoned buffered handles
  without touching the script list from the finalizer thread. Close paths lock
  per handle and contain all host-stream exceptions so finalization and engine
  disposal never throw or skip remaining files; added
  `DroppedOpenFileIsNotRetainedByScript`,
  `CloseOpenFilesFlushesFileQueuedForFinalization`, and
  `EngineDisposalContainsNonRecoverableCloseFailure`.
- Close-time writer disposal failures now still dispose reader/stream, mark the
  handle closed, and untrack it while preserving the error tuple; added
  `CloseFlushFailureStillClosesAndUntracksHandle`.
- Diagnostics prefer a host-overridden default error handle (used by the batch
  runner capture), otherwise write through the shared `io.stderr` handle when
  `io` is loaded (preserving buffering and custom platform stderr), and resolve
  the platform standard-error stream when `io` is absent; added
  `WarnSharesBufferedStandardErrorOrder` and updated the console-warning test to
  capture platform stderr.
- Debug prompts flush before input is read while earlier buffered stderr writes
  keep their order; `LuaEngine` installs the standard-stream debug callback for
  default streams too, and `DebugDebugWritesPromptToStandardErrorWithoutStandardInput`
  asserts the prompt is visible before disposal with `setvbuf("full")`.
- CLI script and `-e` execution close script-opened files and flush standard
  outputs in `finally`; `ScriptErrorReporter` flushes buffered script stderr
  after formatting the error object (including any `__tostring` writes) and
  before writing the report; added `CliClosesScriptFilesAndFlushesOutputAtExit`
  and `CliFlushesBufferedStderrBeforeReportingError` (now covers a `__tostring`
  that writes to fully buffered stderr).
- CLI error formatting honors first-value `__tostring` results (including tuple
  returns) for Lua 5.2+, suppresses the traceback when `__tostring` supplies the
  message, matches the Lua 5.1 non-string and Lua 5.2 no-message fallbacks, and
  covers multi-value `__tostring` in the process test. A failing `__tostring`
  is covered against the reference Lua behavior: Lua 5.2–5.5 report the nested
  error, while Lua 5.1 reports the non-string fallback.
- Diagnostic writes, debug prompts, and exit/error flushes contain arbitrary
  host stream exceptions so a failing stderr stream cannot break a valid script;
  added `WarnIgnoresNonRecoverableStderrWriteFailure` for both the `io.stderr`
  path and the direct standard-error path. Standard-error acquisition failures
  and debug-input stream failures also degrade gracefully.
- Embedded diagnostic newlines are translated like a text-mode stream on
  Windows without double-translating the appended line terminator, including
  the no-`io` fallback stderr path; `WarnTranslatesEmbeddedNewlinesLikeTextStream`
  covers both the `io.stderr` and fallback paths.
- `ReadLineForDebug` treats arbitrary host stream failures as EOF; added
  `ReadLineForDebugTreatsNonRecoverableReadFailureAsEof`.
- Regenerated the fixture corpus for the new regression fixtures and added the
  `CliIntegrationTUnitTests/ScriptErrorReporterContainsWriterFailures.lua`
  both-error signatures to `docs/testing/lua-error-ratchet.json`
  (1,327 entries; ratchet check passes).
- CLI error reporting sets exit code 1 before writing and contains writer
  write/flush failures; nested `__tostring` errors recursively format nested
  Lua error objects with a bounded depth and use the nested exception's call
  stack traceback; Lua 5.1/5.2 `error(nil)` and Lua 5.2 `__tostring`
  returning nil suppress the diagnostic, while Lua 5.2 non-string metamethod
  results report `(error object is not a string)`. Added
  `CliSuppressesNilErrorReports`, `CliReportsNestedTostringErrorTraceback`,
  `ScriptErrorReporterContainsWriterFailures`, and expanded the CLI error matrix
  (including nested non-string error objects).
- Warnings flush the shared `io.stderr` buffer after writing, matching
  reference Lua's warning flush; `WarnSharesBufferedStandardErrorOrder` asserts
  the output is visible before engine disposal.
- Diagnostic newline translation now expands each LF to the platform newline
  without collapsing existing CRLF payloads, and `WriteLine` appends `"\n"`
  before translation; `ReadLineForDebugTreatsNonRecoverableReadFailureAsEof`
  uses `FormatException` outside the recoverable I/O predicate.
- Host-callback frame result locals (`LuaValue ret`/`result`) are
  default-initialized before callbacks run so stale stack-slot references
  cannot root dead tables under fully interruptible GC info; this addresses the
  Windows/macOS `HostCallbackReleasesDeferredValueStackSlots` CI failures.
- CLI script, inline, REPL, and `run` scripts install the standard-stream
  `debug.debug` prompt/input callback; added
  `CliWiresDebugDebugToStandardStreams`.
- Open-file dead-reference pruning is scheduled at growing thresholds instead
  of scanning the live list on every registration, keeping explicit
  unregistration constant-time.
- Diagnostic writes bypass the text-mode newline translation that already
  receives `Environment.NewLine` text, avoiding doubled line endings on Windows.
- Marked the GC-sensitive `HostCallbackReleasesDeferredValueStackSlots` test
  `[NotInParallel]`, retried its collection probe, and drained finalizers after
  the abandoned-file GC test so parallel scheduling and finalizer state cannot
  contend with its `GC.Collect` checks.

## Residual

- [#448](https://github.com/Ambiguous-Interactive/NovaSharp/issues/448):
  `debug.debug` still echoes return values to `DebugPrint` instead of discarding
  them like reference Lua's `db_debug`.
- [#450](https://github.com/Ambiguous-Interactive/NovaSharp/issues/450): CLI
  tracebacks do not yet preserve Lua 5.4/5.5 call-site kinds (`global`,
  `local`, `field`, `upvalue`, `method`) because compiler call metadata and
  stack-frame snapshots do not carry them yet.
- [#451](https://github.com/Ambiguous-Interactive/NovaSharp/issues/451): CLI
  error-object formatting runs after `<close>` unwinding instead of as a Lua
  error handler before close handlers run.
- [#343](https://github.com/Ambiguous-Interactive/NovaSharp/issues/343) tracked
  output-capable handles; the implementation closes all script-owned handles,
  matching reference state close, while leaving host standard streams open.
