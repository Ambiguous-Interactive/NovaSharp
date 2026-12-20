# Session 303 — mutable value-type bindings and reflection-free bound-object reads

Closes [#353](https://github.com/Ambiguous-Interactive/NovaSharp/issues/353),
[#355](https://github.com/Ambiguous-Interactive/NovaSharp/issues/355), and
[#357](https://github.com/Ambiguous-Interactive/NovaSharp/issues/357). Lua
library, parser, and VM semantics are unchanged, and the bytecode format and
Unity payload dependencies are unchanged. Generated interop now rejects a
matching object wrapped by another descriptor as a receiver or bound-type
argument with a bad-argument error.

## Backlog and CI review

- Open issues: 127 across three pages (100 + 27 + 0; pagination exhausted by
  explicit page requests). No open or draft pull requests.
- `main` CI was green at `4d9b8469` (`Tests`, `CSharpier`, `Benchmarks`, and
  pages deployment all success).
- Prioritized host-facing interop API gaps that affect Unity/IL2CPP hosts and
  ordinary consumers: value-type members were read-only and bound-object reads
  still went through the general converter path.

## Change

- **Mutable value-type bindings ([#353]).** Generated bindings now expose
  non-`readonly` struct instance methods, setters, setter-only properties, and
  writable fields because bound structs already live in a runtime-owned box.
  The generator and analyzer dropped the value-type receiver/accessor gates and
  the now-unused reference-type plumbing; mutations stay on the bound copy and
  leave the host's original unchanged. The `CounterApi` golden source and the
  `docs/HostApi.md` bindable-shape table match the new behavior.
- **Reflection-free host reads ([#355]).** Added public
  `LuaValue.TryGetObject<T>(out T instance) where T : ILuaObject`, backed by
  `LuaObjectType<T>.TryGetBoundObject`. It accepts generated userdata for `T`
  or a derived bound type and returns a copy for a value type. `B0Samples` now
  reads a bound object from a host callback without reflection; `Read<T>` keeps
  its general converter route with a doc pointer to the typed path.
- **Generated-binding-only receivers ([#357]).** `LuaObjectType<T>` storage
  checks now require the `ILuaObjectTypeDescriptor` marker, so a userdata
  wrapper using another descriptor is rejected as a generated method receiver
  and bound-type argument while derived generated values still pass.
- **GC-safe callback return paths.** Tier-1 JIT compilation exposed a stale
  `LuaValue` return-buffer slot in the VM callback dispatch path: legacy
  callbacks returned through a non-inlined wrapper, and the userdata index path
  left its out value uninitialized, so a host callback forcing GC could observe
  a discarded table from an earlier callback. Callback dispatch now writes into
  an initialized `ref LuaValue`, legacy fixed-arity helpers inline into the
  caller, and index locals are default-initialized. The existing
  `HostCallbackReleasesDeferredValueStackSlots` test now warms the callback
  paths so the regression is deterministic without unrelated tests.
- Added NovaSharp-only fixtures for mutable struct copies, host callback reads,
  and descriptor rejection, plus generator/analyzer C# coverage across Lua
  5.1–5.5. Corpus extraction remains 2,065 snippets with curated metadata
  preserved.

## Validation

- Red gate: new analyzer acceptance test failed on `4d9b8469` with two `NS0003`
  diagnostics for mutable struct members.
- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 16,130 passed, 0 failed, 0 skipped.
- `dotnet run --project src/samples/WallstopStudios.NovaSharp.B0Samples/WallstopStudios.NovaSharp.B0Samples.csproj -c Release --no-build`
  — exit 0, `generated: name=champion; remaining=75; healed=85; health=85;
  described=champion at 85; callback=85`.
- `bash scripts/packaging/build-unity-package.sh` — passed; the UPM payload and
  generated interop analyzer are unchanged.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,065
  snippets; `python3 tools/test_lua_fixture_metadata.py` — 3 passed;
  `python3 tools/LuaCorpusExtractor/test_lua_corpus_extractor_v2.py` — 37 passed.
- `bash ./scripts/dev/pre-commit.sh` — passed (CSharpier, Markdown, naming,
  spelling, fixture catalog, plan hygiene, suppressions, test lint, skill index,
  Liquid).
- Reference Lua comparison: N/A — every changed behavior is NovaSharp-only host
  interop covered by five-version C# fixture tests; no Lua library, parser, or
  VM semantics changed.

## Residual

- [#358](https://github.com/Ambiguous-Interactive/NovaSharp/issues/358) remains
  open for analyzer edge cases and geometric method-cache growth.
- [#344](https://github.com/Ambiguous-Interactive/NovaSharp/issues/344) and
  [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294) remain
  open for Unity Editor/player execution evidence, which needs a licensed Unity
  runner unavailable in this devcontainer.
- `PLAN.md` is unchanged: this slice closed open interop follow-ups rather than
  a listed milestone item.
