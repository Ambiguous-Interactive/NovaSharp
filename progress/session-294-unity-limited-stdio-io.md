# Session 294 — limited-platform stdio-only io module

Advances the Unity compatibility lane (B2) and closes
[#341](https://github.com/Ambiguous-Interactive/NovaSharp/issues/341): Unity and
other limited platforms previously stripped the whole `io` library even when the
host supplied standard streams. No Lua semantics changed on full platforms and
no new Unity payload assembly was added.

## Backlog and CI review

- Open issues: 128 across two cursor pages (100 + 28; `pageInfo.hasNextPage` was
  false on page two; `totalCount` 128). No open pull requests or draft PRs.
- `main` CI was green at `12f5e4c3` (Tests, CSharpier, Benchmarks, Pages; PR
  #441 merged session 293's deferred value-stack work).
- Highest gameplay-impact open issues remain the host-process crashes and
  semantic divergences: recursive `__tostring` through `string.format`
  ([#393](https://github.com/Ambiguous-Interactive/NovaSharp/issues/393)),
  non-callable `__tostring` escaping `pcall`
  ([#392](https://github.com/Ambiguous-Interactive/NovaSharp/issues/392)),
  `__mode` weak tables ([#415](https://github.com/Ambiguous-Interactive/NovaSharp/issues/415)),
  table-constructor evaluation order
  ([#382](https://github.com/Ambiguous-Interactive/NovaSharp/issues/382)), the
  CLI abort ([#374](https://github.com/Ambiguous-Interactive/NovaSharp/issues/374)),
  and the `io.open` mode matrix ([#362](https://github.com/Ambiguous-Interactive/NovaSharp/issues/362)).
  They remain queued; this session took the focused Unity integration item.

## Decision and change

`LimitedPlatformAccessor.FilterSupportedCoreModules` still strips `Io` and
`OsSystem`, so no file-system or process path is enabled on Unity, WebGL,
consoles, or other limited platforms. `IPlatformAccessor` gained an explicit
`SupportsStdIoOnlyModule()` capability (default false on
`PlatformAccessorBase`; the built-in limited accessor opts in), so a custom
platform filter that disables `Io` for security stays authoritative. When that
capability is present, the host explicitly supplies at least one of
`LuaEngineOptions.StandardInput`, `StandardOutput`, or `StandardError`, and the
requested modules include `Io`, `ModuleRegister` now registers a new internal
`StdIoModule` instead of the full `IoModule`.

- The stdio-only table exposes `io.stdin`/`io.stdout`/`io.stderr`, `io.read`,
  `io.write`, `io.flush`, `io.close`, `io.type`, `io.input`, `io.output`, and
  default-stream `io.lines`, all with argument-view callbacks. It reuses the full
  module's initialization, metatable `__index`, standard handles, and default
  stream helpers. Every reflection-discovered `StdIoModule` callback and its
  `NovaSharpInit` carry `[Preserve]` so IL2CPP managed stripping keeps them.
- `io.open`, `io.popen`, and `io.tmpfile` are absent (`nil`). Filename or number
  arguments to `io.input`, `io.output`, and `io.lines` raise the catchable Lua
  error `io.<name> cannot open files on this platform.` Other invalid argument
  types still produce the normal `FILE* expected` type error. `os` file and
  process functions stay absent while `os.time` and `os.date` remain.
- A missing host stream is backed by `Stream.Null` (EOF on input, discarded
  writes) in the stdio-only module instead of calling the limited platform
  accessor, which throws `NotImplementedException`. Without host streams, or
  when a `Modules` selection omits `Io`, `io` stays absent.
- `LoadModule.LoadFromStandardInput` catches the limited accessor's
  `NotImplementedException` and raises the catchable Lua error
  `stdin stream is not available.`, so no-filename `loadfile()`/`dofile()` no
  longer leak a host exception; supplying `StandardInput` keeps them working.
  When `io.stdin` has already buffered input (for example from `io.read()`),
  `loadfile()`/`dofile()` preserve the remainder: a seekable stream is aligned
  back to its logical consumed position (`TryAlignBufferedInput`) and
  re-synchronized after loading (including syntax-error exits) so a second load
  sees EOF; a non-seekable stream is wrapped in `RecordingReadStream`, which
  retains raw read-ahead bytes and hands them through a lazy seekable
  `HandoffStream` to `Script.LoadStream`/undump. Passing a binary dump consumes
  only the dump bytes, leaves trailing stdin bytes for later reads, and does not
  drain or wait for EOF; the loader's unread bytes are restored in front of the
  remaining host stream. `Processor.IsDumpStream` inspects without closing or
  requiring `Length`. Detected UTF-8/UTF-16/UTF-32 BOM preambles are accounted
  for seekable positions and re-prepended for text handoff (binary dumps bypass
  the synthetic preamble), direct `loadfile()`/`dofile()` detects a preamble
  before binary-dump inspection on seekable and non-seekable inputs, explicit
  readers use BOM-less encodings so a second BOM remains data, consumed raw
  bytes are found by decoding read-ahead
  bytes and locating the suffix boundary that reproduces the unconsumed text
  rather than re-encoding replacement characters (preserving pending decoder
  bytes, with a fast re-encoding path for valid text), BOM probes on seekable
  and non-seekable streams stop as soon as the bytes cannot match a preamble
  and do not wait for extra bytes when a lone NUL is already a complete
  character, non-seekable preamble detection runs eagerly before reader construction (so
  non-consuming reads cannot hide a BOM), restored prefix streams flatten
  instead of nesting, completed initial encoding detection persists so
  recreated post-handoff readers treat trailing BOMs as data, seeks honor exact
  raw byte offsets while peeks and reads from the preamble start reapply BOM
  skipping after discarding stale reader buffers, detected preamble and encoding
  state persist across repeated loadfile handoffs and reader recreation, split
  surrogate pairs keep
  fixed-length read counts while preserving the pending low surrogate for
  peek/EOF/next read and clearing it when seek or rewind actually repositions,
  the recorded buffer compacts/grows safely, and the buffered reader uses
  `leaveOpen` so the host `StandardInput` stream is never disposed.
- `LuaEngine`'s print-to-`StandardOutput` sharing and flush-on-dispose paths use
  the same registry handles, so `print` and `io.write` stay ordered with the
  stdio-only module.
- Updated `docs/HostApi.md#standard-streams`, `docs/UnityIntegration.md`
  (absolute GitHub link because the UPM package does not ship `HostApi.md`), the
  `IL2CPPSpotCheck` sample (`stdio=ok` field and host-stream check), and the B2
  plan entry.

## Verification

- Red gate: the initial 20-case version of the new test class copied onto base
  `12f5e4c3` failed 15 of 20 cases
  (`LimitedPlatformWithHostStreamsExposesStdIo` and
  `LimitedPlatformMissingHostStreamsUseEmptyStreams` on all five versions, plus
  the `Io`-selection half; the 5 passing cases are the absent-`io` controls).
  The failure is the expected `attempt to index a nil value` / `nil` assertion
  because the base limited platform registers no `io` table.
- New data-driven TUnit coverage
  (`LimitedPlatformStdIoModuleTUnitTests`) on Lua 5.1–5.5 and fixture
  `LimitedPlatformStdIoModuleTUnitTests/LimitedPlatformWithHostStreamsExposesStdIo.lua`
  covers standard handles, `io.read`/`io.write`/`io.flush`/`io.stderr`,
  default-stream `io.lines`, `print` sharing `io.stdout`, write/read output
  routing, absent `io.open`/`io.popen`/`io.tmpfile` and `os` system functions,
  present `os.time`/`os.date`, filename rejection for
  `io.input`/`io.output`/`io.lines` (string and number), normal `FILE*` type
  errors, absent `io` without streams, explicit `Modules` selection, any single
  host stream enabling stdio-only `io`, `Stream.Null` fallback for missing
  streams, no-filename `loadfile()` and `dofile()` with `StandardInput`,
  catchable missing-stdin errors for both, `io.read()` followed by
  `loadfile()`/`dofile()` sharing buffered input on a non-seekable stream,
  buffered binary-dump stdin through `loadfile()` on seekable and non-seekable
  streams, repeated `loadfile()` after success and syntax-error consumption
  seeing EOF, non-seekable and seekable UTF-8/UTF-16/UTF-32 BOM stdin and
  host-stream readability after load, split surrogate input and line-ending
  surrogates followed by `loadfile()` on seekable and non-seekable streams,
  invalid UTF-8 (0xFF, 0xC2, and consecutive/mixed invalid prefixes) before
  `loadfile()`, UTF-16 lone-surrogate alignment, short-read BOM detection for
  UTF-8/UTF-16LE/UTF-16BE/UTF-32LE on seekable and non-seekable streams plus
  UTF-32BE on seekable streams, exact
  seek offsets inside a BOM and seeking back to zero before and after
  `loadfile()`, line and numeric reads after seeking back to BOM start, repeated
  seekable UTF-16 BOM loads after seek-back, UTF-16 BOM
  encoding retention across non-seekable binary-dump handoffs for both trailing
  reads and a second `loadfile()`, BOM probing stopping when a UTF-8 prefix is
  ruled out, direct BOM-prefixed binary dumps with and without trailing bytes
  including after `io.read(0)`, trailing UTF-8 BOMs after a binary dump kept as
  data, double-BOM inputs keeping the second BOM as data
  with exact raw positions, strict seekable live streams rejecting reads past one
  ASCII byte, a live non-seekable stream serving one NUL byte without a second
  read, flattened prefix-stream depth across repeated handoffs,
  binary dumps after a BOM preamble with no draining of trailing
  stdin bytes (and a strict stream that rejects reads past the dump), clearing
  a pending surrogate on seek, a filtering subclass without an explicit
  capability override keeping `io` absent, and a reflection test that all
  `StdIoModule` callbacks/init carry `[Preserve]`.
- Independent adversarial reviews: found no file-system/process reachability;
  follow-ups addressed were `[Preserve]` linker rooting, catchable missing-stdin
  `loadfile`/`dofile`, the UPM package docs link, negative/partial-stream test
  gaps, no-filename `dofile()` success coverage, and `LuaEngineOptions` XML
  remarks for the limited-platform missing-stream fallback.
- OpenAI reviews: the platform-filter authority finding was addressed with the
  explicit `IPlatformAccessor.SupportsStdIoOnlyModule()` capability (default
  false, opted in only by the exact built-in `LimitedPlatformAccessor` type;
  subclasses must override it explicitly) plus a filtering-subclass negative
  control; `LuaEngineOptions` remarks and the streaming docs were updated to
  match. A follow-up finding that `io.read()` could lose buffered input before
  `loadfile()`/`dofile()` was addressed by aligning seekable streams,
  synchronizing them after raw loading, and capturing non-seekable raw input
  bytes through `RecordingReadStream` for binary-safe `LoadStream`, with
  regression tests on Lua 5.1–5.5. A CodeRabbit finding that a second
  `loadfile()` could re-read stale seekable stdin was fixed by the post-load
  synchronization (including failure exits). Final adversarial review findings
  (host `StandardInput` disposal, UTF-16/UTF-32 BOM preservation, split
  surrogate count/alignment, invalid UTF-8 raw byte tracking including decoder
  lookahead, seekable BOM seek-back, short preamble reads, recursion/record
  buffer growth, and retained/quadratic recording buffer) were all fixed with
  regression coverage. Later findings (short-read non-seekable BOM probing,
  exact BOM seek coordinates, binary dump preamble closed-stream handling, and
  preserving trailing stdin bytes after a binary chunk without draining) were
  fixed in the final follow-up with regression coverage; preserving preamble and
  encoding state across repeated handoffs, stopping BOM probing once a prefix
  is ruled out, preserving a second BOM as data, and detecting BOMs before
  direct binary-dump loads were fixed in the final follow-up too. OpenAI's byte-counted
  fixed-length read finding reflects the pre-existing UTF-16 string-backed `io`
  model tracked by
  [#201](https://github.com/Ambiguous-Interactive/NovaSharp/issues/201); this
  PR keeps the shared `StreamFileUserDataBase` character semantics rather than
  changing Lua string representation.
- CI diagnosis: the `b34be52b` Ubuntu `dotnet-tests` run hit a timing failure in
  `CompilerDispatchFoldingTUnitTests.DebuggerAttachedFromAnotherThreadDuringPlainLoopSwitchesToInstrumentedLoop`
  (`callbackEntered.Wait(10s)` timed out under parallel load). Changed its
  producer to a dedicated `LongRunning` task and raised the wait ceiling to 30s
  so threadpool saturation cannot fail the handoff test; focused rerun passed.
- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- Focused `LimitedPlatformStdIoModuleTUnitTests` — 137 passed, 0 failed.
- Focused `IoModule` — 386 passed; `NovaSharpFacadeSmokeTUnitTests` — 161
  passed.
- `./scripts/test/quick.sh --full` — 17,351 passed, 0 failed, 0 skipped.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,237
  snippets, 533 NovaSharp-only, 1,704 comparable (new fixture is
  NovaSharp-only and standalone; corpus counts unchanged).
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 UPM package
  builds with the existing 4-DLL runtime payload.
- Documentation/naming/spelling audits, namespace, branding, lints, Markdown
  formatting/links, `python3 tools/test_lua_fixture_metadata.py` — clean.
- Lua comparison 5.1–5.5: 5.1 (1127 pass / 236 both-error), 5.2 (924 / 178),
  5.3 (1115 / 292), and 5.5 (1295 / 314) match reference exactly with zero
  mismatches or ratchet changes. 5.4 reproduces only the two known devcontainer
  reference artifacts (`local lua5.4` 5.4.4 vs CI 5.4.7):
  `TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength`
  and `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder`.
- `bash ./scripts/dev/pre-commit.sh` — passed (including CSharpier, Markdown,
  documentation/naming/spelling audits, fixture catalog, branding, namespace,
  lints, skill index).

## Residual

- Unity Editor (Mono), IL2CPP player, and WebGL execution of the updated
  `IL2CPPSpotCheck` sample still needs a licensed Unity runner; the sample code
  and `stdio=ok` field are ready and the remaining evidence is tracked by
  [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).
- Unity 6 generator scope evidence in
  [#344](https://github.com/Ambiguous-Interactive/NovaSharp/issues/344) and
  removal of unreachable reflection descriptor machinery in
  [#339](https://github.com/Ambiguous-Interactive/NovaSharp/issues/339) remain
  open B2 work.
- Fixed-length `io.read(n)` counts UTF-16 characters across the shared stream
  file userdata; byte-counted reads depend on the Lua string representation
  research gate in
  [#201](https://github.com/Ambiguous-Interactive/NovaSharp/issues/201) and are
  unchanged here.
- On a non-seekable stream returning one byte per read, a lone NUL is treated
  as a complete character rather than waiting for a possible UTF-32BE BOM
  prefix; normal batch reads and seekable short-read streams still detect
  UTF-32BE BOMs.
