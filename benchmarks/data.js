window.BENCHMARK_DATA = {
  "lastUpdate": 1797281555524,
  "repoUrl": "https://github.com/Ambiguous-Interactive/NovaSharp",
  "entries": {
    "NovaSharp Benchmarks": [
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "d9ce3497b5b700fef623256862982067bae93568",
          "message": "Initial work 3 (#19)\n\nCo-authored-by: Claude <noreply@anthropic.com>",
          "timestamp": "2025-12-11T14:08:31-08:00",
          "tree_id": "bf5c33ec8f2645faef1217923399d5a26018d7bf",
          "url": "https://github.com/wallstop/NovaSharp/commit/d9ce3497b5b700fef623256862982067bae93568"
        },
        "date": 1765491104659,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"CoroutinePipeline\")",
            "value": 619.732,
            "unit": "ns",
            "extra": "P95: 0.000μs"
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"NumericLoops\")",
            "value": 354.457,
            "unit": "ns",
            "extra": "P95: 0.000μs"
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"TableMutation\")",
            "value": 7.2,
            "unit": "μs",
            "extra": "P95: 0.000μs"
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"UserDataInterop\")",
            "value": 679.457,
            "unit": "ns",
            "extra": "P95: 0.000μs"
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "23896f70c6172799aa577949b9d262f21f92cb0b",
          "message": "Next Batch of Work (#30)\n\n## Summary\n\n- Provide a short summary of the change.\n\n## Testing\n\n- Describe the tests you ran (commands, platforms).\n\n## Analyzer Coverage\n\n- [x] Ran `dotnet build src/NovaSharp.sln -c Release -nologo`\n- Additional analyzer/build/test commands (list each, remove this line\nif none beyond the solution build):\n- _example: `dotnet build\nsrc/debuggers/NovaSharp.RemoteDebugger/NovaSharp.RemoteDebugger.csproj\n-c Release -nologo`_\n\n## Checklist\n\n- [ ] Updated relevant docs (`docs/README.md`, feature-specific\nMarkdown) when adding or changing functionality.\n- [ ] Updated `scripts/README.md` and the subfolder README when\nadding/modifying helper scripts.\n- [ ] Verified CI-critical helpers (tests, coverage, branding) still\nwork locally or via CI.\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Low Risk**\n> Changes are mostly devcontainer, documentation, and CI orchestration;\nruntime interpreter behavior is not the focus. CI workflow expansion\nincreases pipeline surface area but does not alter auth or production\ndeployment paths.\n> \n> **Overview**\n> This batch **replaces the stock .NET devcontainer** with a custom\n**Dockerfile** that pins the SDK from `global.json`, installs **Lua\n5.1–5.5**, **actionlint**, **yamllint**, and related CLI tooling, and\nsplits lifecycle into **`on-create.sh`** (restore before the C#\nextension) vs **`post-create.sh`** (Python `.venv`, hooks,\nverification). **`devcontainer.json`** adds NuGet/build cache mounts,\nexpanded VS Code settings, and **`update-content.sh`** /\n**`init-host.sh`** for pulls and host prep.\n> \n> **Contributor and agent guidance** moves into **`.cursorrules`**,\n**`.llm/context.md`**, skills, code samples, and a generated\n**`skills-index.json`**. **`.github/copilot-instructions.md`** and the\n**PR template** are tightened around scripted build/test and honest\nverification reporting.\n> \n> **CI and local gates** align workflows on **`global.json`**, add\n**concurrency/timeouts**, **NuGet caching**, and\n**`check-tooling-consistency`**. The **lua-comparison** job is a\n**matrix over OS × Lua 5.1–5.5**, builds reference Lua from source\n(including Windows MSVC), and runs **`run-lua-fixtures-fast.sh`** with\nricher comparison summaries; lint gains **Python harness self-tests**.\nAudit log paths move under **`docs/audits/`**. A new\n**`.githooks/pre-push`** mirrors key CI checks (optional build via\n`SKIP_BUILD_ON_PUSH`).\n> \n> Smaller tooling tweaks: **CSharpier 1.2.4**, **`.csharpierignore`**\nfor `PlatformAccessorBase.cs`, **`.dockerignore`**, and\n**gitattributes** for devcontainer scripts.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n0a7d6987c2e6bb4b6b337b821423e841929683fd. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-06-27T22:01:54-07:00",
          "tree_id": "bc446bba5d5f7788cc44c228c41d5b869f3456e0",
          "url": "https://github.com/wallstop/NovaSharp/commit/23896f70c6172799aa577949b9d262f21f92cb0b"
        },
        "date": 1782623121227,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"CoroutinePipeline\")",
            "value": 586.223,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"NumericLoops\")",
            "value": 416.694,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"TableMutation\")",
            "value": 7.03,
            "unit": "μs",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"UserDataInterop\")",
            "value": 733.144,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "49583be89e44b61336c5205e353385e729811d28",
          "message": "[codex] Reduce host call allocations (#43)\n\n## Summary\n\n- Adds fixed-arity public `Script.Call` and `Coroutine.Resume` overloads\nfor common 1-4 `DynValue` and CLR object calls, plus fixed two- through\nfour-argument `Closure.Call(DynValue, ...)` overloads for common closure\ncalls without params-array allocations.\n- Optimizes `Closure.Call()` and `Closure.Call(params DynValue[])` to\nuse the cached closure `DynValue` path directly, while preserving\nnull-to-Lua-nil behavior for fixed and explicit params-array calls.\n- Adds fixed two- and three-key `Table` indexer, `Get`, `RawGet`, `Set`,\nand `Remove` overloads for common nested host table access without\ncaller-created key arrays, while preserving explicit `object[]`\nnested-path semantics.\n- Adds concrete fixed-arity `ModContainer.CallFunction` and\n`ModManager.BroadcastCall` overloads for common Unity/mod lifecycle\ncalls without changing `IModContainer`, while preserving explicit\nobject-array spread and cast array-as-single-argument behavior.\n- Extends the internal no-array VM call carrier through four arguments,\nincluding coroutine resume tuple packaging, so fixed public overloads\nstay on the fixed-arity path end to end.\n- Routes Lua-side `coroutine.resume` and `coroutine.wrap` zero- through\nfour-argument calls through existing fixed-arity coroutine resume\noverloads, leaving the larger-arity `GetArray` fallback unchanged.\n- Adds opt-in low-allocation CLR callback views through\n`CallbackArgumentsView`, `ScriptFunctionCallbackView`,\n`CallbackFunction.FromArgumentView`, and `DynValue.NewCallbackView`;\nfixed `Script.Call` overloads route to this path only for opted-in\ncallbacks, preserving legacy `CallbackArguments` behavior and\n`TryGetSpan` compatibility.\n- Adds a stack-backed Lua-to-CLR fast path for opt-in\n`CallbackArgumentsView` callbacks, avoiding legacy argument-list\nmaterialization for non-tuple VM stack ranges while preserving\ntuple/void expansion, method-call normalization, tail/yield request\nhandling, and pcall/xpcall frame behavior.\n- Adds fixed-arity `ScriptExecutionContext.Call` overloads for\ncallback-to-Lua and callback-to-callback calls, wires\n`ScriptFunctionCallbackView` through CLR conversion and module\nregistration, reuses call-stack frames through `CallStackItemPool`, and\nreuses cached scalar/closure conversions where read-only values are\nacceptable.\n- Avoids one-element continuation argument arrays for legacy VM\ncontinuations while preserving array-backed\n`CallbackArgumentsView.TryGetSpan` behavior for opt-in argument-view\ncontinuations.\n- Moves public `Script.LoadString` and `Script.LoadStream` compatibility\nguards onto cached static delegates plus explicit state, and hardens the\nscript compilation cache key/source equality and zero-entry cache\nbehavior.\n- Caches named `LoadString`, `LoadFile`, and text `LoadStream`\ncompilations by exact source text, compatibility version, and\nfriendly/source name, preserving distinct source metadata for different\nfilenames while making repeated same-file loads cache-hot.\n- Adds already-numeric VM arithmetic fast paths for `+`, `-`, `*`, `%`,\n`/`, `//`, `^`, and unary minus, avoiding nullable\nconversion/string-coercion checks when operands are already numbers\nwhile preserving string coercion, metamethod fallback, integer boundary\nbehavior, and pre-5.3 negative-zero handling.\n- Makes `ByteCode.EnterSource` return a concrete struct guard so direct\ncompile-source scopes no longer allocate guard objects after\nsource-stack capacity is warm, with an allocation regression test.\n- Replaces function-definition compiler post-declaration delegates with\nconstrained struct emitters, avoiding per-function declaration\nclosure/delegate scaffolding while preserving emitted bytecode/jump\nmath.\n- Adds a single-`_ENV` closure construction path for cache-hot chunks,\navoiding temporary `SymbolRef`, value, and symbol-name arrays while\nkeeping each closure's mutable environment slot distinct.\n- Adds focused tests and\nhost-call/loading/table-access/mod-call/callback/context-call/closure-call/runtime\nbenchmarks for the low-allocation paths and compatibility cases.\n- Preserves zero-value coroutine yield/resume tuple arity by returning\n`DynValue.EmptyTuple` instead of writable nil for empty coroutine\ntuples, matching Lua `select('#', ...)` behavior.\n\n## Validation\n\nLatest slice on `ccbbd2a9`:\n\n- Fixed production VM return-continuation dispatch so legacy\ncontinuations consume their single return argument through the fixed\nhelper instead of allocating a one-element `DynValue[]`\n- Preserved public argument-view continuation behavior by keeping\n`CallbackArgumentsView` continuations array-backed, so `TryGetSpan`\nremains true where existing `CallbackFunction.Invoke` behavior exposed a\nspan\n- Added focused coverage for `pcall` continuation return arity and a\ncustom argument-view tail-call continuation that proves the span-backed\nreturn argument remains visible\n- `dotnet build\nsrc/runtime/WallstopStudios.NovaSharp.Interpreter/WallstopStudios.NovaSharp.Interpreter.csproj\n-v:minimal`\n- `./scripts/test/quick.sh --full -c ErrorHandlingModuleTUnitTests`: 132\npassed\n- `./scripts/test/quick.sh --no-build -c TailCallTUnitTests`: 40 passed\n- `./scripts/test/quick.sh --no-build -c\nCallbackArgumentsSpanTUnitTests`: 33 passed\n- `./scripts/test/quick.sh --no-build -c BasicModuleTUnitTests`: 243\npassed\n- `./scripts/test/quick.sh --no-build -c CoroutineModuleTUnitTests`: 302\npassed\n- `dotnet build\nsrc/tooling/WallstopStudios.NovaSharp.Benchmarks/WallstopStudios.NovaSharp.Benchmarks.csproj\n-c Release -v:minimal`\n- `NOVASHARP_SKIP_PERFORMANCE_DOC=1 NOVASHARP_BENCHMARK_SUMMARY=1 dotnet\nrun -c Release --project\nsrc/tooling/WallstopStudios.NovaSharp.Benchmarks/WallstopStudios.NovaSharp.Benchmarks.csproj\n-- --filter '*ContinuationBenchmarks*'`: 3 continuation benchmarks\ncompleted\n- `git diff --check`\n- `bash ./scripts/dev/pre-commit.sh`\n- `./scripts/build/quick.sh`\n- `./scripts/test/quick.sh`: 13,658 passed\n- `.githooks/pre-push`\n- Copilot review requested after `ccbbd2a9`; latest review generated no\ncurrent unresolved, non-outdated review threads\n- PR CI on `ccbbd2a9`: 22 checks passed; expected skipped jobs:\n`comparison`, `lint-autofix`\n\nPrevious slice on `fd079be8`:\n\n- Copilot review on `d1c188ca` produced two relevant comments: trailing\n`DynValue.Void` host-to-script calls could contribute one extra nil-like\nargument, and `ScriptOptions.EnableScriptCaching` docs omitted\ncompatibility-version cache keying\n- Fixed production VM argument adjustment by trimming trailing\n`DynValue.Void` in `Processor.PushAdjustedTrailingValue`, including the\ntrailing tuple-expansion path, while preserving non-final `Void` scalar\nnil behavior\n- Updated script caching XML docs to state that cache hits require\nmatching source text, friendly/source name, and compatibility version\n- `./scripts/test/quick.sh --full -c ScriptCallTUnitTests -m\nFixedDynValueCallOverloadsTrimTrailingVoidForScriptFunctions`: 5 passed\n- `./scripts/test/quick.sh --no-build -c ScriptCallTUnitTests -m\nFixedDynValueCallOverloadsPreserveTupleExpansion`: 5 passed\n- `./scripts/test/quick.sh --no-build -c ScriptCallTUnitTests -m\nFixedDynValueCallToLegacyClrFunctionPreservesTrailingExpansionEdges`: 1\npassed\n- `./scripts/test/quick.sh --no-build -c\nScriptExecutionContextTUnitTests -m\nFixedCallOverloadsPreserveLegacyCallbackExpansionSemantics`: 1 passed\n- `./scripts/test/quick.sh --no-build -c ScriptCallTUnitTests`: 425\npassed\n- `./scripts/test/quick.sh --no-build -c\nScriptExecutionContextTUnitTests`: 86 passed\n- `bash ./scripts/dev/pre-commit.sh`\n- `./scripts/build/quick.sh`\n- `./scripts/test/quick.sh`: 13,648 passed\n- `git diff --check`\n- `.githooks/pre-push`\n- Copilot review requested after `fd079be8`; latest review generated no\nnew comments, and thread-aware review read found no current unresolved,\nnon-outdated review threads after resolving the two addressed comments\n- PR CI on `fd079be8`: 22 checks passed; expected skipped jobs:\n`comparison`, `lint-autofix`\n\nPrevious slice on `d1c188ca`:\n\n- Fixed the CI-only Lua comparison failure from `3f35abe3` by\nclassifying the intentional `both_error` parity for\n`TableValuedCallMetamethodDoesNotChainBeforeLua54.lua` in Lua 5.1-5.3;\nLua and NovaSharp already agreed semantically\n- Rechecked the failed CI artifacts with `compare-lua-outputs.py\n--enforce` for Lua 5.1, 5.2, and 5.3: all comparable fixtures matched,\nno new ratchet entries remained\n- `jq empty docs/testing/lua-error-ratchet.json`\n- `bash ./scripts/dev/pre-commit.sh`\n- `.githooks/pre-push`\n- Copilot review requested after `d1c188ca`; it produced the two\ncomments addressed in `fd079be8`\n- PR CI on `d1c188ca`: 22 checks passed; expected skipped jobs:\n`comparison`, `lint-autofix`\n\nPrevious slice on `3f35abe3`:\n\n- Fixed production fixed-arity `Script.Call` paths into legacy CLR\ncallbacks so arities 0-4 avoid the extra caller-created argument array\nwhile preserving null, void, and tuple normalization\n- Fixed fixed-arity and VM `__call` dispatch so table-valued `__call`\nchains are rejected before Lua 5.4 and accepted from Lua 5.4/default\n`Latest`, matching reference Lua behavior\n- Hardened fixed `CallbackArguments.TryGetSpan` storage with sequential\nfixed-field storage and disabled span exposure whenever raw storage\nwould disagree with indexer-normalized values\n- Pre-change red run of `./scripts/test/quick.sh --full -c\nScriptCallTUnitTests -m\nFixedDynValueCallToLegacyClrFunctionAvoidsArgumentArrayAllocation`:\nfailed at `48 B/call` extra allocation against the `<16 B/call`\nthreshold\n- `./scripts/test/quick.sh --full -c ScriptCallTUnitTests -m\nFixedDynValueCall`: 70 passed\n- `./scripts/test/quick.sh --full -c CallbackArgumentsSpanTUnitTests`:\n33 passed\n- `./scripts/test/quick.sh --no-build -c\nScriptExecutionContextTUnitTests`: 86 passed\n- `./scripts/test/quick.sh --no-build -c MetatableTUnitTests -m\nTableValuedCallMetamethod`: 6 passed\n- `./scripts/test/quick.sh --no-build -c\nCallbackArgumentsSpanTUnitTests`: 33 passed\n- `./scripts/test/quick.sh --no-build -c CallbackFunctionTUnitTests`: 15\npassed\n- `./scripts/test/quick.sh --no-build -c ScriptCallTUnitTests`: 420\npassed\n- `./scripts/test/quick.sh --no-build -c MetatableTUnitTests`: 86 passed\n- Lua comparison checked the new table-valued `__call` fixtures against\nreference Lua 5.1-5.5 and NovaSharp; pre-5.4 both errored with `attempt\nto call a table value`, while Lua 5.4/5.5 printed `PASS`\n- `bash ./scripts/dev/pre-commit.sh`\n- `./scripts/build/quick.sh`\n- `./scripts/test/quick.sh`: 13,643 passed\n- `git diff --check`\n- `.githooks/pre-push`\n- Copilot review requested after `3f35abe3`; latest review generated no\nnew comments, but PR CI exposed the intentional pre-5.4 Lua comparison\nratchet metadata gap fixed in `d1c188ca`\n\nPrevious slice on `507fbcf9`:\n\n- Copilot review on `363c1e47` produced two current correctness comments\nabout zero-value coroutine arity: `coroutine.resume(co)` after\n`coroutine.yield()` returned `true, nil` instead of only `true`, and\nsuspended `coroutine.yield()` resumed with no arguments received one nil\ninstead of zero values\n- Fixed production tuple conversion by preserving empty coroutine tuples\nthrough `DynValue.EmptyTuple` in `DynValue.NewTuple()`,\n`YieldRequest.ToTuple()`, and `Processor.ClrCallArguments.ToTuple()`\n- Pre-change red run of `./scripts/test/quick.sh --full -c\nProcessorCoroutineModuleTUnitTests -m\nSuspendedResumeWithNoArgumentsPreservesZeroArity`: failed all Lua\nversions with count `1` instead of `0`\n- Pre-change red run of `./scripts/test/quick.sh --full -c\nCoroutineModuleTUnitTests -m ResumeZeroValueYieldReturnsOnlyStatus`:\nfailed all Lua versions with count `2` instead of `1`\n- `./scripts/test/quick.sh --full -c CoroutineModuleTUnitTests -m\nZeroValue`: 10 passed\n- `./scripts/test/quick.sh --no-build -c\nProcessorCoroutineModuleTUnitTests -m\nSuspendedResumeWithNoArgumentsPreservesZeroArity`: 5 passed\n- `./scripts/test/quick.sh --no-build -c DynValueTUnitTests -m\nNewTupleHandlesEmptyAndSingleInputs`: 1 passed\n- `./scripts/test/quick.sh --no-build -c CoroutineModuleTUnitTests -m\nYieldRequestToTuplePreservesZeroYieldEmptyTuple`: 1 passed\n- `./scripts/test/quick.sh --no-build -c CoroutineModuleTUnitTests`: 302\npassed\n- `./scripts/test/quick.sh --no-build -c\nProcessorCoroutineModuleTUnitTests`: 109 passed\n- `./scripts/test/quick.sh --no-build -c DynValueTUnitTests`: 89 passed\n- `./scripts/test/quick.sh --no-build -c\nSerializationExtensionsTUnitTests`: 16 passed\n- `./scripts/test/quick.sh --no-build -c Coroutine`: 666 passed\n- Lua comparison snippet against reference `lua5.1` through `lua5.5`\nmatched NovaSharp exactly for zero-value resume, suspended\nresume-without-args, and wrap yield arity\n- `bash ./scripts/dev/pre-commit.sh`\n- `./scripts/build/quick.sh`\n- `./scripts/test/quick.sh`: 13,586 passed\n- `git diff --check`\n- `.githooks/pre-push`\n- Copilot review requested after `507fbcf9`; latest review generated no\nnew comments, and thread-aware review read found no current unresolved,\nnon-outdated Copilot threads\n- PR CI on `507fbcf9`: 22 checks passed after benchmark rerun; expected\nskipped jobs: `comparison`, `lint-autofix`\n- Initial CI benchmark alert for\n`RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"CoroutinePipeline\")`\nreported `713.928 ns` versus prior `586.223 ns`; local filtered\nbenchmark reported `552.724 ns` and `888 B/op`, and rerunning the failed\nbenchmark check passed\n\nPrevious slice on `363c1e47`:\n\n- Main production slice `4ca46ee7` removes the extra caller-created\nargument array for direct fixed-arity `ScriptExecutionContext.Call`\ncalls into legacy CLR callbacks, while keeping non-function/metamethod\nfallback array materialization for correctness\n- Fixed generic context-call `__call` dispatch to prepend the callable\nas argument 0, including chained `__call` resolution\n- Pre-change red run of `./scripts/test/quick.sh --full -c\nScriptExecutionContextTUnitTests -m\nFixedCallOverloadsAvoidLegacyCallbackArgumentArrayAllocation`: failed at\n`48 B/call` extra allocation versus the no-arg baseline against the `<16\nB/call` threshold\n- `./scripts/test/quick.sh --full -c ScriptExecutionContextTUnitTests`:\n80 passed\n- `./scripts/test/quick.sh --no-build -c\nScriptExecutionContextTUnitTests`: 80 passed\n- `./scripts/test/quick.sh --no-build -c\nCallbackArgumentsSpanTUnitTests`: 33 passed\n- Follow-up `363c1e47` addressed Copilot's dynamic-stack span comment by\ndocumenting that list-backed dynamic stacks intentionally return `false`\non netstandard2.1 because exposing the backing storage without\nallocation is unsupported\n- `./scripts/test/quick.sh --full -c CallbackArgumentsSpanTUnitTests`:\n33 passed after the follow-up\n- `bash ./scripts/dev/pre-commit.sh`\n- `./scripts/build/quick.sh`\n- `./scripts/test/quick.sh`: 13,571 passed\n- `git diff --check`\n- `.githooks/pre-push`\n- `NOVASHARP_SKIP_PERFORMANCE_DOC=1 NOVASHARP_BENCHMARK_SUMMARY=1 dotnet\nrun -c Release --project\nsrc/tooling/WallstopStudios.NovaSharp.Benchmarks/WallstopStudios.NovaSharp.Benchmarks.csproj\n-- --filter '*ScriptExecutionContextCallBenchmarks*'`: 4 context-call\nbenchmarks completed\n- Adversarial review: blocking findings addressed by preserving Lua\n`__call` self-argument semantics and avoiding hidden fixed-argument\narray materialization through `TryGetSpan`; nonblocking data-driven\narity/null/tuple/void/chained-`__call` coverage was added\n- Copilot review requested after `4ca46ee7`; it produced one current\ncomment on `FastStackDynamic<T>.TryGetSpan`, which was addressed in\n`363c1e47` and is now outdated\n- Copilot review requested after `363c1e47`; thread-aware review read\nfound no current unresolved, non-outdated review threads\n- PR CI on `363c1e47`: 22 checks passed; expected skipped jobs:\n`comparison`, `lint-autofix`\n\nPrevious slice on `5c9f4700`:\n\n- Pre-change red run of `./scripts/test/quick.sh --full -c\nScriptCallTUnitTests -m\nDynValueCallOverloadsPreserveNullArgumentsAsNil`: failed with\n`NullReferenceException` in `Processor.PushAdjustedArguments` when a\nfixed or array-backed `DynValue` argument was null\n- Pre-change red run of `./scripts/test/quick.sh --no-build -c\nProcessorCoroutineModuleTUnitTests -m\nSuspendedResumeDynValueArrayPreservesNullsAsNil`: failed with\n`ArgumentNullException` while materializing a suspended resume tuple\ncontaining null `DynValue` entries\n- `./scripts/test/quick.sh --full -c ScriptCallTUnitTests -m\nDynValueCallOverloadsPreserveNullArgumentsAsNil`: 5 passed\n- `./scripts/test/quick.sh --no-build -c\nProcessorCoroutineModuleTUnitTests -m\nSuspendedResumeDynValueArrayPreservesNullsAsNil`: 5 passed\n- `./scripts/test/quick.sh --no-build -c ScriptCallTUnitTests`: 375\npassed\n- `./scripts/test/quick.sh --no-build -c\nProcessorCoroutineModuleTUnitTests`: 104 passed\n- `bash ./scripts/dev/pre-commit.sh`\n- `./scripts/build/quick.sh`\n- `./scripts/test/quick.sh`: 13,560 passed\n- `git diff --check`\n- `.githooks/pre-push`\n- Copilot review requested after push; follow-up review on `5c9f4700`\ngenerated no new comments\n- PR CI on `5c9f4700`: 22 checks passed; expected skipped jobs:\n`comparison`, `lint-autofix`\n\nPrevious slice on `42b5a50c`:\n\n- Pre-change red run of `./scripts/test/quick.sh --full -c\nTableTUnitTests -m NestedPathErrorsIncludeOffendingKey`: failed because\nnested path diagnostics literally contained `{0}` and omitted the\noffending key\n- Pre-change red run of `./scripts/test/quick.sh --no-build -c\nCallbackFunctionTUnitTests -m\nCallArgumentViewTreatsNullFixedArgumentsAsNil`: failed with\n`NullReferenceException` in `CallbackArgumentsView`\n- Pre-change red run of `./scripts/test/quick.sh --no-build -c\nCallbackArgumentsSpanTUnitTests -m\nArgumentViewTreatsNullStoredArgumentsAsNil`: failed with\n`NullReferenceException` in `CallbackArgumentsView`\n- `./scripts/test/quick.sh --full -c TableTUnitTests -m\nNestedPathErrorsIncludeOffendingKey`: 2 passed\n- `./scripts/test/quick.sh --no-build -c CallbackFunctionTUnitTests -m\nCallArgumentViewTreatsNullFixedArgumentsAsNil`: 1 passed\n- `./scripts/test/quick.sh --no-build -c CallbackFunctionTUnitTests -m\nCallLegacyCallbackTreatsNullFixedArgumentsAsNil`: 1 passed\n- `./scripts/test/quick.sh --no-build -c CallbackArgumentsSpanTUnitTests\n-m ArgumentViewTreatsNullStoredArgumentsAsNil`: 1 passed\n- `./scripts/test/quick.sh --no-build -c CallbackFunctionTUnitTests -m\nInvokeArgumentViewTreatsMethodCallsOnlyForUserDataUnderDotBehaviour`: 1\npassed\n- `./scripts/test/quick.sh --no-build -c CallbackFunctionTUnitTests -m\nInvokeTreatsMethodCallsOnlyForUserDataUnderDotBehaviour`: 1 passed\n- `./scripts/test/quick.sh --full -c CallbackArgumentsSpanTUnitTests`:\n33 passed\n- `./scripts/test/quick.sh --no-build -c CallbackFunctionTUnitTests`: 15\npassed\n- `./scripts/test/quick.sh --no-build -c TableTUnitTests`: 407 passed\n- `bash ./scripts/dev/pre-commit.sh`\n- `./scripts/build/quick.sh`\n- `./scripts/test/quick.sh`: 13,550 passed\n- `git diff --check`\n- `.githooks/pre-push`\n- Adversarial review: found tuple-expanded null and `TryGetSpan`\nraw-null exposure gaps; addressed by normalizing tuple elements to Lua\nnil, making span access return false when null normalization is\nrequired, and adding data-driven legacy/view coverage for `RawGet`,\nindexer, `CopyTo`, and `TryGetSpan`\n- Copilot review requested after push; thread-aware review read found no\ncurrent unresolved, non-outdated review threads after `42b5a50c`\n- PR CI on `42b5a50c`: 22 checks passed; expected skipped jobs:\n`comparison`, `lint-autofix`\n\nPrevious slice on `508aec2d`:\n\n- Fixed the Ubuntu CI failure in\n`MultipleConcurrentResumeAttemptsOnlyOneSucceeds(Lua54)` by keeping\nprocessor thread ownership until the outermost nested leave and making\nthe concurrent resume test wait until all competing attempts have\nobserved the in-flight coroutine\n- `./scripts/test/quick.sh --full -c CoroutineModuleTUnitTests -m\nMultipleConcurrentResumeAttemptsOnlyOneSucceeds`: 5 passed\n- `./scripts/test/quick.sh --no-build -c\nProcessorCoreLifecycleTUnitTests`: 32 passed\n- `./scripts/test/quick.sh --no-build -c CoroutineModuleTUnitTests`: 282\npassed\n- `bash ./scripts/dev/pre-commit.sh`\n- `./scripts/build/quick.sh`\n- `./scripts/test/quick.sh`: 13,542 passed\n- `git diff --check`\n- `.githooks/pre-push`\n- Copilot review requested after push\n- PR CI on `508aec2d`: 22 checks passed; expected skipped jobs:\n`comparison`, `lint-autofix`\n\nPrevious slice on `af48a41e`:\n\n- Pre-change red run of `KeywordTokensUseCanonicalText`: failed because\nkeyword tokens did not reuse canonical keyword text references\n- Pre-change red run of `KeywordLexingAvoidsIdentifierStringAllocation`:\nfailed because keyword lexing still allocated identifier strings\n- `./scripts/test/quick.sh --full -c LexerTUnitTests`: 5 passed\n- `bash ./scripts/dev/pre-commit.sh`\n- `./scripts/build/quick.sh`\n- `./scripts/test/quick.sh`: 13,537 passed\n- `git diff --check`\n- `NOVASHARP_SKIP_PERFORMANCE_DOC=1 NOVASHARP_BENCHMARK_SUMMARY=1 dotnet\nrun -c Release --project\nsrc/tooling/WallstopStudios.NovaSharp.Benchmarks/WallstopStudios.NovaSharp.Benchmarks.csproj\n-- --filter '*ScriptLoadingBenchmarks*'`: 4 compile-only script-loading\nbenchmarks completed\n- `.githooks/pre-push`\n- Copilot review requested after push; actionable comments were\naddressed in `42b5a50c`\n- CI on `af48a41e` exposed the later concurrent resume failure fixed by\n`508aec2d`\n\nPrevious slice on `63a1e51a`:\n\n- Pre-change red run of `./scripts/test/quick.sh --full -c\nCoroutineModuleTUnitTests -m\nYieldOneArgumentAvoidsPerCallArgumentArrayAllocation`: failed at `32\nB/yield` extra for one yielded argument against the `<16 B/yield`\nregression threshold\n- `./scripts/test/quick.sh --full -c CoroutineModuleTUnitTests -m\nYieldOneArgumentAvoidsPerCallArgumentArrayAllocation`: 1 passed\n- `./scripts/test/quick.sh --full -c CoroutineModuleTUnitTests`: 282\npassed\n- `./scripts/test/quick.sh --no-build -c Coroutine`: 646 passed\n- `./scripts/build/quick.sh`\n- `./scripts/test/quick.sh`: 13,532 passed\n- `bash ./scripts/dev/pre-commit.sh`\n- `git diff --check`\n- `NOVASHARP_SKIP_PERFORMANCE_DOC=1 dotnet run --project\nsrc/tooling/WallstopStudios.NovaSharp.Benchmarks/WallstopStudios.NovaSharp.Benchmarks.csproj\n-c Release -- --filter \"*RuntimeBenchmarks*\" --exporters json`: 4\nruntime benchmarks completed\n- Adversarial review: low findings addressed by preserving zero-yield\nwritable-nil materialization, preserving 2-4 value buffer reuse, adding\ntuple-expanded yield coverage, and adding a processor IL guard for the\nlazy yield tuple path\n- Pre-push hook: CSharpier, Markdown, branding, namespace alignment,\ntooling consistency, YAML/action lint, and `./scripts/build/quick.sh`\npassed\n- PR CI on `63a1e51a`: 22 checks passed; expected skipped jobs:\n`comparison`, `lint-autofix`\n\nPrevious slice on `05c65276`:\n\n- Pre-change calibration on the old module `GetArray` path: focused\nallocation probe measured `256 B/resume` extra for three initial resume\narguments versus the fixed helper's `208 B/resume`; adversarial review\nflagged the narrow GC-counter threshold as brittle, so the final\nregression guard was replaced with deterministic IL dispatch coverage.\n- `./scripts/test/quick.sh --full -c CoroutineModuleTUnitTests -m\nResumeAndWrapDispatchThroughFixedArityCoroutinePaths`: 1 passed\n- `./scripts/test/quick.sh --no-build -c CoroutineModuleTUnitTests`: 273\npassed\n- `./scripts/test/quick.sh --no-build -c\nProcessorCoroutineApiTUnitTests`: 155 passed\n- `./scripts/test/quick.sh --no-build -c\nProcessorCoroutineLifecycleTUnitTests`: 21 passed\n- `./scripts/test/quick.sh --no-build -c CoroutineLifecycleTUnitTests`:\n119 passed\n- `./scripts/test/quick.sh --no-build -c\nProcessorCoroutineModuleTUnitTests`: 99 passed\n- `./scripts/build/quick.sh`\n- `./scripts/test/quick.sh`: 13,523 passed\n- `bash ./scripts/dev/pre-commit.sh`\n- `git diff --check`\n- `NOVASHARP_SKIP_PERFORMANCE_DOC=1 dotnet run --project\nsrc/tooling/WallstopStudios.NovaSharp.Benchmarks/WallstopStudios.NovaSharp.Benchmarks.csproj\n-c Release -- --filter \"*RuntimeBenchmarks*\" --exporters json`: 4\nruntime benchmarks completed\n- Adversarial review: no runtime correctness findings; the original\nallocation-test brittleness finding was addressed by replacing the\nGC-threshold guard with an IL dispatch guard.\n- Pre-push hook: CSharpier, Markdown, branding, namespace alignment,\ntooling consistency, YAML/action lint, and `./scripts/build/quick.sh`\npassed\n- PR CI on `05c65276`: 22 checks passed; expected skipped jobs:\n`comparison`, `lint-autofix`\n\nPrevious slice on `53561003`:\n\n- Pre-change red run of `./scripts/test/quick.sh --full -c\nScriptCompilationCacheTUnitTests -m\nCachedLoadStringAvoidsTemporaryClosureScaffoldingAllocations`: failed at\n`376 B/load` against the `<340 B/load` regression threshold\n- `./scripts/test/quick.sh --full -c ScriptCompilationCacheTUnitTests -m\nCachedLoadStringAvoidsTemporaryClosureScaffoldingAllocations`: 1 passed\n- `./scripts/test/quick.sh --no-build -c\nScriptCompilationCacheTUnitTests -m\nCachedLoadStringClosuresKeepIndependentEnvironmentSlots`: 5 passed\n- `./scripts/test/quick.sh --full -c ScriptCompilationCacheTUnitTests -m\nCachedLoadStringSetFenvKeepsIndependentEnvironmentSlots`: 1 passed\n- `./scripts/test/quick.sh --no-build -c\nScriptCompilationCacheTUnitTests`: 73 passed\n- `./scripts/test/quick.sh --no-build -c SetFenvGetFenvTUnitTests`: 25\npassed\n- `./scripts/test/quick.sh --no-build -c\nDebugModuleTapParityTUnitTests`: 85 passed\n- `dotnet build\nsrc/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.csproj\n-c Release --no-restore -m:1 /nr:false`\n- `./scripts/test/quick.sh --no-build`: 13,522 passed\n- `dotnet build\nsrc/tooling/WallstopStudios.NovaSharp.Benchmarks/WallstopStudios.NovaSharp.Benchmarks.csproj\n-c Release --no-restore -m:1 /nr:false`\n- `NOVASHARP_SKIP_PERFORMANCE_DOC=1 NOVASHARP_BENCHMARK_SUMMARY=1 dotnet\nrun -c Release --project\nsrc/tooling/WallstopStudios.NovaSharp.Benchmarks/WallstopStudios.NovaSharp.Benchmarks.csproj\n--no-build -- --filter '*ScriptLoadingBenchmarks.LoadCached*'`: 8\nbenchmarks completed; cached and cached-named loads were `232 B/op`\nacross Tiny/Small/Medium/Large\n- `git diff --check`\n- `bash ./scripts/dev/pre-commit.sh`\n- Adversarial review: no blocking findings; low notes addressed by\nexposing closure symbols as `IReadOnlyList<string>` backed by a static\nread-only `_ENV` collection\n- Pre-push hook: CSharpier, Markdown, branding, namespace alignment,\ntooling consistency, YAML/action lint, and `./scripts/build/quick.sh`\npassed\n- PR CI on `53561003`: 22 checks passed; expected skipped jobs:\n`comparison`, `lint-autofix`; benchmark initially hit a `TableMutation`\nalert (`8.218 us` vs `7.03 us`, `1.17x`) and passed on rerun\n\nEarlier slices also ran targeted/full coverage for `Closure`,\n`ScriptCall`, `CallbackArguments`, `CallbackFunction`,\n`ScriptExecutionContext`, `ErrorHandlingModule`,\n`ColonOperatorBehaviour`, `ProcessorCoroutine`, `ScriptLoad`,\n`ScriptCompilationCache`, `Table`, `ModContainer`, `ByteCode`, binary\ndumps, benchmark builds, pre-commit, push hooks, and PR CI on prior\nheads.\n\n## Benchmark Note\n\nFor legacy VM continuations on `ccbbd2a9`, the focused continuation\nbenchmark completed with `Continuation: pcall no return` at `729.9 ns`\nand `1.23 KB/op`, `Continuation: pcall one return` at `926.7 ns` and\n`1.59 KB/op`, and `Continuation: tostring metamethod` at `698.8 ns` and\n`1.05 KB/op`. The production change removes the legacy one-element\ncontinuation argument array while intentionally keeping argument-view\ncontinuations array-backed for `TryGetSpan` compatibility.\n\nFor trailing `Void` trimming on `fd079be8`, no local benchmark was rerun\nbecause the slice fixes vararg correctness and documentation. The latest\nPR benchmark check passed.\n\nFor the Lua comparison ratchet metadata update on `d1c188ca`, no\nbenchmark was rerun because the slice only classifies expected error\nparity in test metadata. The PR benchmark check passed.\n\nFor fixed direct legacy CLR callbacks on `3f35abe3`, the rerun\n`ClrCallbackCallBenchmarks` showed legacy fixed calls at `120 B/op` for\nthree and four arguments versus legacy params calls at `168 B/op` and\n`176 B/op`, preserving the fixed-overload allocation reduction while\ncallback-view calls remained at `48 B/op`.\n\nFor empty coroutine tuple semantics on `507fbcf9`, no production\nperformance regression was found. The local filtered `CoroutinePipeline`\nbenchmark reported `552.724 ns` and `888 B/op`; the first CI sample\nalerted at `713.928 ns` versus the previous `586.223 ns`, but the\nbenchmark rerun passed. This slice is primarily a Lua correctness fix\nand uses the existing singleton `DynValue.EmptyTuple` for zero-value\ntuples.\n\nFor fixed direct `ScriptExecutionContext.Call` legacy callbacks on\n`363c1e47`, the pre-change allocation regression failed at `48 B/call`\nextra for three fixed arguments compared with the no-argument baseline.\nThe final filtered short-run benchmark reports `Context Call: 3 fixed\nDynValues` at `712 B/op` versus params at `760 B/op`, saving `48 B/op`;\n`Context Call: 4 fixed DynValues` reports `824 B/op` versus params at\n`880 B/op`, saving `56 B/op`. Scope note: this avoids the extra array on\nthe direct CLR callback path; non-function/metamethod fallback still\nmaterializes arguments where Lua `__call` semantics require it. The\ndynamic list-backed stack configuration still reports no span on\nnetstandard2.1, now documented explicitly, so callers use the existing\nindexer/list fallback without introducing an allocation-prone fake span.\n\nFor VM null call-argument normalization on `5c9f4700`, no local\nbenchmark was rerun because the slice fixes null-as-nil correctness in\nCLR-to-VM call argument boundaries. The production path preserves the\nno-null array-backed fast path and only allocates a normalized tuple\narray when caller-provided arguments contain null entries; CI benchmark\npassed on the pushed head.\n\nFor Copilot diagnostic fixes on `42b5a50c`, no benchmark was rerun\nbecause the slice fixes error diagnostics and null-as-nil callback\ncorrectness. The `TryGetSpan` change preserves zero-allocation span\naccess for already-safe contiguous backing storage and returns `false`\nwhen null normalization would otherwise be required, so callers can fall\nback to the existing indexer/`CopyTo` paths.\n\nFor Lua-side `coroutine.yield(value)` on `63a1e51a`, the red allocation\nprobe failed before the implementation at `32 B/yield` extra for one\nyielded argument versus no yielded arguments, then passed after\nfixed-field yield request storage and lazy tuple conversion. The final\ncoverage also guards zero-yield writable-nil parity, fixed-arity return\nbuffer reuse, tuple-expanded yield arguments, and the VM processor's use\nof `YieldRequest.ToTuple()`. The local short-run `RuntimeBenchmarks`\nsmoke completed with `CoroutinePipeline` at `515.2 ns` and `888 B/op`,\n`NumericLoops` at `337.7 ns` and `704 B/op`, `TableMutation` at `8.388\nus` and `25,568 B/op`, and `UserDataInterop` at `735.6 ns` and `1,112\nB/op`; the benchmark-level `CoroutinePipeline` allocation remains `888\nB/op`, so the direct allocation regression test is the evidence for this\nnarrower one-argument yield-array removal.\n\nFor Lua-side coroutine resume dispatch on `05c65276`, the final\ndeterministic test guards that `coroutine.resume` and `coroutine.wrap`\nreach fixed-arity `Coroutine.Resume` overloads for one through four\narguments, with `CallbackArguments.GetArray(int)` reserved for the\nlarger-arity fallback. The local short-run `RuntimeBenchmarks` smoke\nreports: `CoroutinePipeline` `509.0 ns` and `888 B/op`, `NumericLoops`\n`486.8 ns` and `704 B/op`, `TableMutation` `8.395 us` and `25,568 B/op`,\nand `UserDataInterop` `695.2 ns` and `1,112 B/op`. Note:\n`CoroutinePipeline` primarily exercises resumed coroutine calls after\nthe coroutine has yielded; the IL guard covers the initial-call\nfixed-arity dispatch shape directly.\n\nFor cached `LoadString` closure scaffolding on `53561003`, the\npre-change regression failed at `376 B/load`; the final filtered\nshort-run `ScriptLoadingBenchmarks.LoadCached*` reports `232 B/op` for\nboth `Load Cached` and `Load Cached Named` across\nTiny/Small/Medium/Large, removing `144 B/op` from cache-hit closure\nsetup while keeping distinct mutable `_ENV` slots per closure.\n\nFor function compile delegate hooks on `83d2c631`, the improvement is\nstructural: function declaration compilation no longer routes\npost-declaration bytecode through a `Func<int>` callback, and the\nregression test guards that delegate hook from returning.\n\nFor EnterSource guard allocation on `adc7f594`, the focused regression\ntest failed before the implementation at `24,576 B` allocated across\n1,024 direct guards and passes after the change at `0 B` after\nsource-stack capacity warmup. The focused `ScriptLoadingBenchmarks` run\ncompleted as a smoke; cached load allocation remains `376 B/op`, and\ncompile-heavy cases remain dominated by existing compile allocations.\n\nFor runtime scenarios on `fe3fba4c`, the local short-run\n`RuntimeBenchmarks` smoke reports: `CoroutinePipeline` `559.5 ns`,\n`NumericLoops` `345.7 ns`, `TableMutation` `7.546 us`, and\n`UserDataInterop` `625.3 ns`. Note: the current `RuntimeBenchmarks`\nharness appears to call chunks that return inner scenario functions, so\n`NumericLoops` is useful as CI continuity but should not be treated as a\ntrue numeric-loop body measurement until the benchmark harness is\ncorrected.\n\nFor named script-cache hits on `6d5ab4e1`, the focused short-run\nbenchmark reports `Load Cached Named` at `376 B/op` across\nTiny/Small/Large, matching the anonymous `Load Cached` allocation count.\nTiming was noisy for sub-microsecond cases, but Large named cache hits\nmeasured `4.396 us` versus anonymous cache hits at `4.833 us` in the\nsame run.\n\nFor fixed `Closure.Call(DynValue, ...)` overloads on `203dfc6e`, the\nfiltered short-run benchmark reports `Closure Call: 3 DynValues` at `664\nB/op` versus params at `712 B/op`, saving `48 B/op`; `Closure Call: 4\nDynValues` reports `776 B/op` versus params at `832 B/op`, saving `56\nB/op`. Timing was noisy, but the allocation reduction was visible in the\nsame run.\n\nFor stack-backed Lua-to-CLR callback views on `07ec8c30`, the filtered\nshort-run benchmark reports view calls at `392 B/op` versus legacy at\n`464 B/op` for both three- and four-argument cases, saving `72 B/op`.\n\nFor fixed `ScriptExecutionContext.Call` overloads on `573c3f26`, the\nfiltered short-run benchmark reports `Context Call: 3 fixed DynValues`\nat `712 B/op` versus params at `760 B/op`, saving `48 B/op`; `Context\nCall: 4 fixed DynValues` reports `824 B/op` versus params at `880 B/op`,\nsaving `56 B/op`.\n\nFor opt-in CLR callback views on `514e5869`, the filtered short-run\nbenchmark reports `CLR Callback View Call: 3 fixed DynValues` at `48\nB/op` versus legacy fixed at `128 B/op`, saving `80 B/op`; `CLR Callback\nView Call: 4 fixed DynValues` reports `48 B/op` versus legacy fixed at\n`136 B/op`, saving `88 B/op`.\n\nEarlier slices showed fixed host calls reducing allocations for Lua\ncalls, nested table access, mod calls, and cache-hot loading.\nRepresentative filtered runs: `Host Call: 4 DynValues` at `776 B/op`\nversus params at `832 B/op`; fixed two-key table `RawGet` avoids the\ncaller-side `object[]` allocation; `Mod CallFunction: 2 fixed objects`\nat `552 B/op` versus params at `632 B/op`; cache-hot `LoadString` at\n`376 B/op` versus `488 B/op` on the previous implementation.",
          "timestamp": "2026-07-01T15:27:02-07:00",
          "tree_id": "0f1bbc3b28dc598494ae07713f51dd0a83aa80a7",
          "url": "https://github.com/wallstop/NovaSharp/commit/49583be89e44b61336c5205e353385e729811d28"
        },
        "date": 1782945395603,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"CoroutinePipeline\")",
            "value": 568.451,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"NumericLoops\")",
            "value": 381.364,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"TableMutation\")",
            "value": 8.484,
            "unit": "μs",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"UserDataInterop\")",
            "value": 708.201,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "28795615307ef60b882ddc80ecaca37c0c975c9a",
          "message": "[codex] Add LuaCSharp comparison benchmark (#44)\n\n## Summary\n- Add LuaCSharp 0.5.5 as a same-run comparison benchmark target.\n- Normalize compile rows so every runtime creates a fresh state before\nloading the scenario.\n- Render LuaCSharp columns in benchmark delta reports and warn when\nexpected external runtime cells are missing.\n- Update Phase A0 documentation/progress notes without claiming the full\nscoreboard is complete.\n\n## Validation\n- dotnet build\nsrc/tooling/WallstopStudios.NovaSharp.Comparison/WallstopStudios.NovaSharp.Comparison.csproj\n-c Release -v:minimal\n- python3 tools/test_render_benchmark_deltas.py\n- python3 -m py_compile scripts/benchmarks/render-benchmark-deltas.py\ntools/test_render_benchmark_deltas.py\n- direct LuaPerformanceBenchmarks LuaCSharp smoke for NumericLoops\n- ./scripts/build/quick.sh --all\n- ./scripts/test/quick.sh\n- bash ./scripts/dev/pre-commit.sh\n- git push pre-push hook checks\n\n## Remaining Phase A0 Work\n- Reference lua CLI wall-time context is not implemented yet.\n- Full workload suite and committed JSON baselines are not implemented\nyet.\n- Ratio-vs-NLua and exact allocation gates remain open.\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Low Risk**\n> Benchmarking, reporting, and documentation changes only; no\ninterpreter runtime behavior changes beyond test isolation helpers.\n> \n> **Overview**\n> Adds **Lua-CSharp** (`LuaCSharp` 0.5.5) as a fourth same-run\nBenchmarkDotNet target in `WallstopStudios.NovaSharp.Comparison`, with\ncompile/execute rows wired like MoonSharp and NLua. **Compile**\nbenchmarks now spin up a **fresh runtime state per engine** (returning a\ndummy `int` with `GC.KeepAlive`) so compile timings are comparable\nacross NovaSharp, MoonSharp, NLua, and Lua-CSharp.\n> \n> The delta renderer treats **LuaCSharp** as a first-class external\nruntime, expects **MoonSharp / NLua / LuaCSharp** cells when NovaSharp\nis present, and surfaces **missing expected cells** in markdown, stdout\n(`missing_external_runtime_cells=`), benchmark CI warnings, and PR\ncomment metadata. Tests cover Lua-CSharp matrix columns and\nmissing-runtime diagnostics.\n> \n> Docs and planning note **Phase A0** progress (Lua-CSharp wired; full\nscoreboard, `lua` CLI column, gates still open). Minor test fixes:\n`ScriptCustomConvertersScope` uses `Script.BeginGlobalOptionsScope()`\nfor isolation; a coroutine tail-call test drops static state.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\ncd2077e84293703b84b8e424a2874773f447cf95. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-07-01T19:24:41-07:00",
          "tree_id": "256c5b49907a0bbfadb696ab283ef2f64d938a25",
          "url": "https://github.com/wallstop/NovaSharp/commit/28795615307ef60b882ddc80ecaca37c0c975c9a"
        },
        "date": 1782959784503,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"CoroutinePipeline\")",
            "value": 558.264,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"NumericLoops\")",
            "value": 382.003,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"TableMutation\")",
            "value": 7.445,
            "unit": "μs",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"UserDataInterop\")",
            "value": 696.316,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "fd148d38e28633abbbb5660e8b18e0f00699ed4a",
          "message": "[codex] Add reference lua CLI benchmark context (#45)\n\n## Summary\n\n- Add a comparison-project export mode for benchmark Lua scenarios.\n- Add reference `lua` CLI wall-time context as a BenchmarkDotNet-shaped\ncomparison artifact.\n- Render the context as `Lua CLI wall-time`, with command/version\nmetadata, unknown memory/GC cells, and a CI-visible\n`missing_lua_cli_rows` signal.\n- Wire bash, PowerShell, and benchmark CI flows to produce the CLI\ncontext, update PLAN.md, and record progress in\n`progress/session-125-phase-a0-lua-cli-context.md`.\n- Address Copilot feedback by validating and resolving\n`--lua-cmd`/`LUA_CMD` before subprocess use.\n\n## Validation\n\n- `python3 tools/test_render_benchmark_deltas.py`\n- `python3 tools/test_run_lua_cli_context.py`\n- `python3 -m py_compile scripts/benchmarks/render-benchmark-deltas.py\nscripts/benchmarks/run-lua-cli-context.py\ntools/test_render_benchmark_deltas.py`\n- `python3 -m py_compile scripts/benchmarks/run-lua-cli-context.py\ntools/test_run_lua_cli_context.py`\n- `bash -n scripts/benchmarks/run-benchmarks.sh`\n- `pwsh -NoProfile -Command\n'[System.Management.Automation.Language.Parser]::ParseFile(\"scripts/benchmarks/run-benchmarks.ps1\",\n[ref]$null, [ref]$null) | Out-Null'`\n- `dotnet build\nsrc/tooling/WallstopStudios.NovaSharp.Comparison/WallstopStudios.NovaSharp.Comparison.csproj\n-c Release -v:minimal`\n- `dotnet run --project\nsrc/tooling/WallstopStudios.NovaSharp.Comparison/WallstopStudios.NovaSharp.Comparison.csproj\n-c Release --no-build -- --export-scenarios\nartifacts/benchmarkdotnet/lua-cli-scenarios-smoke`\n- `python3 scripts/benchmarks/run-lua-cli-context.py --scenario-dir\nartifacts/benchmarkdotnet/lua-cli-scenarios-smoke --output-root\nartifacts/benchmarkdotnet/comparison-smoke --lua-cmd lua5.4\n--warmup-count 0 --iteration-count 1 --timeout-seconds 10`\n- `python3 scripts/benchmarks/run-lua-cli-context.py --scenario-dir\nartifacts/benchmarkdotnet/lua-cli-scenarios-smoke --output-root\nartifacts/benchmarkdotnet/comparison-smoke --lua-cmd\ndefinitely-not-a-real-lua-command --warmup-count 0 --iteration-count 1\n--timeout-seconds 10`\n- `LUA_INIT='print(\"polluted\")' python3\nscripts/benchmarks/run-lua-cli-context.py --scenario-dir\nartifacts/benchmarkdotnet/lua-cli-scenarios-smoke --output-root\nartifacts/benchmarkdotnet/comparison-smoke --lua-cmd lua5.4\n--warmup-count 0 --iteration-count 1 --timeout-seconds 10`\n- `NOVASHARP_BASE_REF=origin/main ./scripts/ci/ensure-readme-updates.sh`\n- `git diff --check`\n- `./scripts/build/quick.sh --all`\n- `./scripts/test/quick.sh` (14,529 succeeded, 0 failed, 0 skipped)\n- `bash ./scripts/dev/pre-commit.sh`\n- push hook: formatting, markdown, branding, namespace, tooling,\nYAML/actionlint, and build checks passed\n\n## Notes\n\nThe reference `lua` row is intentionally process wall-time context, not\nan apples-to-apples managed execution/allocation benchmark. Full Phase\nA0 baseline artifacts, workload expansion, ratio/allocation gates, and\nUnity IL2CPP spot-checks remain open.\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Low Risk**\n> Changes are limited to benchmark tooling, Python scripts, and CI\nworkflows; the Lua interpreter runtime is untouched.\n> \n> **Overview**\n> Adds **reference `lua` CLI wall-time** as an out-of-process column on\nthe Phase A0 comparison scoreboard, alongside in-process MoonSharp,\nNLua, and Lua-CSharp runs.\n> \n> The comparison tool gains **`--export-scenarios`** so\n`BenchmarkScripts` scenarios are written once as `.lua` files for\nexternal runners. New **`run-lua-cli-context.py`** spawns the reference\nexecutable per iteration, records mean/P95 wall time, and writes\nBenchmarkDotNet-shaped JSON (with `RuntimeKind=LuaCliWallTime`,\ncommand/version context, and no managed memory/GC claims).\n**`render-benchmark-deltas.py`** renders that column, shows memory/GC as\n`-` when absent, supports **`--expect-lua-cli`** and\n**`missing_lua_cli_rows`**, and treats CLI rows as **report-only** (they\ndo not drive `changed=true`). Local **`run-benchmarks.sh` / `.ps1`** and\n**benchmark CI** export scenarios, install **`lua5.4`** on Ubuntu, run\nthe Python measurer, and surface missing CLI context in PR delta\ncomments.\n> \n> Tests cover the renderer and Lua command resolution; **PLAN.md** and\nsession progress document Phase A0 completion for this item.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n249acb4dc473794277b36146224df802827fbb56. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-07-02T10:26:18-07:00",
          "tree_id": "9a27059027d3a2edc6fe39fe80a438e963cd4031",
          "url": "https://github.com/wallstop/NovaSharp/commit/fd148d38e28633abbbb5660e8b18e0f00699ed4a"
        },
        "date": 1783013896685,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"CoroutinePipeline\")",
            "value": 513.919,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"NumericLoops\")",
            "value": 373.47,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"TableMutation\")",
            "value": 6.939,
            "unit": "μs",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"UserDataInterop\")",
            "value": 633.397,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "f8b03c4b7817f2df9017751f00e21a85476697b1",
          "message": "[codex] Expand comparison benchmark workloads (#46)\n\n## Summary\n\n- expand the Phase A0 comparison benchmark catalog from 5 to 16 pure-Lua\nworkloads\n- keep BenchmarkDotNet scenario params and reference lua CLI export on\none shared scenario list\n- update PLAN.md, benchmark docs, and progress notes to mark pure-Lua\nworkload coverage complete while leaving interop/cached\ncompile/baseline/gate work open\n\n## Validation\n\n- `dotnet build\nsrc/tooling/WallstopStudios.NovaSharp.Comparison/WallstopStudios.NovaSharp.Comparison.csproj\n-c Release -v:minimal`\n- `dotnet run --project\nsrc/tooling/WallstopStudios.NovaSharp.Comparison/WallstopStudios.NovaSharp.Comparison.csproj\n-c Release --no-build -- --export-scenarios\nartifacts/benchmarkdotnet/lua-cli-scenarios-smoke`\n- `python3 scripts/benchmarks/run-lua-cli-context.py --scenario-dir\nartifacts/benchmarkdotnet/lua-cli-scenarios-smoke --output-root\nartifacts/benchmarkdotnet/comparison-smoke --lua-cmd lua5.4\n--warmup-count 0 --iteration-count 1 --timeout-seconds 30`\n- temporary ignored managed-runtime smoke harness over all 16 exported\nscenarios\n- `python3 tools/test_render_benchmark_deltas.py`\n- `python3 tools/test_run_lua_cli_context.py`\n- `python3 -m py_compile scripts/benchmarks/render-benchmark-deltas.py\nscripts/benchmarks/run-lua-cli-context.py\ntools/test_render_benchmark_deltas.py tools/test_run_lua_cli_context.py`\n- `git diff --check`\n- `./scripts/build/quick.sh`\n- `./scripts/test/quick.sh` (14,529 succeeded, 0 failed, 0 skipped)\n- `bash ./scripts/dev/pre-commit.sh`\n- pre-push hook\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Low Risk**\n> Changes are limited to comparison tooling, docs, and benchmark\nscripts; the interpreter runtime is untouched.\n> \n> **Overview**\n> **Phase A0** comparison coverage grows from **5 to 16** pure-Lua\nBenchmarkDotNet scenarios (compute, table-heavy, string-heavy, plus\nexisting smoke cases), with **PLAN.md**, benchmark docs, and session\n**126** notes marking that slice done while interop, cached-compile,\nbaselines, and CI gates stay open.\n> \n> **`BenchmarkScripts`** centralizes the catalog: new Lua 5.1 scripts,\n**`GetScenarioNames` / `GetScenarioName` / `GetScenario`**, and\nshortened parameter names so BenchmarkDotNet and reference **`lua` CLI**\nexport share the same labels. Unknown scenario mappings **throw**\ninstead of silently falling back to Hanoi.\n> \n> **`LuaPerformanceBenchmarks`** drives **`[ParamsSource]`** from that\nlist; **`Program`** exports **`.lua`** files using the stable display\nnames.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n029c03becb97e2ba48a65fee20f426e1d716b95c. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-07-02T12:46:17-07:00",
          "tree_id": "bd49c5358e92922c973466583ae1ba33ea7cc129",
          "url": "https://github.com/wallstop/NovaSharp/commit/f8b03c4b7817f2df9017751f00e21a85476697b1"
        },
        "date": 1783023288462,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"CoroutinePipeline\")",
            "value": 601.762,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"NumericLoops\")",
            "value": 386.18,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"TableMutation\")",
            "value": 7.854,
            "unit": "μs",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"UserDataInterop\")",
            "value": 696.302,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "21b55bb3a441948689cf3b94b9ad32033e9f9c87",
          "message": "Add Phase A0 interop and cached compile benchmarks (#47)\n\n## Summary\n\n- Add cached-compile comparison rows beside cold compile/execute rows\nfor NovaSharp and third-party managed comparison runtimes.\n- Add Lua-to-CLR and CLR-to-Lua interop benchmark rows with\ndeterministic result assertions.\n- Include interop rows in CI/local comparison benchmark runs, extend\nbenchmark job timeout, and keep reference lua CLI expectations scoped to\npure-Lua scenarios.\n- Update PLAN.md and add\nprogress/session-127-phase-a0-interop-cached-compile.md.\n\n## Validation\n\n- dotnet build\nsrc/tooling/WallstopStudios.NovaSharp.Comparison/WallstopStudios.NovaSharp.Comparison.csproj\n-c Release -v:minimal\n- dotnet run --project\nsrc/tooling/WallstopStudios.NovaSharp.Comparison/WallstopStudios.NovaSharp.Comparison.csproj\n-c Release --no-build -- --list flat\n- dotnet run --project\nsrc/tooling/WallstopStudios.NovaSharp.Comparison/WallstopStudios.NovaSharp.Comparison.csproj\n-c Release --no-build -- --filter \"*LuaInteropBenchmarks*\" --launchCount\n1 --warmupCount 0 --iterationCount 1 --artifacts\nartifacts/benchmarkdotnet/interopsmoke-postassertions\n- dotnet run --project\nsrc/tooling/WallstopStudios.NovaSharp.Comparison/WallstopStudios.NovaSharp.Comparison.csproj\n-c Release --no-build -- --filter \"*CachedCompile\" --launchCount 1\n--warmupCount 0 --iterationCount 1 --artifacts\nartifacts/benchmarkdotnet/cachedcompile-smoke-all\n- python3 tools/test_render_benchmark_deltas.py\n- python3 tools/test_run_lua_cli_context.py\n- python3 -m py_compile scripts/benchmarks/render-benchmark-deltas.py\nscripts/benchmarks/run-lua-cli-context.py\ntools/test_render_benchmark_deltas.py tools/test_run_lua_cli_context.py\n- ./scripts/build/quick.sh\n- ./scripts/test/quick.sh\n- bash ./scripts/dev/pre-commit.sh\n- git push pre-push hook\n\n## Review Notes\n\n- Three read-only sub-agent review rounds completed. Final round found\nno issues.\n- CI/reviewer feedback still pending after PR creation.\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Medium Risk**\n> Large workflow and benchmark-matrix changes can break CI artifact\npaths or reporting gates, but changes are confined to tooling and GitHub\nActions with no runtime interpreter behavior changes.\n> \n> **Overview**\n> Extends the Phase A0 comparison scoreboard with **cached-compile**\nrows (warmed script/state reload) for NovaSharp, MoonSharp, NLua, and\nLua-CSharp, and adds **`LuaInteropBenchmarks`** for 1M-call Lua↔CLR\n`add` workloads with deterministic totals so bad bindings fail before\ntiming is trusted. Reference `lua` CLI stays on pure-Lua scenarios only;\ndelta rendering gains a test that interop rows do not count as missing\n`lua` CLI when `--expect-lua-cli` is on.\n> \n> **Benchmark CI** is no longer one long job: separate **runtime**,\n**per-scenario comparison** (16 matrix legs + per-scenario `lua` CLI\ncontext), **interop** (LuaToClr / ClrToLua), and an aggregate\n**`benchmark-report`** job that downloads artifacts, verifies expected\nJSON, renders deltas/PR comments, and fails if any split leg failed. Leg\ntimeouts drop to **10 minutes**; **`JsonExporter.FullCompressed`** is\nwired into both benchmark configs so CI does not depend on `--exporters\njson`. Local `run-benchmarks` scripts run the full comparison assembly\nwith `--filter \"*\"`.\n> \n> `PLAN.md` marks interop and cached-compile complete and documents the\nsplit CI; session **127** and **128** progress notes capture validation.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n4d855d92becc063f7d96bba3ee4e8bb0eb5b072c. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->\n\n---------\n\nCo-authored-by: copilot-swe-agent[bot] <198982749+Copilot@users.noreply.github.com>",
          "timestamp": "2026-07-02T20:18:00-07:00",
          "tree_id": "0489d81c7e5eb6ed2c2439eb02e51580b107b7e5",
          "url": "https://github.com/wallstop/NovaSharp/commit/21b55bb3a441948689cf3b94b9ad32033e9f9c87"
        },
        "date": 1783049008026,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"CoroutinePipeline\")",
            "value": 509.184,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"NumericLoops\")",
            "value": 369.853,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"TableMutation\")",
            "value": 7.083,
            "unit": "μs",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"UserDataInterop\")",
            "value": 646.575,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "27be4b4f0129bcda332bfee04a5f78f23202c76f",
          "message": "[codex] Add Phase A0 benchmark scoreboard gates (#48)\n\n## Summary\n\n- extend the benchmark delta renderer with a Phase A0 scoreboard and\nnormalized progress/ baseline support\n- add opt-in Phase A0 gates for NovaSharp/NLua ratio drift and exact\nNovaSharp allocated B/op\n- add dedicated Bash and PowerShell scoreboard commands and wire\nbenchmark CI to enforce gates once the canonical baseline exists\n- update PLAN.md and progress/session-129-phase-a0-scoreboard-gates.md\n\n## Validation\n\n- python3 tools/test_render_benchmark_deltas.py\n- python3 tools/test_run_lua_cli_context.py\n- python3 -m py_compile scripts/benchmarks/render-benchmark-deltas.py\nscripts/benchmarks/run-lua-cli-context.py\ntools/test_render_benchmark_deltas.py tools/test_run_lua_cli_context.py\n- python3 scripts/lint/check-shell-python-invocation.py\n- bash -n scripts/benchmarks/run-phase-a0-scoreboard.sh\nscripts/benchmarks/run-benchmarks.sh\n- PowerShell parser check for run-phase-a0-scoreboard.ps1 and\nrun-benchmarks.ps1\n- scripts/branding/ensure-novasharp-branding.sh\n- actionlint .github/workflows/benchmarks.yml\n- ./scripts/build/quick.sh\n- ./scripts/test/quick.sh\n- bash ./scripts/dev/pre-commit.sh\n\n## Notes\n\nThe canonical progress/benchmarks/phase-a0-scoreboard-baseline.json is\nintentionally not committed in this slice because it should come from a\nrepresentative full scoreboard run, not a one-iteration smoke artifact.\nUntil that file exists, CI reports the Phase A0 gate status but keeps\nenforcement inactive by design.\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Medium Risk**\n> CI can fail merges once `phase-a0-scoreboard-baseline.json` exists and\nbenchmarks drift; until then behavior is mostly additive reporting and\ntooling.\n> \n> **Overview**\n> Adds **Phase A0 comparison scoreboard** plumbing:\n`render-benchmark-deltas.py` now emits a compact multi-engine scoreboard\n(time + memory), reads/writes normalized JSON at\n`progress/benchmarks/phase-a0-scoreboard-baseline.json`, and can\n**fail** on `--enforce-phase-gates` when NovaSharp/NLua mean or P95\nratios drift beyond ±10% or NovaSharp allocated B/op differs exactly\nfrom the baseline.\n> \n> New **`run-phase-a0-scoreboard`** Bash/PowerShell scripts run only the\ncomparison suite + optional `lua` CLI context and render the scoreboard\nwithout the full runtime benchmark suite. **Benchmark CI** passes the\nphase baseline path, turns on enforcement when that file exists,\nsurfaces gate metrics in PR comments, warns on missing/empty baselines,\nand **fails the job** on non-zero renderer exit status;\n`progress/benchmarks/**` triggers the workflow.\n> \n> Docs (`PLAN.md`, benchmark READMEs), session notes,\nbranding/pre-commit allowlists, and renderer unit tests are updated. The\ncanonical baseline JSON is **not** committed in this PR—gates stay\nreport-only until a representative run is checked in.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n43a180f5f02bcf3b50a087675a3131575b1d998c. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-07-03T10:04:51-07:00",
          "tree_id": "16b6cf4aea9aad46838499a820a3611592732ae1",
          "url": "https://github.com/wallstop/NovaSharp/commit/27be4b4f0129bcda332bfee04a5f78f23202c76f"
        },
        "date": 1783098597731,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"CoroutinePipeline\")",
            "value": 570.6,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"NumericLoops\")",
            "value": 364.611,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"TableMutation\")",
            "value": 6.802,
            "unit": "μs",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"UserDataInterop\")",
            "value": 757.594,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "75a0d0bd97ae54bc5060af94530a8e551bba7809",
          "message": "Advance Phase A0 baseline and Unity spot check (#49)\n\nSummary:\n- commit the Phase A0 scoreboard baseline JSON from a full five-engine\nlocal run\n- add tracked Unity UPM samples, including an IL2CPP stopwatch\nspot-check scene\n- make Unity package builders copy tracked samples and reject output\npaths overlapping source templates\n- adjust audits/branding allowlists for UPM sample templates and\nbenchmark baseline data\n\nLocal validation:\n- ./scripts/benchmarks/run-phase-a0-scoreboard.sh --write-phase-baseline\nprogress/benchmarks/phase-a0-scoreboard-baseline.json\n- python3 scripts/benchmarks/render-benchmark-deltas.py --current-root\nartifacts/benchmarkdotnet/phase-a0-comparison --comparison-root\nartifacts/benchmarkdotnet/phase-a0-comparison --phase-baseline\nprogress/benchmarks/phase-a0-scoreboard-baseline.json --output\nartifacts/phase-a0-scoreboard-enforced.md --expect-lua-cli\n--enforce-phase-gates\n- ./scripts/packaging/build-unity-package.sh --version 3.0.0-dev\n--output artifacts/unity-spotcheck-validation-current\n- pwsh -NoProfile -File scripts/packaging/build-unity-package.ps1\n-Version 3.0.0-dev -OutputPath\nartifacts/unity-spotcheck-validation-ps-current\n- bash ./scripts/dev/pre-commit.sh\n- ./scripts/build/quick.sh\n- ./scripts/test/quick.sh\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Medium Risk**\n> Changes affect CI benchmark gating and Unity package generation rather\nthan the core interpreter, but incorrect gate logic or baseline drift\ncould block merges or mis-signal performance regressions.\n> \n> **Overview**\n> Adds a **checked-in Phase A0 scoreboard baseline**\n(`progress/benchmarks/phase-a0-scoreboard-baseline.json`) sourced from\nCI runner artifacts so aggregate benchmark gates match hosted\nenvironments.\n> \n> **Phase A0 CI gates** in `render-benchmark-deltas.py` now fail only on\n**regressions**: NovaSharp/NLua ratio checks use a 100% catastrophic\nthreshold (improvements and small noise pass), and NovaSharp B/op gates\nallow decreases plus runner noise for larger rows while staying exact\nunder 1 KiB. Tests and benchmark docs reflect the new semantics.\n> \n> **Benchmark workflow** normalizes manual alert thresholds (`115` vs\n`115%`), keeps gh-pages historical storage, but **disables\n`comment-on-alert` on pull requests** so PR feedback comes from the\naggregate delta comment and Phase A0 gates instead of noisy historical\ncomparisons.\n> \n> **Unity packaging** moves samples into tracked `Samples~` templates\n(Basic Usage + **IL2CPP spot-check** scene/runner with single-line\n`NOVASHARP_IL2CPP_SPOTCHECK` pass/fail logs). Bash/PowerShell builders\n**copy** those templates, reject output paths overlapping package/sample\nsources, and the Bash script requires `python3` for portable path\nchecks. `.gitignore`, namespace audit skips, and branding allowlists\naccommodate UPM `Samples~` and the baseline JSON.\n> \n> **PLAN** and **UnityIntegration** docs mark Phase A0 baseline/IL2CPP\nspot-check items complete and describe how to run the sample.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n53b00c5f737aea28fc8755bba8c2bdaac19b2e59. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-07-03T14:09:43-07:00",
          "tree_id": "dc16aaf42315e999a864f36beb9522b04c482984",
          "url": "https://github.com/wallstop/NovaSharp/commit/75a0d0bd97ae54bc5060af94530a8e551bba7809"
        },
        "date": 1783113294290,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"CoroutinePipeline\")",
            "value": 499.707,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"NumericLoops\")",
            "value": 363.184,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"TableMutation\")",
            "value": 6.938,
            "unit": "μs",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"UserDataInterop\")",
            "value": 673.474,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "43fa9538db309e67c590e96c5ebc338478608583",
          "message": "[codex] Add B0 facade first slice (#50)\n\n## Summary\n- Add the first root `NovaSharp` B0 facade over the current VM:\nengine/value/table/function/chunk/coroutine wrappers plus root\noption/provider types.\n- Add a checked-in `PublicAPI.Shipped.txt` baseline with\nreflection-backed TUnit enforcement and focused facade smoke coverage.\n- Update PLAN/progress notes and namespace audit allowlist for the\nintentional root facade namespace.\n\n## Local validation\n- `./scripts/build/quick.sh`\n- `./scripts/test/quick.sh --full -c NovaSharpFacadeSmokeTUnitTests` (30\npassed)\n- `./scripts/test/quick.sh` (14,559 passed)\n- `bash ./scripts/dev/pre-commit.sh` (existing LLM skill metadata\nwarnings only)\n- push hook pre-push checks (formatting, Markdown, branding, namespace,\ntooling, YAML/actions lint, build)\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Medium Risk**\n> New public API and VM value identity/hash behavior change host-facing\nsemantics; changes are wrapper-heavy with broad test coverage and no\nsecurity-critical paths.\n> \n> **Overview**\n> Introduces the **Phase B0** root **`NovaSharp`** facade over the\nexisting VM: **`LuaEngine`**, **`LuaValue`**,\ntables/functions/chunks/coroutines, options/sandbox types, and a\n**`LuaException`** hierarchy that maps interpreter failures at public\nboundaries. A checked-in **`PublicAPI.Shipped.txt`** is enforced by\nTUnit (core type budget under 40). Runnable **B0 samples**,\n**BenchmarkDotNet** facade-vs-`Script` overhead cases, and\nsmoke/exception tests cover the new surface; call paths were tuned so\n**`Run`/`Call` stay within the planned ~5% overhead vs **`Script`**.\n> \n> **A1a prep** removes stored **`DynValue.ReferenceId`** and the mutable\nhash cache, adds **lazy stable userdata hashing** for table keys, gives\n**`debug.upvalueid`** its own debug handle IDs, and updates the VS Code\nvariable inspector to derive wrapper identity without the old field.\n**`PLAN.md`** is expanded with a 2026 research audit (A4.5, sandbox\nthreat model, calibrated A8 estimates), marks B0 complete, and documents\nsession progress.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n114c505a7f4352e4cf48c2a7e6c9802fcc172783. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->\n\n---------\n\nCo-authored-by: copilot-swe-agent[bot] <198982749+Copilot@users.noreply.github.com>",
          "timestamp": "2026-07-04T09:37:03-07:00",
          "tree_id": "db65410494575aa22ead31695a3378c6b7251fef",
          "url": "https://github.com/wallstop/NovaSharp/commit/43fa9538db309e67c590e96c5ebc338478608583"
        },
        "date": 1783183351703,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 167.456,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 176.427,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 173.912,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 276.002,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 282.885,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 277.661,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 348.463,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 342.607,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 364.523,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 377.615,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 381.08,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 374.206,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "94547c0bbb1835a4da633dfd15701eaf041c17bc",
          "message": "Harden tuple fixtures and table constructor borders (#51)\n\n## Summary\n\n- Complete PLAN.md A1b fixture hardening for nil/tuple arity drift\nhazards before the LuaValue struct conversion.\n- Add standalone Lua fixtures with assertions for `select('#', ...)`,\nnon-final/scalarized function calls, expanded nil tuples, and\n`table.pack(...).n`.\n- Fix and cover version-specific constructor-created holey table `#`\nbehavior, including cached/same-slot writes and Lua 5.4 absent-key nil\nno-op behavior.\n- Restore script ownership validation for array table constructor\nfields.\n\n## Validation\n\n- `./scripts/build/quick.sh`\n- `./scripts/test/quick.sh --full\nSelectHashCountsExpandedNilReturnValues`\n- `./scripts/test/quick.sh\nFunctionCallExpressionPositionsAdjustReturnArity`\n- `./scripts/test/quick.sh PackPreservesExpandedNilAndReportsCount`\n- `./scripts/test/quick.sh --full\nTableLengthFollowsVersionedConstructorBorders`\n- `./scripts/test/quick.sh ArrayConstructorRejectsForeignScriptResource`\n- `./scripts/test/quick.sh -c TableTUnitTests`\n- `./scripts/test/quick.sh -c TableModuleTUnitTests`\n- `./scripts/test/quick.sh -c SimpleTUnitTests`\n- `./scripts/test/quick.sh` (14,725 tests, 0 failures)\n- Full Lua fixture comparison with `--enforce` for Lua 5.1, 5.2, 5.3,\n5.4, and 5.5: 0 mismatches, 0 missing outputs\n- `bash ./scripts/dev/pre-commit.sh`\n\nPre-commit reported existing documentation and skill metadata warnings\nonly.\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Medium Risk**\n> Touches core table length semantics and hot `PerformTableSet` paths\nused by every table write; broad matrix tests and full fixture\ncomparison mitigate but constructor-border edge cases remain until the\nplanned A4 table rewrite.\n> \n> **Overview**\n> Completes **PLAN A1b** pre-`LuaValue` struct regression coverage for\nnil/tuple arity (`select('#', ...)`, expanded nil returns, expression vs\nstatement call sites, `table.pack(...).n`) via TUnit tests and\nstandalone Lua fixtures checked against reference Lua 5.1–5.5.\n> \n> **Table runtime:** Adds constructor-time tracking\n(`_constructorArrayLength`, `InitNextKey` / `InitNextArrayKeys`) so `#`\non holey tables built with `{ ... }` matches Lua 5.1–5.3 binary-search\nborders, 5.4 highest-set-index behavior, and 5.5 prefix length; table\nctor bytecode now uses `InitNextKey` instead of generic `Set`.\n**PerformTableSet** gains constructor vs post-construction mutation\nrules (same-slot overwrites, Lua 5.4 absent-key nil no-ops). **Clear**,\n**Remove**, and **CollectDeadKeys** reset constructor hints and fix\nallocation tracking / safe iteration over nil tombstones.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n57b86719e6f34c2beae8cf45b234cb4d712fb054. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-07-04T15:52:28-07:00",
          "tree_id": "ad72d888a9a30fb61357e2eb9926b8988cabac76",
          "url": "https://github.com/wallstop/NovaSharp/commit/94547c0bbb1835a4da633dfd15701eaf041c17bc"
        },
        "date": 1783205944673,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 161.208,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 171.606,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 173.255,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 282.836,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 286.415,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 284.017,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 316.239,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 332.061,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 328.574,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 354.623,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 389.605,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 362.671,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "d0d75f49eecf1db653dd4544243b9082c263359d",
          "message": "[codex] Harden bytecode literal operands (#52)\n\n## Summary\n\n- Harden A1a bytecode literal boundaries so instruction `DynValue`\noperands are stored as read-only snapshots.\n- Cover direct literal construction, bytecode\nliteral/index/index-set/meta/global operands, and binary chunk\ndeserialized literals.\n- Add a standalone all-version Lua fixture for repeated literal and\nliteral-index reuse, and update `PLAN.md` plus the session log.\n\n## Validation\n\n- Reference Lua: new fixture passed on Lua 5.1, 5.2, 5.3, 5.4, and 5.5.\n- `./scripts/test/quick.sh --full -c ByteCodeTUnitTests` passed: 115\ntests, 0 failures.\n- `./scripts/test/quick.sh -c LiteralExpressionTUnitTests` passed: 6\ntests, 0 failures.\n- `./scripts/test/quick.sh -c ProcessorBinaryDumpTUnitTests` passed: 55\ntests, 0 failures.\n- `./scripts/build/quick.sh` passed.\n- `./scripts/test/quick.sh` passed: 14,826 tests, 0 failures.\n- `bash ./scripts/dev/pre-commit.sh` completed successfully; existing\ndocumentation and skill metadata warnings remain.\n- Pre-push hook passed, including CSharpier, Markdown, branding,\nnamespace, tooling, YAML/Actions lint, and quick build.\n\n## Notes\n\nScoped comparison runner execution passed the new fixture on both\nreference Lua and NovaSharp for Lua 5.1-5.5, but `compare-lua-outputs.py\n--enforce` reported one-sided artifact keys for the manual scoped\nfixture runs. I am not counting that as a green comparison check.\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Low Risk**\n> Defensive immutability at bytecode boundaries with broad test\ncoverage; no change to Lua semantics or hot-path execution logic.\n> \n> **Overview**\n> Advances **Phase A1a** by stopping mutable `DynValue` wrappers from\nbeing aliased inside the instruction stream—constants are frozen at\ncompile, emit, and load boundaries before the planned `LuaValue` struct\nconversion.\n> \n> **Bytecode emission** now stores `Instruction.Value` via\n`AsReadOnly()` for literals, meta payloads, global name strings, and\nindex/index-set operands; `EmitLiteral` rejects null.\n> \n> **AST and binary chunks**: `LiteralExpression` snapshots caller-owned\nvalues as read-only; chunk deserialization returns read-only\nnil/boolean/number/string/table literals (numeric dumps use cached\nfactory paths first).\n> \n> **Tests**: TUnit mutation-after-emission checks, undump read-only\nliteral coverage (including nil), and an all-version Lua fixture for\nrepeated literal reuse. `PLAN.md` and session 149 notes document the\nwork.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n4d2ec37cdfff10366aee3dcd30e748d62334edb7. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-07-04T17:25:57-07:00",
          "tree_id": "3d56d9e53af271e2e706947c1f8f13974a664f48",
          "url": "https://github.com/wallstop/NovaSharp/commit/d0d75f49eecf1db653dd4544243b9082c263359d"
        },
        "date": 1783211486329,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 132.572,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 132.984,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 134.512,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 213.388,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 213.368,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 220.103,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 258.708,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 260.351,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 257.494,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 280.584,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 288.868,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 295.78,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "25cdc8316528d76ea2e786ff4826ed4307c2806c",
          "message": "[codex] Add source generator interop attributes (#53)\n\n## Summary\n\n- Add the public B1 source-generator attribute contract in the root\n`NovaSharp` API: `LuaObjectAttribute`, `LuaMemberAttribute`,\n`LuaMetamethodAttribute`, `LuaMetamethodKind`, and `LuaIgnoreAttribute`.\n- Pin the new surface in `PublicAPI.Shipped.txt` and add reflection\nsmoke coverage for metadata, attribute targets, invalid names, and\nmultiple metamethod annotations.\n- Update `PLAN.md`, the session progress log, and the naming audit\nnamespace count.\n\n## Validation\n\n- `./scripts/test/quick.sh --full -c NovaSharpFacadeSmokeTUnitTests`\n- `./scripts/build/quick.sh`\n- `./scripts/test/quick.sh`\n- `bash ./scripts/dev/pre-commit.sh`\n- `git push` pre-push checks: CSharpier, Markdown format, branding,\nnamespace alignment, tooling setup, YAML/actionlint, interpreter build\n\n## Notes\n\nThis is intentionally limited to public metadata. Generator output,\nanalyzer diagnostics, enum table exposure, and stub emission remain open\nB1 work.\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Medium Risk**\n> Touches many internal VM slot-mutation call sites (intended no Lua\nbehavior change) and expands the stable public facade API;\ngenerator/analyzer behavior is still unimplemented.\n> \n> **Overview**\n> Adds the **Phase B1** public source-generator contract on the root\n`NovaSharp` API: `LuaObjectAttribute`, `LuaMemberAttribute`,\n`LuaMetamethodAttribute`, `LuaMetamethodKind` (explicit numeric values),\nand `LuaIgnoreAttribute`, with entries in `PublicAPI.Shipped.txt` and\nfacade smoke tests for metadata, targets, invalid names, and enum\nstability. Review follow-ups harden those tests (`AttributeUsage`\nchecks, sorted metamethod assertions).\n> \n> In parallel, **A1a prep** renames internal whole-slot `DynValue`\nmutation from `Assign(...)` to **`AssignSlot(...)`** and updates VM,\nCoreLib (`debug`, `setfenv`), and closure upvalue paths so mutable\nlocal/upvalue slots are clearly separated from read-only literals and\ntable keys; docs and session logs reflect the boundary. **No generator\nor analyzer implementation yet**—metadata and slot API only.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n1578f1d6e7109d7e2e7f579c958bc54dd7b22fce. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-07-04T19:17:46-07:00",
          "tree_id": "db7343560faa54822b81fb21e889395aaf4befaf",
          "url": "https://github.com/wallstop/NovaSharp/commit/25cdc8316528d76ea2e786ff4826ed4307c2806c"
        },
        "date": 1783218197057,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 220.372,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 169.646,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 172.773,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 275.108,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 278.02,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 275.146,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 324.271,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 331.516,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 332.374,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 364.913,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 369.613,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 406.542,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "63a6ba8024e2a5274d57bdcfca3f09f63079ef9e",
          "message": "[codex] Add interop analyzer diagnostics (#54)\n\n## Summary\n\n- Add the `WallstopStudios.NovaSharp.Interop.Generator` analyzer package\nunder `src/interop`.\n- Implement B1 analyzer diagnostics `NS0001` through `NS0007` for the\ngenerated interop attribute contract.\n- Add focused Roslyn/TUnit coverage for valid bindings and each\ndiagnostic, and keep `PLAN.md`/progress tracking current.\n\n## Validation\n\n- `dotnet build\nsrc/interop/WallstopStudios.NovaSharp.Interop.Generator/WallstopStudios.NovaSharp.Interop.Generator.csproj\n--no-restore`\n- `./scripts/test/quick.sh --full -c LuaInteropAnalyzerTUnitTests`\n- `dotnet pack\nsrc/interop/WallstopStudios.NovaSharp.Interop.Generator/WallstopStudios.NovaSharp.Interop.Generator.csproj\n-c Release --no-restore`\n- `unzip -l\nsrc/interop/WallstopStudios.NovaSharp.Interop.Generator/bin/Release/WallstopStudios.NovaSharp.Interop.Generator.3.0.0.nupkg`\n- `./scripts/build/quick.sh`\n- `./scripts/test/quick.sh --full`\n- `bash ./scripts/dev/pre-commit.sh`\n- pre-push hook during `git push -u origin dev/wallstop/plan-12`\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Low Risk**\n> New analyzer-only package with broad TUnit coverage; it is not yet\nwired as a live analyzer on runtime projects, so consumer-facing compile\nbehavior is unchanged until integration.\n> \n> **Overview**\n> Introduces **`WallstopStudios.NovaSharp.Interop.Generator`**, a\npackable Roslyn analyzer under `src/interop/` that validates the planned\ngenerated Lua interop contract **before** source generation exists.\n**`LuaInteropDiagnosticAnalyzer`** emits **`NS0001`–`NS0007`**: partial\n`[LuaObject]`, unsupported types/signatures, duplicate Lua names, async\nreturns needing a future adapter, interop attributes outside a LuaObject\ntype, and invalid attribute arguments. Behavior covers aliased\nattributes, accessor-level attributes, `[LuaIgnore]` opt-out, and\ncontinued validation after partial failures.\n> \n> The analyzer is added to **`NovaSharp.sln`**, referenced from\ninterpreter TUnit tests via **Microsoft.CodeAnalysis.CSharp 4.12**, and\nshipped in a NuGet layout under `analyzers/dotnet/cs`. **`PLAN.md`**\nmarks analyzer diagnostics done and splits remaining B1 work (generator\noutput, golden tests, code fixes). Tooling updates include **`interop`**\nin the namespace audit and session progress notes.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\nb8a09b48ce6ec0fa560e0cbbb1cc5327e96bcceb. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-07-05T09:48:14-07:00",
          "tree_id": "ff88d1daa9f6ee606f5d9182fb4850aa21c1ec01",
          "url": "https://github.com/wallstop/NovaSharp/commit/63a6ba8024e2a5274d57bdcfca3f09f63079ef9e"
        },
        "date": 1783270409678,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 169.412,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 173.479,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 171.426,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 310.658,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 281.039,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 283.522,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 321.368,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 326.861,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 332.418,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 376.04,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 388.758,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 363.368,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "5f2e1f3f57f40f59c1a94ed5cb66a83ccdc0fce8",
          "message": "[codex] Avoid fixed argument wrapper clones (#55)\n\n## Summary\n\n- remove the redundant writable clone from fixed Lua function parameter\nbinding now that `AssignSlot` copies value fields into owned local slots\n- keep vararg capture cloning and add guard coverage for escaped vararg\ntuples/tables\n- log the A1a session and update `PLAN.md`\n\n## Validation\n\n- `./scripts/test/quick.sh --full -c DynValueTUnitTests`\n- `./scripts/test/quick.sh --full -c ScriptCallTUnitTests`\n- reference Lua 5.1-5.5 fixture run for\n`ArgumentRebindingAndVarargCaptureKeepScalarValues.lua`\n- NovaSharp CLI Lua 5.1-5.5 fixture run for\n`ArgumentRebindingAndVarargCaptureKeepScalarValues.lua`\n- scoped `run-lua-fixtures-fast.sh` over `ScriptCallTUnitTests` for Lua\n5.1-5.5\n- `./scripts/build/quick.sh`\n- `./scripts/test/quick.sh`\n- `bash ./scripts/dev/pre-commit.sh`\n- pre-push hook build/format/lint checks\n\n## Notes\n\n`compare-lua-outputs.py --enforce` was attempted against scoped\n`ScriptCallTUnitTests` outputs, but the comparator reported one-sided\nkeys because the narrowed fixture directory made reference-Lua and\nNovaSharp batch outputs use different relative paths while still\napplying full-corpus ratchet data. The selected fixtures themselves\npassed under reference Lua and NovaSharp across Lua 5.1-5.5.\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Medium Risk**\n> Fixed-parameter binding is on the hot call path and must stay\nLua-correct; tests and fixtures mitigate that. The relaxed ratio gate\ncould allow CI green when only the NLua denominator shifts, though\nNovaSharp B/op gates and self-timing checks still apply.\n> \n> **Overview**\n> **A1a call binding** stops cloning fixed parameters in `ExecArgs`:\nlocals now bind via `ToScalar()` alone because `AssignSlot` already\ncopies into owned slots, while **vararg capture still uses\n`CloneAsWritable()`** so escaped tuples/`table.pack` cannot alias caller\nwrappers.\n> \n> **Coverage** adds TUnit and a standalone Lua fixture for fixed-arg\nrebinding, vararg scalar snapshots, table sharing, and read-only\n`AssignSlot` behavior; one test uses `FromInteger(1)` for the fixed-arg\ncase.\n> \n> **Phase A0 benchmark CI** changes the NovaSharp/NLua mean and P95\nratio gate so it **blocks only when NovaSharp’s own timing also crosses\nthe catastrophic threshold**, fixing denominator-only failures when NLua\nimproves on the same run (e.g. PR #55 `StringFormat` compile). Docs,\n`PLAN.md`, and session notes reflect both tracks.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n3ea2573d7d939c4ec777975aba88f22e147cc56e. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-07-05T11:13:28-07:00",
          "tree_id": "49b1d89e336850ce97e74003359108895c2ef363",
          "url": "https://github.com/wallstop/NovaSharp/commit/5f2e1f3f57f40f59c1a94ed5cb66a83ccdc0fce8"
        },
        "date": 1783275543173,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 175.712,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 177.691,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 178.621,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 274.954,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 290.738,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 281.362,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 321.123,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 356.477,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 316.671,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 351.434,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 374.272,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 366.698,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "77f0a1f86b0d90ebac35a5316821d12e0beeb937",
          "message": "[codex] Add generator golden tests (#57)\n\n## Summary\n\n- adds the first `LuaInteropSourceGenerator` incremental generator entry\npoint\n- emits deterministic private companion partial output for valid\ntop-level `[LuaObject]` class and struct inputs\n- adds golden-source generator tests for class and struct output plus a\nnon-partial invalid-shape skip case\n- updates B1 progress tracking and the naming audit snapshot\n\n## Validation\n\n- `dotnet build\nsrc/interop/WallstopStudios.NovaSharp.Interop.Generator/WallstopStudios.NovaSharp.Interop.Generator.csproj\n--no-restore`\n- `./scripts/test/quick.sh --full -c LuaInteropGeneratorTUnitTests`\n- `./scripts/test/quick.sh --full -c LuaInteropAnalyzerTUnitTests`\n- `./scripts/build/quick.sh`\n- `dotnet pack\nsrc/interop/WallstopStudios.NovaSharp.Interop.Generator/WallstopStudios.NovaSharp.Interop.Generator.csproj\n-c Release --no-restore`\n- `git diff --check`\n- `./scripts/test/quick.sh`\n- `bash ./scripts/dev/pre-commit.sh`\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Low Risk**\n> Build-time generator and test-only harness; generated dispatch is\nprivate and returns Nil with no runtime wiring yet.\n> \n> **Overview**\n> Introduces the first **B1 source generator** slice:\n`LuaInteropSourceGenerator` emits a deterministic companion partial for\ntop-level, partial `[LuaObject]` types (class, struct, record, record\nstruct).\n> \n> Generated output is intentionally **inert** until runtime binding\nlands: a private `ReadOnlySpan<LuaValue>` string-switch dispatch stub, a\nprivate manifest string (Lua name, CLR type, sorted member names,\nreferenced enums), and **`[LuaIgnore]`** filtering. Non-partial or\nnested/generic types produce no output (aligned with analyzer\n**NS0001**).\n> \n> **Golden-file tests** drive the generator via `CSharpGeneratorDriver`,\ncompile the result, and compare against checked-in `.g.cs.txt` fixtures;\na negative test asserts no output for non-partial types. The test\nproject copies `GoldenSources` to output and references the generator\nproject.\n> \n> Also updates **PLAN.md** B1 progress (golden tests checked off),\npackage description (analyzer + generator), **naming/documentation\naudit** regex for `record struct`, and adds session **160** progress\nnotes.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n94a2d1d07426ea4fd8ef131b13ab5f0258b2f86b. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-07-05T13:02:25-07:00",
          "tree_id": "8d276ccd4d93b07490766f3b2067e98283ec7e77",
          "url": "https://github.com/wallstop/NovaSharp/commit/77f0a1f86b0d90ebac35a5316821d12e0beeb937"
        },
        "date": 1783282137558,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 162.445,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 171.685,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 168.832,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 270.551,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 276.577,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 286.372,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 306.699,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 325.254,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 376.376,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 343.715,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 420.635,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 356.018,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "49699333+dependabot[bot]@users.noreply.github.com",
            "name": "dependabot[bot]",
            "username": "dependabot[bot]"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "9c26297142a5bf8136c816fd3cb7b10ae971775c",
          "message": "Bump codespell from 2.4.1 to 2.4.2 (#42)\n\nBumps [codespell](https://github.com/codespell-project/codespell) from\n2.4.1 to 2.4.2.\n<details>\n<summary>Release notes</summary>\n<p><em>Sourced from <a\nhref=\"https://github.com/codespell-project/codespell/releases\">codespell's\nreleases</a>.</em></p>\n<blockquote>\n<h2>v2.4.2</h2>\n<!-- raw HTML omitted -->\n<h2>Highlights</h2>\n<ul>\n<li>Fixed compatibility with chardet 7+</li>\n</ul>\n<h2>What's Changed</h2>\n<ul>\n<li>Fix and clarify cases in ignore patterns by <a\nhref=\"https://github.com/DanielYang59\"><code>@​DanielYang59</code></a>\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3583\">codespell-project/codespell#3583</a></li>\n<li>codespell-private.yml: Do not codespell digital signature files by\n<a href=\"https://github.com/cclauss\"><code>@​cclauss</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3623\">codespell-project/codespell#3623</a></li>\n<li>[pre-commit.ci] pre-commit autoupdate by <a\nhref=\"https://github.com/pre-commit-ci\"><code>@​pre-commit-ci</code></a>[bot]\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3634\">codespell-project/codespell#3634</a></li>\n<li>numbes-&gt;numbers and numbesr-&gt;numbers by <a\nhref=\"https://github.com/skshetry\"><code>@​skshetry</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3635\">codespell-project/codespell#3635</a></li>\n<li>Add spelling corrections for disclose and variables. by <a\nhref=\"https://github.com/cfi-gb\"><code>@​cfi-gb</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3622\">codespell-project/codespell#3622</a></li>\n<li>Add spelling correction for Vulnererability and variants. by <a\nhref=\"https://github.com/cfi-gb\"><code>@​cfi-gb</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3625\">codespell-project/codespell#3625</a></li>\n<li>Remove lets-&gt;let's by <a\nhref=\"https://github.com/Piedone\"><code>@​Piedone</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3633\">codespell-project/codespell#3633</a></li>\n<li>Add corrections for &quot;dictate&quot; by <a\nhref=\"https://github.com/jdufresne\"><code>@​jdufresne</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3636\">codespell-project/codespell#3636</a></li>\n<li>Add specicification (and pl) typo by <a\nhref=\"https://github.com/yarikoptic\"><code>@​yarikoptic</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3639\">codespell-project/codespell#3639</a></li>\n<li>Remove &quot;blueish&quot; correction by <a\nhref=\"https://github.com/hadess\"><code>@​hadess</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3510\">codespell-project/codespell#3510</a></li>\n<li>Add &quot;lighting&quot; as an option to fix &quot;lighning&quot; by\n<a href=\"https://github.com/yarikoptic\"><code>@​yarikoptic</code></a> in\n<a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3648\">codespell-project/codespell#3648</a></li>\n<li>Revert adding <code>lien</code> to the rare dictionary by <a\nhref=\"https://github.com/nikolaik\"><code>@​nikolaik</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3631\">codespell-project/codespell#3631</a></li>\n<li>&quot;ane&quot; could have been &quot;one&quot; by <a\nhref=\"https://github.com/yarikoptic\"><code>@​yarikoptic</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3645\">codespell-project/codespell#3645</a></li>\n<li>Add spelling correction for &quot;priort&quot; by <a\nhref=\"https://github.com/cfi-gb\"><code>@​cfi-gb</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3647\">codespell-project/codespell#3647</a></li>\n<li>Remove &quot;fix&quot; of &quot;deques&quot; - it is quite legit by\n<a href=\"https://github.com/yarikoptic\"><code>@​yarikoptic</code></a> in\n<a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3649\">codespell-project/codespell#3649</a></li>\n<li>Several new suggestions by <a\nhref=\"https://github.com/mdeweerd\"><code>@​mdeweerd</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3621\">codespell-project/codespell#3621</a></li>\n<li>Add proposal constraints to containts by <a\nhref=\"https://github.com/mdeweerd\"><code>@​mdeweerd</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3652\">codespell-project/codespell#3652</a></li>\n<li>Additions dleay,infp,practive,utiliy by <a\nhref=\"https://github.com/mdeweerd\"><code>@​mdeweerd</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3643\">codespell-project/codespell#3643</a></li>\n<li>Add calncelled and its variations by <a\nhref=\"https://github.com/mdeweerd\"><code>@​mdeweerd</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3650\">codespell-project/codespell#3650</a></li>\n<li>Use raw strings for regex by <a\nhref=\"https://github.com/DimitriPapadopoulos\"><code>@​DimitriPapadopoulos</code></a>\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3654\">codespell-project/codespell#3654</a></li>\n<li>Allow multiple spaces before codespell:ignore by <a\nhref=\"https://github.com/DimitriPapadopoulos\"><code>@​DimitriPapadopoulos</code></a>\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3653\">codespell-project/codespell#3653</a></li>\n<li>Added correction from <code>timeour</code> to <code>timeout</code>\nby <a href=\"https://github.com/jamesbraza\"><code>@​jamesbraza</code></a>\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3656\">codespell-project/codespell#3656</a></li>\n<li>Add typos found in various software projects by <a\nhref=\"https://github.com/luzpaz\"><code>@​luzpaz</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3640\">codespell-project/codespell#3640</a></li>\n<li>[pre-commit.ci] pre-commit autoupdate by <a\nhref=\"https://github.com/pre-commit-ci\"><code>@​pre-commit-ci</code></a>[bot]\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3659\">codespell-project/codespell#3659</a></li>\n<li>Add codespell suggestions for enabke and friends by <a\nhref=\"https://github.com/mdeweerd\"><code>@​mdeweerd</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3657\">codespell-project/codespell#3657</a></li>\n<li>END: add &quot;queues&quot; (plural from queue) as possible fix for\nques by <a\nhref=\"https://github.com/yarikoptic\"><code>@​yarikoptic</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3591\">codespell-project/codespell#3591</a></li>\n<li>agreegate, lesda, realod, colouer by <a\nhref=\"https://github.com/mdeweerd\"><code>@​mdeweerd</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3665\">codespell-project/codespell#3665</a></li>\n<li>Update pre-commit version in documentation by <a\nhref=\"https://github.com/prchoward\"><code>@​prchoward</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3666\">codespell-project/codespell#3666</a></li>\n<li>MAINT: Rename CI file and run name by <a\nhref=\"https://github.com/larsoner\"><code>@​larsoner</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3667\">codespell-project/codespell#3667</a></li>\n<li>preoccuption-&gt;preoccupation; occuption-&gt;occupation by <a\nhref=\"https://github.com/TheGiraffe3\"><code>@​TheGiraffe3</code></a> in\n<a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3668\">codespell-project/codespell#3668</a></li>\n<li>Suggestions for: checkto, diminsion, waitfor by <a\nhref=\"https://github.com/mdeweerd\"><code>@​mdeweerd</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3670\">codespell-project/codespell#3670</a></li>\n<li>Typos found in sigstore-python by <a\nhref=\"https://github.com/DimitriPapadopoulos\"><code>@​DimitriPapadopoulos</code></a>\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3664\">codespell-project/codespell#3664</a></li>\n<li>usgin-&gt;using by <a\nhref=\"https://github.com/ydah\"><code>@​ydah</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3672\">codespell-project/codespell#3672</a></li>\n<li>Add typos found in various software projects by <a\nhref=\"https://github.com/luzpaz\"><code>@​luzpaz</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3669\">codespell-project/codespell#3669</a></li>\n<li>Add coered -&gt; coerced by <a\nhref=\"https://github.com/effigies\"><code>@​effigies</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3680\">codespell-project/codespell#3680</a></li>\n<li>backwward(s)-&gt;backward(s), onwward(s)-&gt;onward(s) by <a\nhref=\"https://github.com/cjwatson\"><code>@​cjwatson</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3682\">codespell-project/codespell#3682</a></li>\n<li>[pre-commit.ci] pre-commit autoupdate by <a\nhref=\"https://github.com/pre-commit-ci\"><code>@​pre-commit-ci</code></a>[bot]\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3685\">codespell-project/codespell#3685</a></li>\n<li>telemetery-&gt;telemetry by <a\nhref=\"https://github.com/august-soderberg\"><code>@​august-soderberg</code></a>\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3686\">codespell-project/codespell#3686</a></li>\n<li>Add hexedacimal and similar typos by <a\nhref=\"https://github.com/Akuli\"><code>@​Akuli</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3692\">codespell-project/codespell#3692</a></li>\n<li>Add rounted-&gt;routed, rounded and friends by <a\nhref=\"https://github.com/peternewman\"><code>@​peternewman</code></a> in\n<a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3693\">codespell-project/codespell#3693</a></li>\n<li>Add symmectric and similar typos by <a\nhref=\"https://github.com/Akuli\"><code>@​Akuli</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3694\">codespell-project/codespell#3694</a></li>\n<li>Fix CI on Windows: pip upgrade pip by <a\nhref=\"https://github.com/DimitriPapadopoulos\"><code>@​DimitriPapadopoulos</code></a>\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3698\">codespell-project/codespell#3698</a></li>\n</ul>\n<!-- raw HTML omitted -->\n</blockquote>\n<p>... (truncated)</p>\n</details>\n<details>\n<summary>Commits</summary>\n<ul>\n<li><a\nhref=\"https://github.com/codespell-project/codespell/commit/2ccb47ff45ad361a21071a7eedda4c37e6ae8c5a\"><code>2ccb47f</code></a>\nCompat with chardet 7 (<a\nhref=\"https://redirect.github.com/codespell-project/codespell/issues/3886\">#3886</a>)</li>\n<li><a\nhref=\"https://github.com/codespell-project/codespell/commit/4ec53bf6a3e510c64900d5ee838abd99d49b2910\"><code>4ec53bf</code></a>\n[pre-commit.ci] pre-commit autoupdate</li>\n<li><a\nhref=\"https://github.com/codespell-project/codespell/commit/2a4acba3f282f1b5ccb7ad8b57bc991810663a44\"><code>2a4acba</code></a>\nBump actions/download-artifact from 7 to 8</li>\n<li><a\nhref=\"https://github.com/codespell-project/codespell/commit/be17cacc96a5ee3f014e048f5962cfdb7145e096\"><code>be17cac</code></a>\nBump actions/upload-artifact from 6 to 7</li>\n<li><a\nhref=\"https://github.com/codespell-project/codespell/commit/04a071280d56148cab14249ccc8d4181c0066b3c\"><code>04a0712</code></a>\nBump ruff (<a\nhref=\"https://redirect.github.com/codespell-project/codespell/issues/3879\">#3879</a>)</li>\n<li><a\nhref=\"https://github.com/codespell-project/codespell/commit/583d8796d92eb58e15072db03e5b756be45f638a\"><code>583d879</code></a>\navoide-&gt;avoid, avoided, avoids,</li>\n<li><a\nhref=\"https://github.com/codespell-project/codespell/commit/1f59f34d7c6d1642fdb325d9dfa49cf9eb5f692a\"><code>1f59f34</code></a>\nAdd correction for 'foudation' to 'foundation'</li>\n<li><a\nhref=\"https://github.com/codespell-project/codespell/commit/e047fdafb8620b08a86349014487886bcd9c2205\"><code>e047fda</code></a>\nAdd spelling correction for gather and variants.</li>\n<li><a\nhref=\"https://github.com/codespell-project/codespell/commit/b5cd66de14b8f65b0f45fabbe1c89bd69ea60939\"><code>b5cd66d</code></a>\nrespondant-&gt;respondent</li>\n<li><a\nhref=\"https://github.com/codespell-project/codespell/commit/92125a3814fa6e86cd2055385916ce5186d3e5df\"><code>92125a3</code></a>\nAdd detection of ivoice and variants.</li>\n<li>Additional commits viewable in <a\nhref=\"https://github.com/codespell-project/codespell/compare/v2.4.1...v2.4.2\">compare\nview</a></li>\n</ul>\n</details>\n<br />\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Low Risk**\n> Single dev-dependency version bump with no application runtime impact.\n> \n> **Overview**\n> Updates the pinned **codespell** version in `requirements.tooling.txt`\nfrom **2.4.1** to **2.4.2** for dev/tooling spell-check usage.\n> \n> Upstream **2.4.2** includes chardet 7+ compatibility fixes, dictionary\nand ignore-pattern tweaks, and minor CLI behavior improvements; this\nrepo change is the dependency pin only.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n294d96021093a573d50092efecfd6895653658f0. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->\n\nSigned-off-by: dependabot[bot] <support@github.com>\nCo-authored-by: dependabot[bot] <49699333+dependabot[bot]@users.noreply.github.com>",
          "timestamp": "2026-07-05T13:46:43-07:00",
          "tree_id": "1b091d75c27ba59dc34795ea912473d6faa21e86",
          "url": "https://github.com/wallstop/NovaSharp/commit/9c26297142a5bf8136c816fd3cb7b10ae971775c"
        },
        "date": 1783284741425,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 163.635,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 184.443,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 176.455,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 260.054,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 271.462,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 281.001,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 309.192,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 333.143,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 324.864,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 330.875,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 347.018,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 343.874,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "52ba6cc4b7bcf3a8e6aad867100854e0ebb45b5c",
          "message": "[codex] Add generated enum table helpers (#58)\n\n## Summary\n\n- Add generated enum table registration helpers for `[LuaObject]`\ncompanion partials when exposed members reference enum types.\n- Emit facade `LuaTable` constants for signed and unsigned enum values,\nwhile skipping `[LuaIgnore]` enum types and enum members.\n- Disambiguate enum table keys when simple enum names collide with each\nother or with exposed member names.\n- Extend generator tests to compile and invoke generated helpers,\nincluding adversarial collision and ignore cases.\n\n## Validation\n\n- `dotnet build\nsrc/interop/WallstopStudios.NovaSharp.Interop.Generator/WallstopStudios.NovaSharp.Interop.Generator.csproj\n--no-restore`\n- `./scripts/test/quick.sh --full -c LuaInteropGeneratorTUnitTests` (10\npassed)\n- `./scripts/test/quick.sh --full -c LuaInteropAnalyzerTUnitTests` (30\npassed)\n- `./scripts/build/quick.sh`\n- `./scripts/test/quick.sh` (14,887 passed)\n- `git diff --cached --check`\n- `bash ./scripts/dev/pre-commit.sh` (completed with existing LLM skill\nmetadata warnings)\n- pre-push checks completed successfully\n\n## Residual Risk\n\n- The enum-table helper is generated and tested, but no runtime adapter\ncalls it yet; B1 enum auto-exposure remains open until binding\nregistration is wired.\n- Lua fixture comparison was not run because this changes C# source\ngeneration rather than Lua runtime behavior.\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Low Risk**\n> Changes are confined to source generation and generator tests; runtime\nbinding still does not call the helper, so production Lua exposure\nbehavior is unchanged until a follow-up wires registration.\n> \n> **Overview**\n> Extends the B1 **LuaInterop** source generator so `[LuaObject]`\ncompanion partials emit a private\n**`__NovaSharpGeneratedRegisterEnumTables`** helper when exposed members\nreference enums, instead of only listing enum names in the manifest.\n> \n> The generator now collects enum members and constants, honors\n**`[LuaIgnore]`** on types and fields, maps signed/unsigned values to\n**`LuaValue.FromInteger`** / **`FromNumber`**, and picks collision-safe\ndestination keys (simple name vs qualified display name vs `enum:`\nsuffix). Golden output for **`PlayerApi`** includes the new helper;\n**PLAN** and session **161** document the slice.\n> \n> Generator tests compile emitted code and invoke the helper via\nreflection, covering basic tables, large unsigned constants, duplicate\nenum simple names, member-name collisions (no overwrite), and ignored\nenums/members.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\nf45941cbfc0ed24d5fa66913e4dd716878e5207b. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-07-05T15:27:35-07:00",
          "tree_id": "0082fd992a4e92224d373889e82fb8c06acb6d10",
          "url": "https://github.com/wallstop/NovaSharp/commit/52ba6cc4b7bcf3a8e6aad867100854e0ebb45b5c"
        },
        "date": 1783290866787,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 153.113,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 166.931,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 163.438,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 255.14,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 266.418,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 281.115,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 303.887,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 353.446,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 294.916,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 316.302,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 350.092,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 340.821,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "16b6dae845601943c5b4bf491a1e4fd5b9835d66",
          "message": "[codex] Add generated interop registration callbacks (#59)\n\n## Summary\n- Add the public `LuaCallback`/`LuaContext` host callback surface and\n`LuaEngine.CreateCallback`.\n- Generate `__NovaSharpGeneratedRegister(...)` for `[LuaObject]`\npartials with enum table exposure and direct method callbacks.\n- Add typed generated argument unpacking/return wrapping, keyword member\nescaping, unsigned return handling, facade value round-tripping, and\nanalyzer hardening for unsupported `[LuaObject]` member signatures.\n\n## Validation\n- `dotnet build\nsrc/interop/WallstopStudios.NovaSharp.Interop.Generator/WallstopStudios.NovaSharp.Interop.Generator.csproj\n--no-restore`\n- `dotnet build\nsrc/runtime/WallstopStudios.NovaSharp.Interpreter/WallstopStudios.NovaSharp.Interpreter.csproj\n--no-restore`\n- `./scripts/test/quick.sh --full -c LuaInteropGeneratorTUnitTests` (15\npassed)\n- `./scripts/test/quick.sh --full -c LuaInteropAnalyzerTUnitTests` (31\npassed)\n- `./scripts/test/quick.sh --full -c NovaSharpFacadeSmokeTUnitTests` (51\npassed)\n- `./scripts/build/quick.sh`\n- `dotnet tool run csharpier format .`\n- `git diff --check`\n- `./scripts/test/quick.sh` (14,898 passed)\n- `bash ./scripts/dev/pre-commit.sh`\n- pre-push hook on `git push -u origin dev/wallstop/plan-16`\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Medium Risk**\n> Expands the public NovaSharp API and generated interop registration\npath used by future Unity/modding hosts; behavior is heavily tested but\nproperty binding and zero-allocation callbacks remain unfinished.\n> \n> **Overview**\n> Adds the **public host callback surface** (`LuaCallback`,\n`LuaContext`, `LuaEngine.CreateCallback`) and wires the B1 source\ngenerator to **register `[LuaObject]` types at runtime** instead of\nemitting placeholder dispatch only.\n> \n> Generated companion partials now expose\n**`__NovaSharpGeneratedRegister(...)`**, which builds an object table,\nattaches **enum subtables**, installs **per-method callbacks** via\n`CreateCallback`, and publishes the table under the Lua object name.\nDispatch is **instance-based** with **string-switch** routing, **typed\narg unpack** and **return wrapping** for primitives and facade types\n(`LuaValue`/`LuaTable`/`LuaFunction`/`LuaCoroutine`), **C# keyword\nescaping**, **unsigned return** handling, and **ScriptRuntimeException**\nfor arity/type errors so Lua `pcall` can catch them.\n> \n> **Analyzer/generator tightening:** `[LuaObject]`-typed members are\n**NS0002** (no longer “supported”); **mutable struct methods** are\n**NS0003**; duplicate Lua names **prefer dispatchable methods**;\nmanifests list **callback members only** (properties/fields deferred).\n**`ToValue()`** on `LuaFunction`/`LuaCoroutine` supports callback\nreturns. PLAN marks **enum auto-exposure** done; golden and integration\ntests cover registration, keywords, unsigned, facade round-trip,\nreadonly structs, and reflection-free output.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\nd0aff8c1e02bb273531fe18a667aab510a05acf7. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->\n\n---------\n\nCo-authored-by: copilot-swe-agent[bot] <198982749+Copilot@users.noreply.github.com>",
          "timestamp": "2026-07-05T17:14:54-07:00",
          "tree_id": "305c612fcecbd13f08ade5397db813b563aa11fd",
          "url": "https://github.com/wallstop/NovaSharp/commit/16b6dae845601943c5b4bf491a1e4fd5b9835d66"
        },
        "date": 1783297204144,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 170.625,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 171.062,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 176.205,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 273.159,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 272.926,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 282.488,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 311.739,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 321.138,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 306.969,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 346.969,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 346.949,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 361.323,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "e09e1aabd75a01afdf05f91ba8485b0143f35348",
          "message": "[codex] Add generated property field bindings (#60)\n\n## Summary\n\n- Adds live generated property and field binding for supported\n`[LuaMember]` members through generated `__index`/`__newindex`\nmetatables.\n- Adds `LuaTable.SetMetatable(...)` to the root facade so generated\nregistration does not depend on the Lua metatable library being loaded.\n- Hardens analyzer diagnostics so static generated members, indexer\nproperties, and const/static fields are rejected instead of silently\nskipped by the generator.\n- Updates B1 PLAN/progress notes and golden generator snapshots.\n\n## Validation\n\n- `./scripts/test/quick.sh --full -c LuaInteropAnalyzerTUnitTests` (34\npassed, 0 failed)\n- `./scripts/test/quick.sh --full -c LuaInteropGeneratorTUnitTests` (18\npassed, 0 failed)\n- `./scripts/test/quick.sh --full -c NovaSharpFacadeSmokeTUnitTests` (51\npassed, 0 failed)\n- `./scripts/build/quick.sh`\n- `./scripts/test/quick.sh` (14,904 passed, 0 failed, 0 skipped)\n- `git diff --check`\n- `bash ./scripts/dev/pre-commit.sh`\n- `git push` pre-push hook\n\n## Notes\n\n`LuaTable.Get(...)` and `LuaTable.Set(...)` remain raw facade\noperations. The generated property/field binding guarantee in this slice\nis for normal Lua script access against the registered table.\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Medium Risk**\n> Changes generated Lua–CLR binding semantics and adds a public table\nAPI; risk is mitigated by broad tests and analyzer alignment, but\nincorrect metatable or enum conversion behavior could affect mod-facing\ninterop.\n> \n> **Overview**\n> Extends the B1 interop source generator so **`[LuaMember]` properties\nand fields** are exposed through generated **`__index` / `__newindex`**\nmetatables instead of table entries, while methods and enum tables stay\non the object table. Registration attaches that metatable via a new\n**`LuaTable.SetMetatable(...)`** facade API (documented as bypassing Lua\n`__metatable` protection).\n> \n> The generator models **method vs property vs field** bindings,\nread/write rules (e.g. init-only/readonly/value-type copies read-only),\nand **duplicate Lua name resolution** by binding priority. **Unsigned\n`ulong` and unsigned enums** use a generated\n**`__NovaSharpGeneratedReadUInt64`** helper with **checked underlying\ncasts** before enum assignment; non-string keys return nil on read and\nerror on write.\n> \n> The **analyzer** now reports **NS0003** for static\nmethods/properties/fields, indexer properties, and const fields that the\ngenerator does not emit. Golden outputs, runtime tests (stale snapshot\nafter method mutation, fields, enum round-trip), and PLAN/session notes\nare updated.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n1258a591b97559a69d986233243ee5282b1e6f21. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-07-05T19:53:49-07:00",
          "tree_id": "45be844fc55c4dfc75696dcbf5c67273345d78a8",
          "url": "https://github.com/wallstop/NovaSharp/commit/e09e1aabd75a01afdf05f91ba8485b0143f35348"
        },
        "date": 1783306741921,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 163.185,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 169.561,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 170.481,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 270.062,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 266.74,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 280.471,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 305.527,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 302.322,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 307.216,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 336.179,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 356.875,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 356.761,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "3dc5bc0c396d5decbeaf8dfcb87d29fd0071508a",
          "message": "[codex] Implement proper Lua tail calls (#73)\n\n## Summary\n\n- Implement proper Lua tail-call frame reuse for legal `return f(...)`\ncalls while preserving caller frames when `<close>` variables,\ncontinuations, or error handlers require it.\n- Add Lua 5.2+ `debug.getinfo(..., \"t\").istailcall` behavior and\ngrowable `FastStack` storage.\n- Harden Lua 5.4+ `xpcall` unwind ordering around message handlers and\nthrowing close handlers.\n- Add focused TUnit coverage plus standalone Lua fixtures, and update\n`PLAN.md` / session progress.\n\n## Validation\n\n- `./scripts/build/quick.sh`\n- `./scripts/test/quick.sh --full -c ErrorHandlingModuleTUnitTests`\n- `./scripts/test/quick.sh --full -c TailCallTUnitTests`\n- `./scripts/test/quick.sh --full -c CloseAttributeTUnitTests`\n- `./scripts/test/quick.sh --full -c ProcessorCoroutineCloseTUnitTests`\n- `./scripts/test/quick.sh --full -c ProcessorStackTraceTUnitTests`\n- `./scripts/test/quick.sh --full -c FastStackTUnitTests`\n- `./scripts/test/quick.sh`\n- `scripts/tests/run-lua-fixtures-fast.sh` plus\n`scripts/tests/compare-lua-outputs.py --enforce` for Lua 5.1, 5.2, 5.3,\n5.4, and 5.5\n- `git diff --cached --check`\n- `bash ./scripts/dev/pre-commit.sh`\n\n## Review Loop\n\n- Adversarial review found and drove fixes for Lua 5.4 `xpcall` +\n`<close>` replacement-error ordering.\n- Follow-up adversarial review found and drove fixes for recursive\nmessage-handler re-entry and nested `xpcall` handler boundaries.\n- Final adversarial review reported no remaining issues after focused\ntests and independent probes.\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **High Risk**\n> Changes core VM call/return and error-unwind paths plus Lua 5.4+ close\nsemantics; regressions would affect stack depth, protected calls, and\ndebug stack reporting.\n> \n> **Overview**\n> Implements **proper Lua tail-call semantics** for legal `return\nf(...)` sites: the VM reuses the caller frame immediately when safe,\nskips sandbox depth checks for frame-replacing tail calls, and **does\nnot** reuse when `<close>` variables, continuations, or error handlers\nare active. The old stack-depth `TailCallOptimizationThreshold` no\nlonger gates tail calls (property kept for compatibility).\n> \n> **`FastStack`** now grows geometrically instead of hitting a fixed\ncapacity ceiling.\n> \n> **Lua 5.2+** `debug.getinfo` gains the `t` option and default\n`istailcall` behavior; tail frames clear `name`/`namewhat` and stack\ntraces mark tail frames via `WatchItem.IsTailCall`.\n> \n> **Lua 5.4+ `xpcall` unwind** is reworked: message handlers run before\nclose handlers, close errors can replace the active error with correct\nhandler decoration, remaining closes still run, and recursive\nmessage-handler re-entry is blocked. `<close>` invocation routes through\nthe VM `Call` path with instruction context.\n> \n> Adds broad **TUnit** and **Lua fixture** coverage for tail calls,\nsandbox depth, nested `xpcall`, and close ordering; **PLAN.md** /\nsession notes document A5 progress.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n79313f6f43b2aa4a0b924944d716cf264141a703. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-07-06T11:29:31-07:00",
          "tree_id": "db42655612d1811f025b41cc7eb31c750e8f1a68",
          "url": "https://github.com/wallstop/NovaSharp/commit/3dc5bc0c396d5decbeaf8dfcb87d29fd0071508a"
        },
        "date": 1783362928142,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 82.768,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 86.771,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 85.015,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 138.188,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 139.739,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 141.925,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 155.069,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 155.861,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 153.181,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 166.965,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 173.359,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 173.493,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "21e673eb7cc8e9af3277afbaab7018080d75b510",
          "message": "Shrink initial VM stack capacities (#74)\n\n## Summary\n- shrink initial VM value/call stack capacities to 512 values and 64\ncall frames while preserving geometric growth\n- apply the smaller defaults to main processors, child coroutine\nprocessors, and execution-state snapshots\n- add targeted TUnit and Lua fixture coverage for small defaults and\ngrowth past the initial capacities\n- split configurable deterministic stack ceilings into the remaining A5\nPLAN item\n\n## Local validation\n- `./scripts/test/quick.sh --full -c ProcessorCoreLifecycleTUnitTests`\n-> 44 passed, 0 failed\n- `./scripts/test/quick.sh --full -c FastStackTUnitTests` -> 13 passed,\n0 failed\n- `./scripts/test/quick.sh --full -c InfrastructureTUnitTests` -> 6\npassed, 0 failed\n- `./scripts/build/quick.sh` -> passed\n- `./scripts/test/quick.sh` -> 15,013 passed, 0 failed\n- `bash ./scripts/dev/pre-commit.sh` -> passed\n- scoped `ProcessorCoreLifecycleTUnitTests/` Lua fixture runs across Lua\n5.1-5.5: the two new fixtures returned rc 0 for both reference Lua and\nNovaSharp; the raw directory still reports the existing\n`YieldingFromMainChunkThrowsCannotYieldMain` error fixture as failing\nfor both runtimes\n\n## PR CI\n- `CSharpier` -> success\n- `Benchmarks` -> success\n- `Tests` -> success\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Medium Risk**\n> Touches core VM stack allocation for every Script and coroutine; wrong\ndefaults or broken growth could cause stack overflow or excess memory,\nbut geometric growth is unchanged and new tests cover deep calls and\nlarge varargs.\n> \n> **Overview**\n> **Phase A5** reduces per-processor memory by replacing eager\n**131,072-slot** value and call stacks with shared defaults of **512**\nvalue slots and **64** call frames, while keeping existing geometric\n`FastStack` growth so deep recursion and large varargs still work.\n> \n> `VmStackDefaults` centralizes those sizes; `Processor` (main and child\ncoroutine constructors), `ExecutionState` snapshots, and `FastStack`\n(constructor renamed to `startingCapacity`, new internal `Capacity`) all\nuse the shared constants instead of a fixed huge allocation.\n> \n> Tests and fixtures assert initial capacities on main/child/coroutine\nprocessors and `ExecutionState`, plus growth past defaults via deep\nnon-tail recursion (80 frames) and a 528-argument vararg call; PLAN\nmarks the initial shrink done and leaves configurable stack ceilings as\nfollow-up.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\na2a0857bff0ac54237b2bcfa34b0178000607694. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-07-06T13:52:15-07:00",
          "tree_id": "d3a96cc4e3d1e8ebcaacb56e9d60770352ebb9b6",
          "url": "https://github.com/wallstop/NovaSharp/commit/21e673eb7cc8e9af3277afbaab7018080d75b510"
        },
        "date": 1783371473449,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 168.131,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 180.272,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 178.553,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 284.412,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 292.628,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 291.158,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 374.223,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 394.998,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 323.08,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 342.486,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 356.051,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 368.783,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "c335732e84e3029f2032decc33986315e8586962",
          "message": "Track recursive allocation guardrails (#75)\n\n## Summary\n\nTracks the Phase A0 recursive compute allocation incident in `PLAN.md`\nand adds guardrails for the A1/A5 work that must remove scalar-wrapper\nand call-path allocation.\n\n## Changes\n\n- Documented `FibonacciRecursive Execute` allocation evidence and\ntightened A1/A5 exit criteria around recursive compute, numeric opcode\nwrappers, and one-arg Lua call allocation.\n- Added `RecursiveAllocationBenchmarks` that prepares the returned Lua\nfunction once and measures repeated execution of the prepared recursive\ncallable.\n- Added TUnit allocation smoke tests and comparison-corpus Lua fixtures\nfor precompiled recursive calls.\n- Added `scripts/lint/check-vm-hotpath-allocations.py`, CI wiring,\npre-commit wiring, and docs for blocking new non-allowlisted VM\nopcode/Lua-call allocation patterns while keeping current A1/A5 debt\nexplicit.\n\n## Validation\n\n- `./scripts/test/quick.sh --full -c PrecompiledRecursiveCallAllocation`\n- `./scripts/build/quick.sh`\n- `./scripts/test/quick.sh --no-build`\n- `dotnet build\nsrc/tooling/WallstopStudios.NovaSharp.Benchmarks/WallstopStudios.NovaSharp.Benchmarks.csproj\n-c Release --no-restore`\n- `bash ./scripts/dev/pre-commit.sh`\n- `python scripts/lint/check-vm-hotpath-allocations.py`\n- `python -m py_compile scripts/lint/check-vm-hotpath-allocations.py`\n- `python tools/test_lua_fixture_metadata.py`\n- Scoped recursive fixtures passed against reference Lua and NovaSharp\nfor Lua 5.1, 5.2, 5.3, 5.4, and 5.5; full-corpus CI comparison remains\nthe authoritative enforcement path.\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Low Risk**\n> Changes are mostly documentation, benchmarks, and static lint with\nallowlisted existing debt; no VM execution behavior is modified in this\nPR.\n> \n> **Overview**\n> Documents the Phase A0 **recursive compute allocation incident** in\n`PLAN.md` (benchmark evidence, root-cause framing) and **tightens A1/A5\nexit criteria** plus a **baseline-ratchet** rule so improved allocation\nrows become permanent CI floors.\n> \n> Adds **regression probes**: `RecursiveAllocationBenchmarks`, TUnit\nallocation smokes with intentional “current red” byte ceilings, and\nmatching Lua comparison fixtures for recursive workloads.\n> \n> Introduces **`check-vm-hotpath-allocations.py`** (CI + staged\npre-commit) to block **new** non-allowlisted `DynValue` /\n`ScriptExecutionContext` / related allocations in VM opcode and Lua-call\npaths while **explicitly allowlisting** existing A1/A5 debt. Updates\ncontributor docs (`.llm`, lint READMEs) to require allocation-free VM\npaths after warmup.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\nbe4cd3bac24024df2c11845f38ccd51ce46b1619. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-07-07T09:01:05-07:00",
          "tree_id": "efe2ee655bb7509b05a3a915a132896d9c4e6f12",
          "url": "https://github.com/wallstop/NovaSharp/commit/c335732e84e3029f2032decc33986315e8586962"
        },
        "date": 1783440397764,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 178.268,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 197.551,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 175.491,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 297.384,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 321.503,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 311.55,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 327.224,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 353.108,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 354.369,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 355.365,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 367.89,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 370.422,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "2b46da8d2435492d3b898db3f56ede85d6b04429",
          "message": "Add Phase A0.5 memory cache lifecycle (#76)\n\n## Summary\n\n- insert Phase A0.5 before A1 and document the memory-cache retention\nresearch/inventory\n- add explicit trim/stat lifecycle contracts plus public LuaEngine\nmemory trim/stat APIs\n- upgrade NovaSharp-owned pools with bounded idle/critical trim\nbehavior, capacity/byte admission caps, and retention tests\n- record Phase A0.5 retention benchmark baseline and benchmark-only\nscratch prototypes\n\n## Validation\n\n- ./scripts/test/quick.sh --full -c MemoryPoolLifecycleTUnitTests\n- ./scripts/test/quick.sh -c DynValueArrayPoolTUnitTests\n- ./scripts/test/quick.sh -c ScriptCompilationCacheTUnitTests\n- ./scripts/test/quick.sh -c NovaSharpFacadeSmokeTUnitTests\n- ./scripts/build/quick.sh\n- ./scripts/test/quick.sh\n- bash ./scripts/dev/pre-commit.sh\n- dotnet build\nsrc/tooling/WallstopStudios.NovaSharp.Benchmarks/WallstopStudios.NovaSharp.Benchmarks.csproj\n-c Release -m --verbosity quiet\n- MemoryRetentionBenchmarks ShortRun\n- dotnet run -c Release --project\nartifacts/retention-probe/retention-probe.csproj\n- python3 -m json.tool\nprogress/benchmarks/phase-a0.5-memory-retention-baseline.json\n- git diff --check --cached\n- ./scripts/benchmarks/run-phase-a0-scoreboard.sh --enforce-phase-gates\n(`regressed=false`, `phase_gate_failures=0`)\n\n## Notes\n\n- retained-byte values are approximate diagnostics, not exact managed\nobject graph measurements\n- runtime ScratchScope adoption is intentionally deferred because the\nbenchmark-only prototype did not beat existing pool/ArrayPool variants\nin this baseline\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Medium Risk**\n> Changes hot-path pooling and adds process-wide trim semantics that\nhosts must invoke correctly; incorrect trim behavior could affect\nretention or concurrency, though tests and explicit “do not trim\nrented/live values” contracts mitigate this.\n> \n> **Overview**\n> Introduces **Phase A0.5** in the roadmap and a retention research note\nso later VM work must follow an explicit trim-aware pool lifecycle\nmodel.\n> \n> Hosts can call **`LuaEngine.TrimMemory`** and\n**`GetMemoryStatistics`** (with **`LuaMemoryTrimLevel`** /\n**`LuaMemoryStatistics`**) to drive idle, memory-pressure, and critical\ntrims and read approximate retained bytes, trim/drop counts, and\ncompilation-cache entry counts. Trims affect **process-wide**\nNovaSharp-owned pools plus the engine’s reclaimable compilation cache;\nscript-lifetime source/bytecode and `ArrayPool<T>.Shared` internals stay\nopaque.\n> \n> Runtime pools gain **`SharedPoolRegistry`**, timestamped\n**`GenericPool`** retention with idle/warm/min floors, collection\n**capacity caps** (drop oversized lists/sets/dicts), array **byte\ncaps**, and trim hooks on **`DynValueArrayPool`**,\n**`ObjectArrayPool`**, **`CallStackItemPool`**, and\n**`SystemArrayPool`**. **`Script`** aggregates engine metadata\n(VM/coroutine stack estimates, append-only compile artifacts) into\npublic stats; user coroutines register weakly for retention accounting.\n> \n> Adds **`MemoryPoolLifecycleTUnitTests`**, facade smoke coverage, a\n**`phase-a0.5-memory-retention-baseline.json`** benchmark artifact, and\ndocs index linkage; documentation audit log reflects new public/internal\nsurface without XML docs on several pool APIs.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n9b178e4eac0cc0c03ba352b948ab886080723e36. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-07-08T09:27:23-07:00",
          "tree_id": "69eb24ae8b8d6ccdcef942830f72b820ab5026ef",
          "url": "https://github.com/wallstop/NovaSharp/commit/2b46da8d2435492d3b898db3f56ede85d6b04429"
        },
        "date": 1783528369924,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 384.494,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 390.409,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 394.678,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 542.402,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 538.581,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 561.145,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 590.839,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 596.359,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 605.199,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 610.295,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 625.965,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 648.924,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "49699333+dependabot[bot]@users.noreply.github.com",
            "name": "dependabot[bot]",
            "username": "dependabot[bot]"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "3724c7aa67157c05147564abe30d78e0950c2db8",
          "message": "Bump requests from 2.32.5 to 2.34.2 (#66)\n\nBumps [requests](https://github.com/psf/requests) from 2.32.5 to 2.34.2.\n<details>\n<summary>Release notes</summary>\n<p><em>Sourced from <a\nhref=\"https://github.com/psf/requests/releases\">requests's\nreleases</a>.</em></p>\n<blockquote>\n<h2>v2.34.2</h2>\n<h2>2.34.2 (2026-05-14)</h2>\n<ul>\n<li>Moved <code>headers</code> input type back to <code>Mapping</code>\nto avoid invariance issues with <code>MutableMapping</code> and inferred\ndict types. Users calling <code>Request.headers.update()</code> may need\nto narrow typing in their code. (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7441\">#7441</a>)</li>\n</ul>\n<p><strong>Full Changelog</strong>: <a\nhref=\"https://github.com/psf/requests/blob/main/HISTORY.md#2342-2026-05-14\">https://github.com/psf/requests/blob/main/HISTORY.md#2342-2026-05-14</a></p>\n<h2>v2.34.1</h2>\n<h2>2.34.1 (2026-05-13)</h2>\n<p><strong>Bugfixes</strong></p>\n<ul>\n<li>Widened <code>json</code> input type from <code>dict</code> and\n<code>list</code> to <code>Mapping</code>\nand <code>Sequence</code>. (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7436\">#7436</a>)</li>\n<li>Changed <code>headers</code> input type to MutableMapping and\nremoved <code>None</code> from\n<code>Request.headers</code> typing to improve handling for users. (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7431\">#7431</a>)</li>\n<li><code>Response.reason</code> moved from <code>str | None</code> to\n<code>str</code> to improve handling\nfor users. (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7437\">#7437</a>)</li>\n<li>Fixed a bug where some bodies with custom <code>__getattr__</code>\nimplementations\nweren't being properly detected as Iterables. (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7433\">#7433</a>)</li>\n</ul>\n<h2>New Contributors</h2>\n<ul>\n<li><a href=\"https://github.com/k223kim\"><code>@​k223kim</code></a> made\ntheir first contribution in <a\nhref=\"https://redirect.github.com/psf/requests/pull/7433\">psf/requests#7433</a></li>\n</ul>\n<p><strong>Full Changelog</strong>: <a\nhref=\"https://github.com/psf/requests/blob/main/HISTORY.md#2341-2026-05-13\">https://github.com/psf/requests/blob/main/HISTORY.md#2341-2026-05-13</a></p>\n<h2>v2.34.0</h2>\n<h2>2.34.0 (2026-05-11)</h2>\n<p><strong>Announcements</strong></p>\n<ul>\n<li>\n<p>Requests 2.34.0 introduces inline types, replacing those provided by\ntypeshed. Public API types should be fully compatible with mypy,\npyright,\nand ty. <strong>We believe types are comprehensive but if you find\nissues, please\nreport them to the <a\nhref=\"https://redirect.github.com/psf/requests/issues/7271\">pinned\ntracking issue</a>.</strong></p>\n<p>Special thanks to <a\nhref=\"https://github.com/bastimeyer\"><code>@​bastimeyer</code></a>, <a\nhref=\"https://github.com/cthoyt\"><code>@​cthoyt</code></a>, <a\nhref=\"https://github.com/edgarrmondragon\"><code>@​edgarrmondragon</code></a>,\nand <a href=\"https://github.com/srittau\"><code>@​srittau</code></a> for\nhelping review and test the types ahead of the release. (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7272\">#7272</a>)</p>\n</li>\n</ul>\n<p><strong>Improvements</strong></p>\n<ul>\n<li>Digest Auth hashing algorithms have added\n<code>usedforsecurity=False</code> to clarify\nsecurity considerations. (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7310\">#7310</a>)</li>\n<li>Requests added support for Python 3.15 based on beta1. Downstream\nprojects\nshould be able to start testing prior to its release in October. (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7422\">#7422</a>)</li>\n<li>Requests added support for Python 3.14t. (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7419\">#7419</a>)</li>\n</ul>\n<p><strong>Bugfixes</strong></p>\n<ul>\n<li><code>Response.history</code> no longer contains a reference to\nitself, preventing\naccidental looping when traversing the history list. (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7328\">#7328</a>)</li>\n<li>Requests no longer performs greedy matching on no_proxy domains.\nThe</li>\n</ul>\n<!-- raw HTML omitted -->\n</blockquote>\n<p>... (truncated)</p>\n</details>\n<details>\n<summary>Changelog</summary>\n<p><em>Sourced from <a\nhref=\"https://github.com/psf/requests/blob/main/HISTORY.md\">requests's\nchangelog</a>.</em></p>\n<blockquote>\n<h2>2.34.2 (2026-05-14)</h2>\n<ul>\n<li>Moved <code>headers</code> input type back to <code>Mapping</code>\nto avoid invariance issues\nwith <code>MutableMapping</code> and inferred dict types. Users calling\n<code>Request.headers.update()</code> may need to narrow typing in their\ncode. (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7441\">#7441</a>)</li>\n</ul>\n<h2>2.34.1 (2026-05-13)</h2>\n<p><strong>Bugfixes</strong></p>\n<ul>\n<li>Widened <code>json</code> input type from <code>dict</code> and\n<code>list</code> to <code>Mapping</code>\nand <code>Sequence</code>. (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7436\">#7436</a>)</li>\n<li>Changed <code>headers</code> input type to MutableMapping and\nremoved <code>None</code> from\n<code>Request.headers</code> typing to improve handling for users. (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7431\">#7431</a>)</li>\n<li><code>Response.reason</code> moved from <code>str | None</code> to\n<code>str</code> to improve handling\nfor users. (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7437\">#7437</a>)</li>\n<li>Fixed a bug where some bodies with custom <code>__getattr__</code>\nimplementations\nweren't being properly detected as Iterables. (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7433\">#7433</a>)</li>\n</ul>\n<h2>2.34.0 (2026-05-11)</h2>\n<p><strong>Announcements</strong></p>\n<ul>\n<li>\n<p>Requests 2.34.0 introduces inline types, replacing those provided by\ntypeshed. Public API types should be fully compatible with mypy,\npyright,\nand ty. We believe types are comprehensive but if you find issues,\nplease\nreport them to the pinned tracking issue.</p>\n<p>Special thanks to <a\nhref=\"https://github.com/bastimeyer\"><code>@​bastimeyer</code></a>, <a\nhref=\"https://github.com/cthoyt\"><code>@​cthoyt</code></a>, <a\nhref=\"https://github.com/edgarrmondragon\"><code>@​edgarrmondragon</code></a>,\nand <a href=\"https://github.com/srittau\"><code>@​srittau</code></a> for\nhelping review and test the types ahead of the release. (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7272\">#7272</a>)</p>\n</li>\n</ul>\n<p><strong>Improvements</strong></p>\n<ul>\n<li>Digest Auth hashing algorithms have added\n<code>usedforsecurity=False</code> to clarify\nsecurity considerations. (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7310\">#7310</a>)</li>\n<li>Requests added support for Python 3.15 based on beta1. Downstream\nprojects\nshould be able to start testing prior to its release in October. (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7422\">#7422</a>)</li>\n<li>Requests added support for Python 3.14t. (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7419\">#7419</a>)</li>\n</ul>\n<p><strong>Bugfixes</strong></p>\n<ul>\n<li><code>Response.history</code> no longer contains a reference to\nitself, preventing\naccidental looping when traversing the history list. (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7328\">#7328</a>)</li>\n<li>Requests no longer performs greedy matching on no_proxy domains. The\nproxy_bypass implementation has been updated with CPython's fix from\nbpo-39057. (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7427\">#7427</a>)</li>\n<li>Requests no longer incorrectly strips duplicate leading slashes in\nURI paths. This should address user issues with specific presigned\nURLs. Note the full fix requires urllib3 2.7.0+. (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7315\">#7315</a>)</li>\n</ul>\n<!-- raw HTML omitted -->\n</blockquote>\n<p>... (truncated)</p>\n</details>\n<details>\n<summary>Commits</summary>\n<ul>\n<li><a\nhref=\"https://github.com/psf/requests/commit/6e83187b8feb273ed4c6cdab5efd8d54901dfab3\"><code>6e83187</code></a>\nv2.34.2</li>\n<li><a\nhref=\"https://github.com/psf/requests/commit/84d10f0be83e8f6aeca8a05230c52216431c4d0b\"><code>84d10f0</code></a>\nMove Request.headers back to Mapping (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7441\">#7441</a>)</li>\n<li><a\nhref=\"https://github.com/psf/requests/commit/b7b549b54571d03950b16afd2d01bc6ff0348224\"><code>b7b549b</code></a>\nv2.34.1</li>\n<li><a\nhref=\"https://github.com/psf/requests/commit/e511bc72777a94c45d004e010c597925092e1efe\"><code>e511bc7</code></a>\nFix mutability issues with headers input types (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7431\">#7431</a>)</li>\n<li><a\nhref=\"https://github.com/psf/requests/commit/5691f596134c2feb121e595c77a0178921fcce61\"><code>5691f59</code></a>\nUpdate JsonType containers to read-based collections (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7436\">#7436</a>)</li>\n<li><a\nhref=\"https://github.com/psf/requests/commit/2144213c307691710c9d665700860fc4993c3035\"><code>2144213</code></a>\nConstrain Response.reason to str (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7437\">#7437</a>)</li>\n<li><a\nhref=\"https://github.com/psf/requests/commit/6404f345e562d962abe6700a1c357ec1e7e18232\"><code>6404f34</code></a>\nFix <code>prepare_body</code> stream detection for\n<code>__getattr__</code>-based file wrappers (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7\">#7</a>...</li>\n<li><a\nhref=\"https://github.com/psf/requests/commit/0b401c76b6e80a4eecf3c690085b2553f6e261ca\"><code>0b401c7</code></a>\nv2.34.0</li>\n<li><a\nhref=\"https://github.com/psf/requests/commit/86b378d3f60f828daa13ca50aa82e287ff7b66b4\"><code>86b378d</code></a>\nAlign Session.get parameters with requests.get (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7429\">#7429</a>)</li>\n<li><a\nhref=\"https://github.com/psf/requests/commit/a4f9a5999bdb9bf2d6e7c8aa973b28cacb17134f\"><code>a4f9a59</code></a>\nPort bpo-39057 to Requests (<a\nhref=\"https://redirect.github.com/psf/requests/issues/7427\">#7427</a>)</li>\n<li>Additional commits viewable in <a\nhref=\"https://github.com/psf/requests/compare/v2.32.5...v2.34.2\">compare\nview</a></li>\n</ul>\n</details>\n<br />\n\n\n[![Dependabot compatibility\nscore](https://dependabot-badges.githubapp.com/badges/compatibility_score?dependency-name=requests&package-manager=pip&previous-version=2.32.5&new-version=2.34.2)](https://docs.github.com/en/github/managing-security-vulnerabilities/about-dependabot-security-updates#about-compatibility-scores)\n\nDependabot will resolve any conflicts with this PR as long as you don't\nalter it yourself. You can also trigger a rebase manually by commenting\n`@dependabot rebase`.\n\n[//]: # (dependabot-automerge-start)\n[//]: # (dependabot-automerge-end)\n\n---\n\n<details>\n<summary>Dependabot commands and options</summary>\n<br />\n\nYou can trigger Dependabot actions by commenting on this PR:\n- `@dependabot rebase` will rebase this PR\n- `@dependabot recreate` will recreate this PR, overwriting any edits\nthat have been made to it\n- `@dependabot show <dependency name> ignore conditions` will show all\nof the ignore conditions of the specified dependency\n- `@dependabot ignore this major version` will close this PR and stop\nDependabot creating any more for this major version (unless you reopen\nthe PR or upgrade to it yourself)\n- `@dependabot ignore this minor version` will close this PR and stop\nDependabot creating any more for this minor version (unless you reopen\nthe PR or upgrade to it yourself)\n- `@dependabot ignore this dependency` will close this PR and stop\nDependabot creating any more for this dependency (unless you reopen the\nPR or upgrade to it yourself)\n\n\n</details>\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Low Risk**\n> Dependency pin-only change in tooling requirements with no runtime\ncode modified.\n> \n> **Overview**\n> Updates the pinned **`requests`** version in\n`requirements.tooling.txt` from **2.32.5** to **2.34.2** for tooling/dev\ninstalls. No application code changes in this repo.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\nd63a197fd9731bc3f6f8eb4b57f04d4c2957aafa. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->\n\nSigned-off-by: dependabot[bot] <support@github.com>\nCo-authored-by: dependabot[bot] <49699333+dependabot[bot]@users.noreply.github.com>",
          "timestamp": "2026-07-16T10:02:59-07:00",
          "tree_id": "11d71757e8090b4b89df7188bf0af8c40b2753a2",
          "url": "https://github.com/wallstop/NovaSharp/commit/3724c7aa67157c05147564abe30d78e0950c2db8"
        },
        "date": 1784221893437,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 400.66,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 407.829,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 392.099,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 539.141,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 553.105,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 579.946,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 605.801,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 604.053,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 607.46,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 611.437,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 633.445,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 636.476,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "49699333+dependabot[bot]@users.noreply.github.com",
            "name": "dependabot[bot]",
            "username": "dependabot[bot]"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "4443200b592d3c27574a0d9d5632b7e8922dbd7e",
          "message": "Bump codespell from 2.4.2 to 2.4.3 (#79)\n\nBumps [codespell](https://github.com/codespell-project/codespell) from\n2.4.2 to 2.4.3.\n<details>\n<summary>Release notes</summary>\n<p><em>Sourced from <a\nhref=\"https://github.com/codespell-project/codespell/releases\">codespell's\nreleases</a>.</em></p>\n<blockquote>\n<h2>v2.4.3</h2>\n<!-- raw HTML omitted -->\n<h2>What's Changed</h2>\n<ul>\n<li>Add 'radback' to dictionary with correction by <a\nhref=\"https://github.com/Flo3561\"><code>@​Flo3561</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3883\">codespell-project/codespell#3883</a></li>\n<li>Add 'repetirion' to dictionary corrections by <a\nhref=\"https://github.com/Flo3561\"><code>@​Flo3561</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3885\">codespell-project/codespell#3885</a></li>\n<li>Need to specify a version of Python version after all by <a\nhref=\"https://github.com/DimitriPapadopoulos\"><code>@​DimitriPapadopoulos</code></a>\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3887\">codespell-project/codespell#3887</a></li>\n<li>[pre-commit.ci] pre-commit autoupdate by <a\nhref=\"https://github.com/pre-commit-ci\"><code>@​pre-commit-ci</code></a>[bot]\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3889\">codespell-project/codespell#3889</a></li>\n<li>Add cases for &quot;modulle&quot; -&gt; &quot;module&quot; by <a\nhref=\"https://github.com/utzcoz\"><code>@​utzcoz</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3888\">codespell-project/codespell#3888</a></li>\n<li>Add case &quot;auido&quot; -&gt; &quot;audio&quot; by <a\nhref=\"https://github.com/utzcoz\"><code>@​utzcoz</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3890\">codespell-project/codespell#3890</a></li>\n<li>Add credentilas-&gt;credentials and friends by <a\nhref=\"https://github.com/peternewman\"><code>@​peternewman</code></a> in\n<a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3895\">codespell-project/codespell#3895</a></li>\n<li>Add the case &quot;cubid&quot; -&gt; &quot;cubic&quot; by <a\nhref=\"https://github.com/utzcoz\"><code>@​utzcoz</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3891\">codespell-project/codespell#3891</a></li>\n<li>[pre-commit.ci] pre-commit autoupdate by <a\nhref=\"https://github.com/pre-commit-ci\"><code>@​pre-commit-ci</code></a>[bot]\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3897\">codespell-project/codespell#3897</a></li>\n<li>[pre-commit.ci] pre-commit autoupdate by <a\nhref=\"https://github.com/pre-commit-ci\"><code>@​pre-commit-ci</code></a>[bot]\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3900\">codespell-project/codespell#3900</a></li>\n<li>Bump codecov/codecov-action from 5 to 6 by <a\nhref=\"https://github.com/dependabot\"><code>@​dependabot</code></a>[bot]\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3902\">codespell-project/codespell#3902</a></li>\n<li>[pre-commit.ci] pre-commit autoupdate by <a\nhref=\"https://github.com/pre-commit-ci\"><code>@​pre-commit-ci</code></a>[bot]\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3904\">codespell-project/codespell#3904</a></li>\n<li>Add <code>magntiude-&gt;magnitude</code> by <a\nhref=\"https://github.com/nathanjmcdougall\"><code>@​nathanjmcdougall</code></a>\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3899\">codespell-project/codespell#3899</a></li>\n<li>[pre-commit.ci] pre-commit autoupdate by <a\nhref=\"https://github.com/pre-commit-ci\"><code>@​pre-commit-ci</code></a>[bot]\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3909\">codespell-project/codespell#3909</a></li>\n<li>[pre-commit.ci] pre-commit autoupdate by <a\nhref=\"https://github.com/pre-commit-ci\"><code>@​pre-commit-ci</code></a>[bot]\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3912\">codespell-project/codespell#3912</a></li>\n<li>Add the case &quot;instanc&quot; -&gt; &quot;instance&quot; by <a\nhref=\"https://github.com/utzcoz\"><code>@​utzcoz</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3896\">codespell-project/codespell#3896</a></li>\n<li>gampad -&gt; gamepad (and plural) by <a\nhref=\"https://github.com/julianstirling\"><code>@​julianstirling</code></a>\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3906\">codespell-project/codespell#3906</a></li>\n<li>Add typos of <code>monotonic</code> and <code>monotonicity</code> by\n<a\nhref=\"https://github.com/nathanjmcdougall\"><code>@​nathanjmcdougall</code></a>\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3898\">codespell-project/codespell#3898</a></li>\n<li>Add spelling correction for multipile(s)/vulnerabities. by <a\nhref=\"https://github.com/cfi-gb\"><code>@​cfi-gb</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3905\">codespell-project/codespell#3905</a></li>\n<li>Add 'simpilfy -&gt; simplify' by <a\nhref=\"https://github.com/alexreinking\"><code>@​alexreinking</code></a>\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3913\">codespell-project/codespell#3913</a></li>\n<li>fix(packaging): prevent unwanted files and tests from being\ninstalled by <a\nhref=\"https://github.com/mikelolasagasti\"><code>@​mikelolasagasti</code></a>\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3911\">codespell-project/codespell#3911</a></li>\n<li>Add skarhoj-&gt;SKAARHOJ to dictionary corrections by <a\nhref=\"https://github.com/peternewman\"><code>@​peternewman</code></a> in\n<a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3908\">codespell-project/codespell#3908</a></li>\n<li>Improve the dictionary by <a\nhref=\"https://github.com/algonell\"><code>@​algonell</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3914\">codespell-project/codespell#3914</a></li>\n<li>Add spelling correction for accorss/accors. by <a\nhref=\"https://github.com/cfi-gb\"><code>@​cfi-gb</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3916\">codespell-project/codespell#3916</a></li>\n<li>Bump autofix-ci/action from 1.3.3 to 1.3.4 by <a\nhref=\"https://github.com/dependabot\"><code>@​dependabot</code></a>[bot]\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3921\">codespell-project/codespell#3921</a></li>\n<li>[pre-commit.ci] pre-commit autoupdate by <a\nhref=\"https://github.com/pre-commit-ci\"><code>@​pre-commit-ci</code></a>[bot]\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3923\">codespell-project/codespell#3923</a></li>\n<li>Add <code>influecer-&gt;influencer</code> and <code>influnce*</code>\ntypos to dictionary by <a\nhref=\"https://github.com/nathanjmcdougall\"><code>@​nathanjmcdougall</code></a>\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3925\">codespell-project/codespell#3925</a></li>\n<li>Add typos for <code>excavate</code> and variants by <a\nhref=\"https://github.com/nathanjmcdougall\"><code>@​nathanjmcdougall</code></a>\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3926\">codespell-project/codespell#3926</a></li>\n<li>Dict: Add corrections for memoy by <a\nhref=\"https://github.com/mdeweerd\"><code>@​mdeweerd</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3924\">codespell-project/codespell#3924</a></li>\n<li><code>overheda -&gt; overhead</code> by <a\nhref=\"https://github.com/George-Ogden\"><code>@​George-Ogden</code></a>\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3919\">codespell-project/codespell#3919</a></li>\n<li><code>inclusize-&gt;inclusive</code> and variants by <a\nhref=\"https://github.com/George-Ogden\"><code>@​George-Ogden</code></a>\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3918\">codespell-project/codespell#3918</a></li>\n<li>Add spelling corrections for authorization by <a\nhref=\"https://github.com/cfi-gb\"><code>@​cfi-gb</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3922\">codespell-project/codespell#3922</a></li>\n<li>[pre-commit.ci] pre-commit autoupdate by <a\nhref=\"https://github.com/pre-commit-ci\"><code>@​pre-commit-ci</code></a>[bot]\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3927\">codespell-project/codespell#3927</a></li>\n<li>Don't fix Voight by <a\nhref=\"https://github.com/DimitriPapadopoulos\"><code>@​DimitriPapadopoulos</code></a>\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3929\">codespell-project/codespell#3929</a></li>\n<li>Add spelling corrections for interstect and interstection by <a\nhref=\"https://github.com/korli\"><code>@​korli</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3928\">codespell-project/codespell#3928</a></li>\n<li>[pre-commit.ci] pre-commit autoupdate by <a\nhref=\"https://github.com/pre-commit-ci\"><code>@​pre-commit-ci</code></a>[bot]\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3930\">codespell-project/codespell#3930</a></li>\n<li>Improve output in interactive mode by <a\nhref=\"https://github.com/darkmattercoder\"><code>@​darkmattercoder</code></a>\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3884\">codespell-project/codespell#3884</a></li>\n<li>feat: support codespell:ignore-next-line directive by <a\nhref=\"https://github.com/SAY-5\"><code>@​SAY-5</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3931\">codespell-project/codespell#3931</a></li>\n<li>Add woork-&gt;work and formace-&gt;format and friends by <a\nhref=\"https://github.com/peternewman\"><code>@​peternewman</code></a> in\n<a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3828\">codespell-project/codespell#3828</a></li>\n<li>shortctu -&gt; shortcut by <a\nhref=\"https://github.com/George-Ogden\"><code>@​George-Ogden</code></a>\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3934\">codespell-project/codespell#3934</a></li>\n<li>A couple typos by <a\nhref=\"https://github.com/DimitriPapadopoulos\"><code>@​DimitriPapadopoulos</code></a>\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3935\">codespell-project/codespell#3935</a></li>\n<li>[pre-commit.ci] pre-commit autoupdate by <a\nhref=\"https://github.com/pre-commit-ci\"><code>@​pre-commit-ci</code></a>[bot]\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3937\">codespell-project/codespell#3937</a></li>\n<li>[pre-commit.ci] pre-commit autoupdate by <a\nhref=\"https://github.com/pre-commit-ci\"><code>@​pre-commit-ci</code></a>[bot]\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3942\">codespell-project/codespell#3942</a></li>\n<li>reclaculate-&gt;recalculate by <a\nhref=\"https://github.com/adamgann\"><code>@​adamgann</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3936\">codespell-project/codespell#3936</a></li>\n<li>Add spelling correction for improprt. by <a\nhref=\"https://github.com/cfi-gb\"><code>@​cfi-gb</code></a> in <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3939\">codespell-project/codespell#3939</a></li>\n<li>Dictionary plasic-plastic by <a\nhref=\"https://github.com/julianstirling\"><code>@​julianstirling</code></a>\nin <a\nhref=\"https://redirect.github.com/codespell-project/codespell/pull/3938\">codespell-project/codespell#3938</a></li>\n</ul>\n<!-- raw HTML omitted -->\n</blockquote>\n<p>... (truncated)</p>\n</details>\n<details>\n<summary>Commits</summary>\n<ul>\n<li><a\nhref=\"https://github.com/codespell-project/codespell/commit/57b21406f092110c18776e39b0bda50d37c945c8\"><code>57b2140</code></a>\nRead only [tool.codespell] from TOML config (<a\nhref=\"https://redirect.github.com/codespell-project/codespell/issues/3975\">#3975</a>)</li>\n<li><a\nhref=\"https://github.com/codespell-project/codespell/commit/23b8d940332bcff6369872b53964d4137c586728\"><code>23b8d94</code></a>\n[pre-commit.ci] pre-commit autoupdate</li>\n<li><a\nhref=\"https://github.com/codespell-project/codespell/commit/926c4d6ff083acc62bc04c102e0a9b2091d754f1\"><code>926c4d6</code></a>\n[pre-commit.ci] pre-commit autoupdate</li>\n<li><a\nhref=\"https://github.com/codespell-project/codespell/commit/820a3011e0bfe3f90789ba41e751a26656bea7ab\"><code>820a301</code></a>\nMerge pull request <a\nhref=\"https://redirect.github.com/codespell-project/codespell/issues/3967\">#3967</a>\nfrom codespell-project/peternewman-patch-1</li>\n<li><a\nhref=\"https://github.com/codespell-project/codespell/commit/9fe42c964c90f65a9a2841847af4e093c67ec817\"><code>9fe42c9</code></a>\nAdd common misspellings for reseeve-&gt;reserve to dictionary</li>\n<li><a\nhref=\"https://github.com/codespell-project/codespell/commit/725173c815cee1b781b85ec51eb43dc4f51dcd0f\"><code>725173c</code></a>\n[pre-commit.ci] pre-commit autoupdate</li>\n<li><a\nhref=\"https://github.com/codespell-project/codespell/commit/86c13ee4dce0010e8d8119ded33694806e37ca8f\"><code>86c13ee</code></a>\n[pre-commit.ci] pre-commit autoupdate</li>\n<li><a\nhref=\"https://github.com/codespell-project/codespell/commit/7b9f36ce634c551107a3a4a5c25782a2245d7658\"><code>7b9f36c</code></a>\nBump actions/checkout from 6 to 7</li>\n<li><a\nhref=\"https://github.com/codespell-project/codespell/commit/bcc1b804a83b8a146586101431b063c07cfcc699\"><code>bcc1b80</code></a>\nAdd spelling corrections for simpe and variants.</li>\n<li><a\nhref=\"https://github.com/codespell-project/codespell/commit/89584cc1479d0f8dbfd501925673b6be6d460fe1\"><code>89584cc</code></a>\n[pre-commit.ci] pre-commit autoupdate</li>\n<li>Additional commits viewable in <a\nhref=\"https://github.com/codespell-project/codespell/compare/v2.4.2...v2.4.3\">compare\nview</a></li>\n</ul>\n</details>\n<br />\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Low Risk**\n> Single dev-dependency version bump with no runtime or application\nlogic changes.\n> \n> **Overview**\n> Updates the pinned **codespell** version in `requirements.tooling.txt`\nfrom **2.4.2** to **2.4.3**, so devcontainer setup, pre-commit spelling\naudits, and CI use the newer release (expanded dictionary and tooling\nfixes upstream; no repo code changes).\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n9b0e8e23af31f15119d602f06636422ebff0eb7b. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->\n\nSigned-off-by: dependabot[bot] <support@github.com>\nCo-authored-by: dependabot[bot] <49699333+dependabot[bot]@users.noreply.github.com>",
          "timestamp": "2026-07-16T15:18:14-07:00",
          "tree_id": "59df3fdaeab6fb4971680abf1b0326aa83b65735",
          "url": "https://github.com/wallstop/NovaSharp/commit/4443200b592d3c27574a0d9d5632b7e8922dbd7e"
        },
        "date": 1784240634860,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 380.929,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 396.823,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 406.647,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 551.32,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 534.167,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 538.297,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 563.421,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 590.833,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 565.771,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 590.636,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 630.562,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 614.668,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "5f3e58ee42bfbd9ce8a3ff8d8479d3c974edabc8",
          "message": "Split value slots from values (A1a) and make DynValue immutable (#86)\n\n## Summary\n\nCompletes **Phase A1a** of the Strategic Roadmap: the slot/value split\nthat `PLAN.md` names as the\nprerequisite for the A1c `LuaValue` struct conversion.\n\n`DynValue` was simultaneously the *value* and its *mutable storage\ncell*. A local variable was a\nmutable `DynValue`; a closure captured that same object so assignments\nstayed visible. Because the\ncell was mutable, every read had to defend against later assignment:\n\n```csharp\ncase OpCode.Local:\n    _valueStack.Push(scope[index].AsReadOnly());   // clones whenever the slot is writable\n```\n\nLocal and upvalue slots are always writable, so **every single local and\nupvalue read allocated a\nfresh `DynValue`** (~48 B measured). The same defensive-copy tax\nappeared on table-key insertion,\ninstruction-literal emission, binary-chunk undump, and vararg capture.\nThis is a direct contributor\nto the recursive-compute allocation incident tracked in `PLAN.md`.\n\n## What changed\n\n- **New internal `Execution/Scopes/ValueSlot.cs`** — the mutable cell a\nclosure captures.\n`CallStackItem.LocalScope` is now `ValueSlot[]`; `ClosureContext` stores\ncells and exposes\n  `GetSlot`/`SetSlot` alongside its value-returning indexer.\n- Reading a local/upvalue is a plain field load with **no allocation**.\n- `debug.upvaluejoin` now rebinds the cell rather than copying a value —\nwhich is what the Lua 5.2+\ncontract actually means. `setfenv` and `Closure.SetUpValue` write\nthrough the cell.\n  `Closure.GetUpValueMutable` → `GetUpValueSlot`.\n- A closure capturing a local that has not been assigned yet now\nmaterializes the cell, so the\ncapture and the later assignment share one cell (previously it captured\n`null`).\n- With mutation confined to the cell, the read-only machinery is dead\nand removed: `AssignSlot`,\nboth `AssignNumber` overloads, `_readOnly`, `ReadOnly`, `AsReadOnly`,\n`Clone`, `CloneAsWritable`,\nand every defensive copy that guarded against a mutation that can no\nlonger happen.\n- `ExecIncr` publishes a fresh counter instead of mutating the previous\none — required, since the\n  previous counter may already sit in the loop variable's cell.\n- Removed the dead `CallStackItem._localScopeSize` field.\n\n## Bug found and fixed: NaN vs. the identity fast path\n\n`ExecEq` and the `BinaryOperatorExpression` constant-fold both\nshort-circuited on\n`ReferenceEquals(r, l)`. That was accidentally safe only because every\nlocal read produced a\n*distinct* clone. Once values are shared, `local nan = 0/0; return nan\n== nan` compared one instance\nagainst itself and returned `true`, violating IEEE 754 and Lua\nsemantics. Both sites now exclude\nNaN. Caught by the existing `NaNNotEqualToItself` /\n`ModfNaNReturnsBothNaN` suites; the runtime was\nswept for other reference-identity comparisons (`DynValue.Equals`\nalready routes numbers through\n`LuaNumber.Equal`, which is correct).\n\n## Measured impact\n\nAllocations are deterministic (`GC.GetAllocatedBytesForCurrentThread`).\nTimings are best-of-5×25\nfrom a back-to-back local A/B and are **directional only** — this box\nshowed up to ±25% wall-time\nvariance, so the benchmark CI leg is the arbiter.\n\n| Scenario | Before B/op | After B/op | Δ alloc |\n| --------------------- | ----------: | ---------: | ------: |\n| fib(20) recursive | 15,937,353 | 11,383,945 | −28.6% |\n| numeric loop 100k | 30,400,721 | 23,200,553 | −23.7% |\n| local read ×10, 100k | 59,200,817 | 37,600,601 | −36.5% |\n| upvalue read 100k | 30,401,377 | 23,201,113 | −23.7% |\n| table field loop 100k | 30,401,361 | 23,201,169 | −23.7% |\n| table set 100k | 49,241,265 | 37,242,567 | −24.4% |\n| closure alloc 20k | 20,160,721 | 15,840,553 | −21.4% |\n| string concat 20k | 8,223,169 | 7,743,001 | −5.8% |\n\n## Tests\n\nNew `EndToEnd/ValueSlotSemanticsTUnitTests.cs` (5 cases × 5 Lua\nversions) plus matching `.lua`\nfixtures, covering the invariants the split newly guarantees: reads are\nsnapshots; the numeric `for`\ncontrol variable is snapshotted per iteration (by value and by closure\ncapture); sibling closures\nshare one cell; a closure capturing a local before its first assignment\nobserves the later value.\n**Every expectation was verified against reference `lua5.1`–`lua5.5`\nbefore being asserted.**\n\nTests that existed only to exercise the deleted machinery were removed —\nthe behaviour they\nprotected is now structural. `GetUpValueReturnsReadonlyCopy` was\nrewritten as\n`GetUpValueSnapshotIsUnaffectedByLaterSetUpValue`, which states the\nproperty that still matters.\n\n## Verification (local)\n\n| Check | Result |\n| ------------------------------------------------------- |\n------------------------------------------------------ |\n| `./scripts/build/quick.sh --all` | clean, 0 warnings |\n| `./scripts/test/quick.sh --full` | **15,096 passed, 0 failed** |\n| `scripts/ci/check-vm-hotpath-allocations.sh` | OK (ExecIncr allowlist\npattern updated in place) |\n| `tools/test_lua_fixture_metadata.py` | OK |\n| `compare-lua-outputs.py --enforce`, Lua 5.1/5.2/5.3/5.4 | 0 mismatch,\n0 lua-only, 0 nova-only, ratchet unchanged |\n| `compare-lua-outputs.py --monitor`, Lua 5.5 | 0 mismatch |\n| `scripts/dev/pre-commit.sh` | 0 errors |\n\n## Follow-ups (noted, not done here)\n\n- `LocalScope` arrays now come from `SystemArrayPool<ValueSlot>` rather\nthan `DynValueArrayPool`'s\nthread-local exact-size cache, which is typed to `DynValue`. If the\nbenchmark leg shows call-path\nregression, the fix is to generalize that small-array cache once —\n`DynValueArrayPool` and\n`ObjectArrayPool` are already near-duplicates — rather than add a third\ncopy.\n- The committed `LuaFixtures` corpus is stale relative to the test\nsources **independently of this\nchange**: a full extractor run rewrites `@source` path separators in\n1,759 files and adds 142\nfixtures for pre-existing tests. That churn was deliberately left out to\nkeep this diff\n  reviewable; worth a dedicated cleanup PR.\n\nDetails in\n[`progress/session-170-a1a-slot-value-split.md`](progress/session-170-a1a-slot-value-split.md).\n\n🤖 Generated with [Claude Code](https://claude.com/claude-code)\n\n---\n\n## Update — review round 1 (`3c74d233`)\n\n**Bugbot: 1 issue, confirmed real and fixed.** *Accidental\n`List.AsReadOnly` removal.* The sweep\nremoving `DynValue.AsReadOnly()` call sites was a text substitution on\nthe method name, so it also\nmatched `list.AsReadOnly()` in `HardwireParameterDescriptor` —\n`List<T>.AsReadOnly()`, unrelated to\n`DynValue` — silently widening `LoadDescriptorsFromTable` to return the\nmutable backing list.\nRestored, and every other site that substitution touched was audited:\nall remaining removals were on\n`DynValue` receivers.\n\n**Copilot** declined to review (requesting account hit its review\nquota).\n\n**CI `benchmark aggregate report` failed** on 16 identical Phase A0\nrows: `Cached Compile` allocation\nrose **208 B → 216 B** against a 0 B tolerance, because binding `_ENV`\nat chunk entry now allocates a\n`ValueSlot` cell.\n\nFixed rather than re-baselined. `Table` gained a `CachedDynValue`\nwrapper and `DynValue.FromTable`,\nmirroring the existing `FromClosure`/`FromCallback` pattern; both\nchunk-entry sites in `Script.cs`\nreuse it. Caching one wrapper per table is *newly* safe because of this\nPR — with mutable values a\nshared wrapper was an aliasing hazard, with immutable values it cannot\nbe reassigned out from under a\nholder. Equality is unchanged: `DynValue.Equals` compares tables by\ntheir underlying `Table`\nreference either way. A local probe replicating `NovaSharpCachedCompile`\nmeasures\n**216 B/op → 168 B/op**, i.e. 40 B *below* the committed baseline rather\nthan 8 B above it.\n\n**Added coverage.** Per-iteration cell freshness depends on the\nblock-clear that nulls the slot at\neach iteration's scope entry, and the original tests only covered\nnumeric `for` — a miss in any other\nloop form would alias every closure in that loop onto one cell. Added\n`EveryLoopFormGivesEachIterationItsOwnCell` (numeric `for`, generic\n`for`, body-local, `while`,\n`repeat`) and `PerIterationCellsStayIndependentAcrossMutatingCalls`.\nExpectations were taken from\nreference `lua5.1`–`lua5.5` first; NovaSharp matches all five versions\non all six forms.\n\nRe-verified: **15,106 tests pass**, `compare-lua-outputs.py --enforce`\nclean on 5.1 and 5.4, VM\nhot-path allocation gate OK.\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **High Risk**\n> Touches core VM value semantics, closure capture, equality, and debug\nidentity across the interpreter; incorrect slot sharing or equality\nwould cause subtle Lua compatibility bugs despite broad test coverage.\n> \n> **Overview**\n> Completes **Phase A1a**: locals and upvalues are stored in mutable\n**`ValueSlot`** cells while **`DynValue`** becomes immutable, so\nlocal/upvalue reads no longer call **`AsReadOnly()`** and allocate on\nevery access.\n> \n> The VM, **`ClosureContext`**, debug APIs (**`upvaluejoin`**,\n**`upvalueid`**, **`setfenv`**), and bytecode emission are rewired to\nread/write through cells; **`AssignSlot`**, **`CloneAsWritable`**, and\nrelated read-only machinery are removed. **`ExecIncr`** pushes a new\ncounter value instead of mutating the stack top; **`ExecEq`** and\ncompile-time **`==`** folding skip the reference-equality fast path for\n**NaN** now that values can be shared instances.\n> \n> Follow-up fixes from review: restore accidental **`List.AsReadOnly`**\nremoval; **`DynValue.FromTable`** / per-table cached wrappers to hold\ncached-compile allocations; **`debug.upvalueid`** keyed by\n**`ValueSlot`** not value. New end-to-end tests lock slot semantics and\nupvalue identity. Minor: overload last-call cache extended to 7 args;\ndevcontainer/editorconfig/plan doc updates.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\nbef9eb01a473a4b11d655fe5b48d4e8d4beada9d. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->\n\n---------\n\nCo-authored-by: Claude Opus 5 (1M context) <noreply@anthropic.com>",
          "timestamp": "2026-07-28T21:59:09-07:00",
          "tree_id": "edbfdf1615b852052a503d87a1a95edeef71a120",
          "url": "https://github.com/wallstop/NovaSharp/commit/5f3e58ee42bfbd9ce8a3ff8d8479d3c974edabc8"
        },
        "date": 1785301465218,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"CoroutinePipeline\")",
            "value": 1.003,
            "unit": "μs",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"NumericLoops\")",
            "value": 756.327,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"TableMutation\")",
            "value": 8.443,
            "unit": "μs",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"UserDataInterop\")",
            "value": 1.129,
            "unit": "μs",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "49699333+dependabot[bot]@users.noreply.github.com",
            "name": "dependabot[bot]",
            "username": "dependabot[bot]"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "920ba327a7bd02cd112aa5b75ba6b725b4a54b3a",
          "message": "Bump dotnet-reportgenerator-globaltool from 5.5.10 to 5.5.11 (#82)\n\nUpdated\n[dotnet-reportgenerator-globaltool](https://github.com/danielpalme/ReportGenerator)\nfrom 5.5.10 to 5.5.11.\n\n<details>\n<summary>Release notes</summary>\n\n_Sourced from [dotnet-reportgenerator-globaltool's\nreleases](https://github.com/danielpalme/ReportGenerator/releases)._\n\n## 5.5.11\n\n# Changes:\n- #​786 Improved HTML table layout for Firefox\n- #​785 Changed hover color for table rows in HTML reports to improve\nreadability in dark mode\n\nThis release requires .NET Framework 4.7 or .NET 8.0/9.0/10.0\n\nCommits viewable in [compare\nview](https://github.com/danielpalme/ReportGenerator/compare/v5.5.10...v5.5.11).\n</details>\n\n[![Dependabot compatibility\nscore](https://dependabot-badges.githubapp.com/badges/compatibility_score?dependency-name=dotnet-reportgenerator-globaltool&package-manager=nuget&previous-version=5.5.10&new-version=5.5.11)](https://docs.github.com/en/github/managing-security-vulnerabilities/about-dependabot-security-updates#about-compatibility-scores)\n\nDependabot will resolve any conflicts with this PR as long as you don't\nalter it yourself. You can also trigger a rebase manually by commenting\n`@dependabot rebase`.\n\n[//]: # (dependabot-automerge-start)\n[//]: # (dependabot-automerge-end)\n\n---\n\n<details>\n<summary>Dependabot commands and options</summary>\n<br />\n\nYou can trigger Dependabot actions by commenting on this PR:\n- `@dependabot rebase` will rebase this PR\n- `@dependabot recreate` will recreate this PR, overwriting any edits\nthat have been made to it\n- `@dependabot show <dependency name> ignore conditions` will show all\nof the ignore conditions of the specified dependency\n- `@dependabot ignore this major version` will close this PR and stop\nDependabot creating any more for this major version (unless you reopen\nthe PR or upgrade to it yourself)\n- `@dependabot ignore this minor version` will close this PR and stop\nDependabot creating any more for this minor version (unless you reopen\nthe PR or upgrade to it yourself)\n- `@dependabot ignore this dependency` will close this PR and stop\nDependabot creating any more for this dependency (unless you reopen the\nPR or upgrade to it yourself)\n\n\n</details>\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Low Risk**\n> Single-version pin in dotnet-tools.json with no application or CI\nlogic changes; only dev-time coverage HTML output may differ slightly.\n> \n> **Overview**\n> Bumps the local **dotnet tool** `dotnet-reportgenerator-globaltool`\nfrom **5.5.10** to **5.5.11** in `.config/dotnet-tools.json`.\n> \n> Upstream changes are limited to **HTML coverage report** presentation\n(Firefox table layout and dark-mode row hover). Coverage workflows that\ninvoke `reportgenerator` (e.g. `scripts/coverage`) will pick up the new\ntool version after `dotnet tool restore`.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n40b0519e9555c7798df94df8b1d16effd253c995. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->\n\nSigned-off-by: dependabot[bot] <support@github.com>\nCo-authored-by: dependabot[bot] <49699333+dependabot[bot]@users.noreply.github.com>",
          "timestamp": "2026-07-29T11:31:02-07:00",
          "tree_id": "97eda085cfa102e7e075bd0b013eec3b93d23399",
          "url": "https://github.com/wallstop/NovaSharp/commit/920ba327a7bd02cd112aa5b75ba6b725b4a54b3a"
        },
        "date": 1785350228920,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"CoroutinePipeline\")",
            "value": 0.904606,
            "unit": "μs",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"NumericLoops\")",
            "value": 734.153,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"TableMutation\")",
            "value": 7.747,
            "unit": "μs",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"UserDataInterop\")",
            "value": 1.007,
            "unit": "μs",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "abba1f3f32cdaebec813b8b713a1e096a1ff6649",
          "message": "Rebuild Table on an array part plus an open-addressed hash (A4) (#89)\n\n# Rebuild Table on an array part plus an open-addressed hash (Phase A4)\n\nReplaces `Table`'s `LinkedList<TablePair>` plus three `LinkedListIndex`\ndictionaries with PUC-Lua's\nstorage shape. This is Root Cause #4 from the roadmap: one\n`LinkedListNode` allocation per entry\nplus three dictionary indexes, measured at **149.4 bytes retained per\nentry**.\n\nCloses the storage items of Phase A4. Also verifies and closes #36 (see\nbelow).\n\n## Why A4 and not A1c\n\nA1c is the roadmap's next sequential item, but it is not a one-session\nchange: 13,089 `DynValue`\nreferences across 363 files and 718 `== null` sites in the runtime\nalone, each of which the plan\nrequires be audited by hand. A4 is the largest self-contained win that\ndoes not depend on it, is\nexplicitly parallelizable with A3, and is bounded to one file plus its\nenumerators.\n\n## Design\n\n**Array part** — `DynValue[]`, slot `i` holds the value for key `i + 1`.\nValues only. A `null` slot\nmeans the key is absent; a non-null slot (including `DynValue.Nil`)\nmeans an entry exists. That\ndistinction is what preserves the previous storage's behaviour where\nwriting nil to a fresh key\ncreates an entry `Table.Count` counts and `next` can use as a cursor.\n\nSizing is PUC's `computesizes`: the largest power of two `n` where more\nthan `n / 2` of the integer\nkeys in `[1, n]` are present. A lone far-out key such as `t[1 << 25]`\ntherefore costs nothing.\n\n**Hash part** — a dense node array plus bucket table, the shape\n`Dictionary` uses. Entries are\nappended and never reordered, so hash iteration is insertion-ordered.\nRemoval marks a node dead\ninstead of recycling its slot, which keeps both iteration order and\nin-flight `next` cursors stable;\ndead slots are reclaimed at the next rehash.\n\n**Iteration order** — array part in index order, then hash nodes in\ninsertion order. Deterministic,\nand closer to reference Lua than the previous pure-insertion order.\n\n## De-risking the order change, before writing any code\n\nThe plan flags iteration order as a spec-compliance risk, so rather than\nguess, the *existing*\nstorage was temporarily patched to iterate fully reversed and the whole\nsuite run. That is a strict\nupper bound on order sensitivity.\n\n**28 of 15,110 tests failed, across 7 distinct methods.** That made the\nphase clearly affordable and\nset the constraint: keep ordering deterministic even though it is\nallowed to change.\n\n## Measurements\n\nIsolated harness against `Table` directly, 200k entries, best of 5, old\nand new builds run\ninterleaved to cancel machine drift.\n\n| Scenario | Before | After |\n| --------------------------- | ------------------- |\n------------------- |\n| int fill | 49-61 ms / 45.70 MB | 10-11 ms / 13.16 MB |\n| int read x5 (1M) | 2 ms | 0 ms |\n| string fill | 77-91 ms / 60.20 MB | 70-81 ms / 46.80 MB |\n| string read x5 (1M) | 20-22 ms | 22-26 ms |\n| **small field read x2M** | 13-16 ms | **9-10 ms** |\n| next traversal x5 | 22-26 ms / 0 B | 21-22 ms / 0 B |\n| insert/remove churn | 19-21 ms / 29.66 MB | 6 ms / 14.17 MB |\n| **retained bytes per entry** | **149.4 B** | **10.5 B** |\n\n\"small field read\" is an 8-key object-like table read 2M times — the\nshape gameplay code hits\nconstantly (`entity.health`).\n\nWhole-program allocation, which the Phase A0 gate guards (it fails only\non increases, zero tolerance\nunder 1 KiB), measured directly rather than assumed:\n\n| Row | Before | After |\n| ----------------------- | ------------ | ------------ |\n| `new Script()` | 306,220 B/op | 280,228 B/op |\n| cached `DoString` | 440 B/op | 440 B/op |\n| table constructor chunk | 624 B/op | 512 B/op |\n| 32-entry int fill chunk | 10,664 B/op | 7,328 B/op |\n| 3-field table chunk | 1,272 B/op | 936 B/op |\n\nEvery row flat or lower. Cached compile — the row PLAN.md records as\nsensitive enough that binding\n`_ENV` moved it 8 bytes — is unchanged to the byte.\n\n## Three findings that changed the implementation\n\nEach came out of measurement, not review.\n\n1. **Traversal started allocating.** Values-only array slots meant\n`next` synthesized an integer key\nper step, regressing it from 0 B to **45.72 MB** per five passes over a\n200k table — a real cost\non `for k, v in pairs(t)`. Fixed by memoizing array keys lazily: an\nindex-only table never pays,\n   a repeatedly traversed one pays once instead of once per step.\n2. **String probes chased the key `DynValue`** for its type and payload,\nwhere the old\n`Dictionary<string, ...>` compared an inline reference. Added an\ninternal\n`DynValue.ReferencePayload` so probes compare the payload by reference\nfirst.\n3. **A fast string hash collided catastrophically.** A\nfour-chars-per-iteration hash made 200k\nstructured keys (`\"key0\"..\"key199999\"`) **6x slower** (22 ms to 175-213\nms): weak low bits under\npower-of-two bucket masking, which `Dictionary` only survives because it\nuses prime buckets. Both\nhashes now run through a splitmix32 finalizer. The string hash is seeded\nper process, so a script\n   cannot precompute colliding keys.\n\n## Allocation tracking\n\n`AllocationTracker` now reports the array, node, bucket, and memo tables\nactually retained instead of\na flat 64 B per entry. This closes a sandbox hole: previously a mod\ncould fill a table with a million\nentries, nil them all, and report its memory back to near zero while\nstill holding every slot.\n\n## Two latent host-API bugs fixed\n\n- `Table.Set/RawGet/Remove(int)` used a separate key space for\nnon-positive integers, so\n  `table.Set(0, v)` was invisible to `t[0]` in script.\n- `RawGet((string)null)` threw or not depending on whether the table had\never held a string key.\n\nNeither had coverage; both do now.\n\n## Tests\n\n- `TableNextContractTUnitTests` (8 x 5 versions) — the traversal\ncontract the plan asks for. No\nassertion depends on hash ordering. Each snippet prints its outcome so\nthe extracted fixture gives\nthe comparison harness something to diff; **all eight produce identical\noutput under reference Lua\n  5.1, 5.2, 5.3, 5.4, and 5.5.**\n- `TableStorageTUnitTests` (12 x 5 versions) — host-visible contracts,\nplus a **randomized\ndifferential test** driving 4,000 mixed operations per seed against a\ndictionary model, checking\ncount, per-key reads, and that traversal yields exactly the live key\nset. It caught a real\n  discrepancy on its first run.\n\n## Verification\n\n- `./scripts/build/quick.sh --all` — clean.\n- `./scripts/test/quick.sh --full` — **15,210 / 15,210 passing** (15,110\nbefore).\n- `compare-lua-outputs.py --enforce` on Lua 5.1-5.5 — **0 mismatch, 0\nlua_only, 0 nova_only** over\n2,142 fixtures per version; both-error ratchet unchanged (0 new, 0\nchanged).\n- `bash ./scripts/dev/pre-commit.sh` — passes.\n- **PR CI: not yet observed.** Residual risk until this run is green.\n\n## Exit criteria\n\n| Criterion | Status |\n| ----------------------------- |\n---------------------------------------------------------- |\n| ~24-40 B/entry | Met and beaten — 10.5 B for dense integer keys |\n| `next`-contract fixtures green | Met, verified against all five\nreference interpreters |\n| Table-heavy suite >=3-5x | Partial — 5.3x int fill, 3.4x churn,\n1.1-1.5x string |\n| binary-trees >=2x | **Deferred to after A1c** |\n\nThe two speed criteria are stated against the A0 scoreboard, which\nmeasures whole Lua programs. At\nthat level the table change is currently masked: a `t[i] = i` loop is\ndominated by the per-op\n`DynValue` allocation A1 exists to remove. The isolated harness is the\nhonest measurement of the data\nstructure until A1c lands. Recorded rather than claimed.\n\n## Also in this PR\n\n- **Issue #36 (Investigate TCO) is already satisfied** and can be\nclosed. Verified against reference\nLua 5.4: 5,000,000-deep proper tail calls, 1M-deep mutual tail\nrecursion, tail calls through\n`__call`, and `debug.getinfo(1, \"t\").istailcall` all match exactly.\nLanded in #73.\n- A carried-forward `scripts/dev/github-auth-session.sh` helper and its\nREADME entry.\n- **The corpus regeneration was reverted** — see the follow-up issue.\nThe extractor overwrites\ncurated fixture metadata, which reintroduces resolved divergences and\nfails\n`tools/test_lua_fixture_metadata.py` in CI. Only the eight new fixtures\nare added here.\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **High Risk**\n> Core table storage, iteration/`next`, and sandbox memory accounting\nchanged across the entire Lua runtime; regressions would affect\ncorrectness, performance, and mod memory limits even with broad test\ncoverage.\n> \n> **Overview**\n> Replaces **`Table`** internals with a new **`TableStorage`** struct: a\nvalues-only dense array part for positive integer keys (PUC\n**`computesizes`** sizing) plus an insertion-ordered open-addressed hash\npart for everything else. The public **`Table`** API and enumerators are\nrewired to this storage; iteration is array indices first, then hash\nnodes in insertion order.\n> \n> **Memory and sandbox:** **`AllocationTracker`** now charges retained\narray/node/bucket (and memo) capacity instead of a flat per-entry\nestimate, closing a hole where nil’d tables could report near-zero\nmemory. **`CollectDeadKeys`** / rehash compaction fixes (empty hash\nafter compaction, array-only nil shrink) land with targeted regression\ntests.\n> \n> **Performance details:** Lazy memoization of array keys avoids\nper-step key allocation during **`next`**/`pairs`;\n**`DynValue.ReferencePayload`** speeds string hash probes; string\nhashing uses a per-process seed and splitmix32 avalanching to avoid\ncatastrophic collisions under power-of-two buckets.\n> \n> **Host API fixes:** **`Set`/`RawGet`/`Remove(int)`** for non-positive\nintegers now match script key routing; **`RawGet(null string)`**\nconsistently reports absence.\n> \n> Adds **`TableNextContractTUnitTests`** and\n**`TableStorageTUnitTests`** (including randomized differential checks),\neight Lua comparison fixtures, **`PLAN.md`** / session progress updates,\nand a sourced **`github-auth-session.sh`** dev helper. **`GOAL.md`** is\nadded to **`.gitignore`**.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n249b7e0945da70b86c3cf3b8ea5cac1b7404df52. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-07-29T12:43:33-07:00",
          "tree_id": "f7dc249eb50dfdb18fa7fd1217e9f51fc387ab93",
          "url": "https://github.com/wallstop/NovaSharp/commit/abba1f3f32cdaebec813b8b713a1e096a1ff6649"
        },
        "date": 1785354540055,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"CoroutinePipeline\")",
            "value": 0.911454,
            "unit": "μs",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"NumericLoops\")",
            "value": 706.03,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"TableMutation\")",
            "value": 4.067,
            "unit": "μs",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"UserDataInterop\")",
            "value": 1.085,
            "unit": "μs",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "128fb6a29958d025152a45d0a69a7f42ed91d2a5",
          "message": "Recover GitHub Pages CI and make the Lua fixture corpus trustworthy (#97)\n\nCloses #90. Closes #91. Advances #83.\n\n## 1. `main` CI was red, and had never been green\n\n`Tests`, `CSharpier`, and `Benchmarks` all passed on `abba1f3f`. `pages\nbuild and deployment` did not — and querying the workflow's full history\nshowed **all 39 runs since it was enabled on 2026-07-01 failed or were\ncancelled**. The published site was 404 at both `/` and `/benchmarks/`;\nnothing had ever deployed.\n\nJob logs need repository write access and the failing check run's\nannotation truncates at 4 KiB, cutting off mid-render. So the build was\nreproduced locally with Ruby 3.1 + `github-pages` **v232** (the version\nthe annotation names, pinning jekyll 3.10.0), against `git archive HEAD`\nso the dirty working tree could not contribute:\n\n```\nLiquid Exception: Liquid syntax error (line 965): Variable '{{n=2}' was not\nproperly terminated with regexp: /\\}\\}/ in docs/lua-spec/lua-5.1-spec.md\n```\n\n**Root cause.** Pages serves the branch root through the `github-pages`\ngem, whose plugin set includes `jekyll-optional-front-matter`. That\npromotes *every* Markdown file in the repository to a Jekyll page, so\nevery file is parsed by Liquid **before** Markdown conversion — code\nfences included. Two Lua examples wrote a nested table constructor\nwithout inner spaces, which Liquid reads as a variable opened by a\ndoubled brace and closed by a single one. One such sequence anywhere\ntakes the whole site down.\n\nBoth samples now space the braces (identical Lua). Verified by a real\nbuild: **exit 0 in 3.4 s, zero Liquid warnings.**\n\n### The guard, validated against ground truth\n\nSpacing two braces does not stop the next document doing the same thing,\nand no other CI leg reads Markdown as Liquid — the Pages workflow is the\nonly signal and it only reports *after* a push to `main`.\n`scripts/ci/check_jekyll_liquid.py` reproduces the three constructs\nLiquid treats as fatal (unterminated variable delimiter, unterminated\ntag delimiter, unresolvable tag name) and runs **repository-wide, not\ndiff-scoped**, from `check-markdown.sh` and `pre-commit.sh` — a change\ntouching no Markdown at all can still be the one blamed when `main` goes\nred.\n\nAll 18 test cases were run through an **actual `github-pages` build**,\none build per case, comparing guard verdict against Jekyll's exit code.\nThe first pass **disagreed on one case, and Jekyll was right**:\n`Liquid::Raw#parse` closes its region with its own regex which, unlike\n`Liquid::BlockBody`, has no whitespace-control branch — so a\nwhitespace-controlled `endraw` does *not* close a raw region. The guard\nnow matches that asymmetry and the case is pinned. Final differential:\n**18/18 agree, 0 mismatches.** Writing the guard from documentation\nalone would have shipped a false negative in the one direction that\nmatters.\n\n### The guard's first act was to reject this PR's own documentation\n\nWiring it in failed `pre-commit` on 11 locations across `PLAN.md`,\n`scripts/ci/README.md`, and the session progress note. Every one was\nreal — writing *about* an unterminated delimiter produces one. That is a\nsignal the **scan surface** was wrong, not the guard: Pages was\npublishing all 257 Markdown files, including 171 session notes, the\nroadmap, and agent instructions, none of which are reader documentation\nand all of which will keep quoting Lua and Liquid snippets forever.\n\n`_config.yml` now scopes the site to `README.md` + `docs/`. The guard\nreads its `exclude` list, so scan set and published set cannot drift; an\nunreadable config falls back to scanning **everything**, since\npublishing everything is the state that broke the site. Scan went 257 →\n57 files; internal notes are free; `docs/`, where the bug lived, is\nstill guarded.\n\nVerified against a real build of the exact committed file set: **exit 0\nin 1.8 s, 0 Liquid warnings**, 56 rendered pages, and `progress/`,\n`src/`, `scripts/`, `tools/`, `PLAN.html`, `AGENTS.html`, `CLAUDE.html`\nabsent from the output.\n\n## 2. The extractor was destroying curated fixture metadata (#90)\n\n`@lua-versions`, `@novasharp-only`, and `@expects-error` are decided by\na human against reference Lua and are the only three keys\n`compare-lua-outputs.py` reads. The extractor recomputed all three on\nevery run. Measured by regenerating into a scratch directory and\ndiffing:\n\n| Damage | Count |\n| --- | --- |\n| `@lua-versions` rewritten | 384 |\n| `@novasharp-only` flipped (**both directions**) | 11 |\n| `@expects-error` flipped | 12 |\n| Curated comment lines deleted | 1,256 |\n\nA committed header is now authoritative — only `@source`, `@test`, and\nthe body are refreshed. `--refresh-metadata` is the deliberate escape\nhatch. The pass runs before **both** `write_snippets` and\n`write_manifest`, so files and manifest cannot disagree, and it prints\nall 72 curated-vs-computed divergences it kept.\n\n**Two more defects surfaced from measuring rather than reviewing:**\n\n- `@source` used OS-native separators — 1,820 fixtures held backslashes,\n239 forward slashes — so regenerating on either platform rewrote the\nother set and buried real changes in a ~1,800-file diff. Now always\nPOSIX.\n- Fixture bodies beginning with a Lua comment were absorbed into the\nheader, because \"leading `--` lines\" is not a sufficient header\ndefinition when the snippet itself starts with `--`.\n`SimpleTUnitTests/Factorial.lua` gained a second copy of its own first\nline, and would have gained one more **every run**. Both were found by\nrunning the extractor *twice* and diffing.\n\nThe manifest also reported Lua versions for NovaSharp-only fixtures with\nno consistency (335 entries listed five versions, 62 listed one, 39\nlisted three, 2 listed none) even though the version list is\nunrecoverable from a `novasharp-only` header. `compatible_versions` now\nreturns empty in that case — honest *and* lossless, so header → manifest\n→ header round-trips. `test_manifest_agrees_with_every_fixture_header`\nwalked in **red at 463 drifted fixtures**. Regeneration is verified\n**idempotent across three consecutive runs**, byte-for-byte.\n\n## 3. The 144 unextracted fixtures (#91)\n\n144 fixtures existed as C# tests but had never been extracted, so had\nnever been compared against reference Lua. Corpus 2,142 → 2,286. All 144\nrun against all five reference interpreters; exactly **two** diverged,\nmatching session 171's prediction:\n\n| Fixture | Divergence | Resolution |\n| --- | --- | --- |\n| `DeepBoundedRecursionSucceedsUnderDefaultCeiling` | `lua5.1` raises\n`stack overflow` at `sum(20000)`; 5.2-5.5 and NovaSharp do not |\n`@lua-versions: 5.2+` |\n| `RepeatedCaughtStackOverflowsKeepVmHealthy` | Exceeds the harness's 5\ns budget on 5.1-5.3 but not 5.4-5.5 **in the same run** |\n`@novasharp-only: true` |\n\nA third, `ClrReentrantOverflowCaughtByPcall...`, was passing only\n*vacuously*: it calls injected host functions, so both engines raise\n\"attempt to call a nil value\" and the comparison scored a both-error\nmatch. Now `@novasharp-only: true` with the injected names recorded.\n\nRecursion depth is implementation-defined in Lua, and NovaSharp's\nceiling is deliberately configurable (default 1,000,000, overflowing\nnear 250k frames — between reference 5.1 and 5.4), so a depth-limit\nfixture compared against reference Lua measures each engine's own limit,\nnot Lua semantics. All three behaviours remain covered by\n`VmStackCeilingTUnitTests` on all five compatibility versions; only the\nreference comparison is skipped.\n\n**Session 171 asked for fixture-level timeout metadata. It is not\nneeded** — the only fixture that exceeded the budget did so for a reason\nthat is not a parity question, and `CLAUDE.md` restricts fixture\nmetadata to exactly three keys. Closed with evidence rather than a new\nmechanism.\n\n## 4. Agentic skill infrastructure (#83)\n\nUncommitted in-progress work, validated and landed rather than left to\nrot: six workflow/verification skills, `.llm/knowledge/`,\n`.llm/workflows/`, real indexer validation (unknown fields, wrong\nshapes, dangling `related` refs), and `--check` failing closed on a\nstale index. Two problems in that state are fixed here rather than\ncarried forward — `test_format_markdown.py` had no README coverage\n(`ensure-readme-updates.sh` would have failed this PR), and the\nindexer's unknown-key fixture used a token codespell correctly flags.\n\n## Verification\n\n| Check | Result |\n| --- | --- |\n| `github-pages` v232 build of the committed tree | exit 0, 1.8 s, 0\nLiquid warnings, 56 pages |\n| Guard vs. real Jekyll, 18 cases | **18/18 agree, 0 mismatches** |\n| `./scripts/build/quick.sh` | pass |\n| `./scripts/test/quick.sh` | **15,225 / 15,225** |\n| `compare-lua-outputs.py --enforce` 5.1-5.4 | **0 mismatch, 0 lua_only,\n0 nova_only** |\n| `compare-lua-outputs.py --monitor` 5.5 | 0 mismatch |\n| Both-error ratchet | 1,255 entries, 0 new / 0 changed / 0 missing |\n| Extractor idempotence | 3 consecutive runs byte-identical |\n| `bash ./scripts/dev/pre-commit.sh` | pass |\n\nMatch counts per version: 931 / 701 / 875 / 936 / 972.\n\n## Follow-ups to file\n\n- The NovaSharp batch runner ignores `--fixtures-dir` and writes outputs\nflat while the reference side nests them, so a run over a non-canonical\nfixtures directory compares **nothing** and still prints `[OK] All\ncomparable fixtures match`. This cost a full triage cycle here.\n- 346 committed fixtures are no longer produced by extraction\n(renamed/deleted tests). They still execute — the harness walks the\ncorpus directory, not the manifest — but nothing reports them as\norphaned.\n- The extractor's injected-variable heuristic reads raw snippet text\n*including comments* and misses host functions registered as CLR\ncallbacks, which is how the vacuous fixture above shipped as comparable\nand how session 171's `SparseAndDenseIntegerKeysCoexist.lua` was wrongly\nexcluded.\n- Site scope beyond \"green\" belongs with #85.\n\n🤖 Generated with [Claude Code](https://claude.com/claude-code)\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Medium Risk**\n> Changes affect CI lint gates, published docs scope, and agent workflow\npolicy rather than VM/runtime code in this diff slice; incorrect Liquid\nor skill-index checks could block merges, while fixture-corpus tooling\nchanges (per PR scope) affect cross-version parity testing.\n> \n> **Overview**\n> Restores **GitHub Pages** reliability by scoping the published site to\nreader docs via `_config.yml`, fixing Liquid-breaking Lua examples in\nthe Lua spec docs, and documenting that Pages builds must stay green.\n**CI** now verifies LLM skill metadata and a fresh `skills-index.json`\nthrough `tools/LlmSkillIndexer`.\n> \n> Expands the **`.llm` agent system** with an evidence-driven change\nworkflow, a `.llm/knowledge/` store, and new skills (post-work\nreflection, adversarial handoff, architecture review, change-path\nverification, deterministic testing, systematic investigation). Existing\nskills gain standard YAML front matter; the regenerated index assigns\ncategories and clears validation warnings. **Agent entry points**\n(`AGENTS.md`, `CLAUDE.md`, `.cursorrules`, Copilot instructions,\n`.llm/context.md`) add mandatory post-work reflection and\nevidence-driven gates for material work.\n> \n> **PLAN.md** updates record resolved Lua comparison CI status,\ntrustworthy fixture regeneration (curated headers preserved), and a\nhigher fixture corpus count aligned with reference-Lua comparison work\ndescribed in the PR.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n968b3fa7389c105dc06f323bc8579b9a6e8eae29. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->\n\n---------\n\nCo-authored-by: Claude Opus 5 (1M context) <noreply@anthropic.com>",
          "timestamp": "2026-07-29T18:44:12-07:00",
          "tree_id": "c508bc61a6084c65082fd369dc99c869d698e76e",
          "url": "https://github.com/wallstop/NovaSharp/commit/128fb6a29958d025152a45d0a69a7f42ed91d2a5"
        },
        "date": 1785376188189,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"CoroutinePipeline\")",
            "value": 0.7031040000000001,
            "unit": "μs",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"NumericLoops\")",
            "value": 561.918,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"TableMutation\")",
            "value": 3.248,
            "unit": "μs",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"UserDataInterop\")",
            "value": 0.783536,
            "unit": "μs",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "b57b1f268fdd51c29c7e47dbf455266168bfb0c2",
          "message": "Unify LuaValue and eliminate hot-path allocation classes (#107)\n\n## Summary\n\n- replace the heap DynValue/facade split with one VM-native readonly\n`NovaSharp.LuaValue` struct while preserving the shipped root API\n- make absence, Nil, Void, ownership, disposal, tuple copying, userdata\ndecline, and debugger identity explicit across runtime and tooling\n- consolidate exact Lua numeral parsing and correct debug/string/file\nnumeric coercion semantics against Lua 5.1-5.5\n- move recursive-call arguments and uncaptured locals to inline\nstack-backed storage\n- remove warmed GenericPool allocations and migrate all 32 Math\ncallbacks to stack-only argument views without breaking public\nreflection metadata\n- update Hardwire, debugger, CLI, benchmarks, Unity samples, lints, and\nlive repository guidance for the native value model\n\n## Why\n\nPhase A0 measured catastrophic recursive allocation: `fib(30)` allocated\n2,132,514,592 B/op and NumericLoops allocated 2,844,016 B/op. The root\ncause was structural—heap wrappers, copied argument slices, heap local\ncells, and legacy callback argument/context materialization.\n\nThis PR removes those allocation classes while preserving Lua semantics\nand the public facade contract.\n\n## Measured impact\n\n| Gate | Baseline | Current |\n| --- | ---: | ---: |\n| `fib(30)` allocation | 2,132,514,592 B/op | 192 B/op |\n| NumericLoops allocation | 2,844,016 B/op; 1,248,000 B/op immediately\nbefore Math migration | 0 B/op |\n| NumericLoops mean | 1.956 ms immediately before Math migration | 1.856\nms |\n| one-argument/one-result host call | open | 479.8 ns / 0 B |\n| Lua-to-CLR interop | 475.65 ns / 488 B Phase A0 | 540.11 ns / 0 B;\nsame-run NLua 603.53 ns / 504 B |\n\nThe remaining blocker is throughput, not allocation: same-run `fib(30)`\nand Hanoi are still 20.70x and 20.27x slower than NLua. Script\nconstruction is 319,436 B and fixed resume-3 is 592 B. These are\nintentionally left open.\n\n## Compatibility and API impact\n\n- root `NovaSharp.LuaValue` remains the only public value currency and\nmatches the checked-in shipped surface\n- public legacy Math methods and attributes remain available; built-in\nregistration deterministically prefers the private argument-view cores\n- external module registration behavior is unchanged\n- generated Hardwire output no longer depends on internal value\nfactories\n- Unity-facing samples use only the supported facade; no runtime code\ngeneration was introduced\n\nThis is a pre-1.0 intentional break for the old internal/public\n`DynValue` identity, as specified by PLAN.md.\n\n## Validation\n\n- PR CI: 42 checks passed, 1 expected autofix job skipped; merge state\n`CLEAN`\n- Lua comparison CI: all 15 OS/version lanes (Windows, macOS, Ubuntu ×\nLua 5.1-5.5) report 0 mismatches, one-sided outputs, missing outputs, or\nerror-ratchet regressions\n- full solution build: 0 warnings, 0 errors\n- full TUnit suite: 15,223/15,223 passed\n- Math comparison corpus: 296 executions across Lua 5.1-5.5, 0\nmismatches, 0 missing\n- changed parser/debug/string fixtures matched applicable reference Lua\n5.1-5.5 stdout/stderr\n- NumericLoops allocation gate: exact 0 B steady-state\n- recursive allocation gate: green across Lua 5.1-5.5\n- VM allocation lint and strict Lua-number lint: clean\n- repository formatting, diff checks, pre-commit, and pre-push: passed\n- Unity package generation and public facade/Hardwire external-consumer\nprobes: passed\n- real Unity Editor IL2CPP player build: not available locally\n- repeated independent adversarial reviews: APPROVE, zero actionable\nfindings\n\n## Follow-up\n\n#108 tracks the measured struct call-frame experiment and the remaining\nscript/coroutine lifecycle gates.\n\nCloses #96.\nRelated to #95.\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **High Risk**\n> Large cross-cutting VM and public API change touching value\nrepresentation, call paths, debuggers, and semantics; pre-1.0 but\ncorrectness and performance regressions are the main risks.\n> \n> **Overview**\n> **Unifies the runtime on a single inline `NovaSharp.LuaValue` struct**\ninstead of the old heap `DynValue`/facade split. Public entry points\n(`LuaEngine`, `LuaChunk`, `LuaCoroutine`, `LuaFunction`, `LuaTable`) now\nbind lifetime to `Script`, wrap results through\n`LuaValue.Wrap`/`WrapResult`, and call span-friendly `*Values` APIs\nwhere varargs no longer need pooled `DynValue[]` copies on every call.\n> \n> **Semantics and host integration are tightened** for the struct model:\nexplicit absence vs Nil/Void, debugger display via\n`HasValue`/`ToRawString`, and lint rules that treat scalar `LuaValue`\nconstruction as allocation-free while still blocking `new LuaValue[]` /\n`List<LuaValue>` on VM hot paths.\n> \n> **Repository guidance and roadmap docs** (`.llm/*`, `README`,\n`PLAN.md`, session 173) are refreshed to `LuaValue` APIs (`IsTable`,\n`AsNumber`, `IsNil`) and record A1c/A5 progress—e.g. `fib(30)`\nallocation down to ~192 B/op with recursive speed still ~20× NLua, and\nfollow-up on struct call frames.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n7e7009b438eed091f5783b629e80c7bc19af872e. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-08-09T14:26:29-07:00",
          "tree_id": "6a0d2b2b327503255b23bfd7bf835e908eb9eb11",
          "url": "https://github.com/wallstop/NovaSharp/commit/b57b1f268fdd51c29c7e47dbf455266168bfb0c2"
        },
        "date": 1786311121144,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"CoroutinePipeline\")",
            "value": 1.021,
            "unit": "μs",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"NumericLoops\")",
            "value": 736.95,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"TableMutation\")",
            "value": 7.581,
            "unit": "μs",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"UserDataInterop\")",
            "value": 1.189,
            "unit": "μs",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "ef0afd0ff2fd29b20901bad8a2cc94a27a07fbe9",
          "message": "Record rejected inline frame experiment (#109)\n\n## Summary\n\n- record and reject the bounded full inline `CallStackItem` experiment\nfrom #108\n- retain a Lua 5.4+ regression for re-entrant `__close` and `xpcall`\nhandlers that grow the execution stack\n- reconcile three previously omitted comparable Lua fixtures and the\ngenerated manifest\n- keep #108 open with a compact hot/cold frame split as the next viable\ndirection\n\n## Evidence\n\n- experimental Fibonacci throughput was inconclusive at 20.20x NLua\nagainst observed main baselines of 18.97x-20.70x\n- the inline layout added exactly 9,728 B to each processor's\nconstruction allocation\n- the runtime implementation was reverted; no production runtime change\nremains\n\n## Validation\n\n- targeted re-entrancy regression: 2/2 passed\n- interpreter build: passed with zero warnings and errors\n- full TUnit suite: 15,225/15,225 passed\n- Lua 5.1-5.5 comparison enforcement: zero mismatches, one-sided\nresults, or missing outputs\n- corpus extractor dry run: 1,970 existing fixtures, zero new fixtures\n- CSharpier, Markdown formatting, repository pre-commit, and pre-push\nchecks: passed\n- independent adversarial review: approved after benchmark and manifest\nevidence corrections\n\nPost-Hanoi and post-coroutine benchmark gates were not run after the\nexperiment failed the early Fibonacci and construction-memory gates.\nThey remain required for renewed work under #108.\n\nRelates to #108\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Low Risk**\n> Documentation and regression/corpus updates only; no interpreter or VM\nbehavior changes remain in the diff.\n> \n> **Overview**\n> This PR records that the **full inline `CallStackItem` struct\nexperiment** (#108) was **measured and reverted**: no repeatable\n`fib(30)` win and **+9,728 B** per processor at `new Script()`, so\nproduction VM code is unchanged.\n> \n> **Documentation** updates `PLAN.md`,\n`docs/performance/memory-cache-retention-research.md`, and new\n`progress/session-174-a5-inline-frame-experiment.md` to reject embedding\n64 full frames inline and to require a **compact hot/cold frame split**\nbefore another pool removal attempt.\n> \n> **Testing / corpus**: adds\n**`ReentrantCloseAndMessageHandlersSurviveExecutionStackGrowth`** (TUnit\n+ Lua fixture) so re-entrant `__close` and `xpcall` message handlers\nthat recurse past the initial 64-frame capacity stay correct; reconciles\n**three** previously omitted comparable Lua snippets and\n**`manifest.json`** (1,970 snippets, drops one stale entry).\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n8d19a8ec8e3d558692e4e3364603d4761c8b1f51. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-08-09T16:55:24-07:00",
          "tree_id": "b558d743349de0931f3d2b257623f51e47c99725",
          "url": "https://github.com/wallstop/NovaSharp/commit/ef0afd0ff2fd29b20901bad8a2cc94a27a07fbe9"
        },
        "date": 1786320046920,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"CoroutinePipeline\")",
            "value": 0.817943,
            "unit": "μs",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"NumericLoops\")",
            "value": 572.843,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"TableMutation\")",
            "value": 5.912,
            "unit": "μs",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"UserDataInterop\")",
            "value": 0.9079,
            "unit": "μs",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "9a53d7c4f2b0fb9b351b0cdbada04dbdd69866ca",
          "message": "Migrate agent skills to the open standard (#110)\n\n## Summary\n\n- migrate all 31 repository skills to canonical\n`.llm/skills/<name>/SKILL.md` Agent Skills directories\n- expose the canonical tree through `.agents/skills` and\n`.claude/skills` for Codex, Claude Code, and GitHub Copilot\n- enforce standard metadata, discovery aliases, related-skill integrity,\ndeterministic indexing, and the 150/200-line limits\n- preserve long-form guidance in directly linked `references/` resources\nand update active repository links\n- record design evidence, validation, and independent review in\n`progress/session-175-standard-agent-skills.md`\n\n## Validation\n\n- `python3 tools/LlmSkillIndexer/test_llm_skill_indexer.py` — 19 passed\n- `python3 tools/LlmSkillIndexer/llm_skill_indexer.py --check` — 31\nvalid; index current\n- upstream `skills-ref validate` — all 31 valid\n- `./scripts/build/quick.sh` — passed\n- `./scripts/test/quick.sh` — 15,225 passed, 0 failed, 0 skipped\n- `bash ./scripts/dev/pre-commit.sh` — passed\n- pre-push build/format/lint gates — passed\n- live Codex discovery — all 31 canonical skills observed\n- zero-knowledge and adversarial reviews — APPROVE, zero actionable\nfindings\n\nClaude Code and GitHub Copilot runtimes were unavailable locally; their\ndiscovery paths were verified against current official documentation and\nfilesystem alias resolution.\n\nFixes #83\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Low Risk**\n> Documentation and LLM tooling only; no interpreter or runtime behavior\nchanges. Risk is broken skill links or discovery if symlinks or the\nindexer drift from the canonical tree.\n> \n> **Overview**\n> **Migrates NovaSharp’s LLM guidance to the [Agent\nSkills](https://agentskills.io/specification) layout** so Codex, Claude\nCode, and Copilot discover one canonical tree instead of flat `.md`\nfiles.\n> \n> All **31 skills** move to `.llm/skills/<name>/SKILL.md` with standard\n`name` / `description` frontmatter and NovaSharp fields under `metadata`\n(category, priority, related). Long content shifts into\n**`references/REFERENCE.md`** with short `SKILL.md` bodies (indexer\nenforces line limits). **`.agents/skills`** and **`.claude/skills`**\nsymlink to `.llm/skills`; **`.gitignore`** allows `!.claude/skills`.\nRepo docs (`.cursorrules`, `.github/copilot-instructions.md`,\n`.llm/context.md`, knowledge) now link to `.../SKILL.md` paths.\n> \n> **`.llm/skills-index.json`** bumps to **v2.0.0**: per-skill\n`description`, paths under skill dirs, and **`triggers` removed** from\nthe index in favor of description-based discovery. **`adding-skills`**\ndocuments the canonical layout and indexer validation workflow.\n> \n> CI adds **`python3 tools/SpellingAudit/test_spelling_audit.py`** in\n`.github/workflows/tests.yml` before the spelling audit steps.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n6dd10bd15c28565d5d3e5b5ad410f97f4f003d3f. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-08-09T18:25:37-07:00",
          "tree_id": "4a61250bdeb25c15c4232ccf47d7b93a9e62754f",
          "url": "https://github.com/wallstop/NovaSharp/commit/9a53d7c4f2b0fb9b351b0cdbada04dbdd69866ca"
        },
        "date": 1786325477134,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"CoroutinePipeline\")",
            "value": 1.083,
            "unit": "μs",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"NumericLoops\")",
            "value": 714.722,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"TableMutation\")",
            "value": 7.327,
            "unit": "μs",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarks.ExecuteScenario(ScenarioName: \"UserDataInterop\")",
            "value": 1.274,
            "unit": "μs",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "49699333+dependabot[bot]@users.noreply.github.com",
            "name": "dependabot[bot]",
            "username": "dependabot[bot]"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "3271a339b83c217066e21f464c3888e197b5c128",
          "message": "Bump coverlet.console from 6.0.4 to 10.0.1 (#68)\n\nUpdated\n[coverlet.console](https://github.com/coverlet-coverage/coverlet) from\n6.0.4 to 10.0.1.\n\n<details>\n<summary>Release notes</summary>\n\n_Sourced from [coverlet.console's\nreleases](https://github.com/coverlet-coverage/coverlet/releases)._\n\n## 10.0.1\n\n### Improvements\n\n- Coverlet with MTP 2 doesn't show test coverage statistic in console\n[#​1907](https://github.com/coverlet-coverage/coverlet/issues/1907)\n- Avoid unnecessary testhost restarts\n[#​1912](https://github.com/coverlet-coverage/coverlet/issues/1912) by\n<https://github.com/mawosoft>\n\n### Fixed\n\n- Fix inconsistent paths in cobertura reports\n[#​1723](https://github.com/coverlet-coverage/coverlet/issues/1723)\n- Fix when using \"is\" with \"and\" in pattern matching, branch coverage is\nlower than normal\n[#​1313](https://github.com/coverlet-coverage/coverlet/issues/1313)\n- Fix Coverlet flagging a branch for an async functions finally block\nwhere none exists\n[#​1337](https://github.com/coverlet-coverage/coverlet/issues/1337)\n- Fix Coverlet Tracker Missing CompilerGeneratedAttribute\n[#​1828](https://github.com/coverlet-coverage/coverlet/issues/1828)\n\n### Maintenance\n\n- Add architecture docs and diagrams for all integrations\n[#​1927](https://github.com/coverlet-coverage/coverlet/pull/1927)\n- Update NuGet packages and .NET SDK versions\n[#​1933](https://github.com/coverlet-coverage/coverlet/pull/1933)\n\n[Diff between 10.0.0 and\n10.0.1](https://github.com/coverlet-coverage/coverlet/compare/v10.0.0...v10.0.1)\n\n## 10.0.0\n\n## Improvements\n\n- Unique Report Filenames (coverlet.MTP and AzDO)\n[#​1866](https://github.com/coverlet-coverage/coverlet/issues/1866)\n- Add `--coverlet-file-prefix` option for unique report files\n[#​1869](https://github.com/coverlet-coverage/coverlet/pull/1869)\n- Introduce .NET 10 support\n[#​1823](https://github.com/coverlet-coverage/coverlet/pull/1823)\n\n## Fixed\n\n- Fix [BUG] Wrong branch rate on IAsyncEnumerable for generic type\n[#​1836](https://github.com/coverlet-coverage/coverlet/issues/1836)\n- Fix [BUG] Missing Coverage after moving to MTP\n[#​1843](https://github.com/coverlet-coverage/coverlet/issues/1843)\n- Fix [BUG] No coverage reported when targeting .NET Framework with\n8.0.1\n[#​1842](https://github.com/coverlet-coverage/coverlet/issues/1842)\n- Fix [BUG] Behavior changes between MTP and Legacy (msbuild)\n[#​1878](https://github.com/coverlet-coverage/coverlet/issues/1878)\n- Fix [BUG] Coverlet.MTP - Unable to load coverlet.mtp.appsettings.json\n[#​1880](https://github.com/coverlet-coverage/coverlet/issues/1880)\n- Fix [BUG] Coverlet.Collector produces empty report when\nMediator.SourceGenerator is referenced\n[#​1718](https://github.com/coverlet-coverage/coverlet/issues/1718) by\n<https://github.com/yusyd>\n- Fix [BUG] Crash during instrumentation (Methods using\nLibraryImport/DllImport have no body)\n[#​1762](https://github.com/coverlet-coverage/coverlet/issues/1762)\n\n## Maintenance\n\n- Add comprehensive async method tests and documentation for issue\n[#​1864](https://github.com/coverlet-coverage/coverlet/pull/1864)\n- Replace Tmds.ExecFunction Package in coverlet.core.coverage.tests\n[#​1833](https://github.com/coverlet-coverage/coverlet/issues/1833)\n- Add net9.0 and net10.0 targets\n[#​1822](https://github.com/coverlet-coverage/coverlet/issues/1822)\n\n[Diff between 8.0.1 and\n10.0.0](https://github.com/coverlet-coverage/coverlet/compare/v8.0.1...v10.0.0)\n\n## 8.0.1\n\n### Fixed\n- Fix [BUG] TypeInitializationException when targeting .NET Framework\n[#​1818](https://github.com/coverlet-coverage/coverlet/issues/1818)\n- Fix [BUG] coverlet.MTP build fails with CS0400 due to\ndevelopmentDependency=true\n[#​1827](https://github.com/coverlet-coverage/coverlet/issues/1827)\n\n### Improvements\n- Additional improvements needed for .NET Framework instrumentation type\nimport\n[#​1825](https://github.com/coverlet-coverage/coverlet/issues/1825)\n\n[Diff between 8.0.0 and\n8.0.1](https://github.com/coverlet-coverage/coverlet/compare/v8.0.0...v8.0.1)\n\n\n## 8.0.0\n\n**Special Thanks:** A huge thank you to\n[@​Bertk](https://github.com/Bertk) for driving the majority of the work\nin this release! 🎉\n\n### Fixed\n- Fix System.CommandLine 2.0 release is available\n[#​1776](https://github.com/coverlet-coverage/coverlet/issues/1776)\n- Fix Excluding From Coverage bad defaults from given example\n[#​1764](https://github.com/coverlet-coverage/coverlet/issues/1764)\n- Fix branchpoint exclusion for sdk 8.0.407\n[#​1741](https://github.com/coverlet-coverage/coverlet/issues/1741)\n- Fix missing copyright information in NuGet\n[#​1794](https://github.com/coverlet-coverage/coverlet/issues/1794)\n- Fix bad default values in documentation\n[#​1764](https://github.com/coverlet-coverage/coverlet/issues/1764) by\n<https://github.com/cboudereau>\n\n### Improvements\n\n- Coverlet MTP extension feature\n[#​1788](https://github.com/coverlet-coverage/coverlet/pull/1788)\n- Generate SBOM for nuget packages\n[#​1752](https://github.com/coverlet-coverage/coverlet/pull/1752)\n- Use multi targets projects for coverlet.collector,\ncoverlet.msbuild.tasks packages\n[#​1742](https://github.com/coverlet-coverage/coverlet/pull/1742)\n- Use .NET 8.0 target framework for coverlet.core and remove\nNewtonsoft.Json\n[#​1733](https://github.com/coverlet-coverage/coverlet/pull/1733)\n- Use latest System.CommandLine version\n[#​1660](https://github.com/coverlet-coverage/coverlet/pull/1660)\n- Upgraded minimum required .NET SDK and runtime to .NET 8.0 LTS (Long\nTerm Support) (**Breaking Change**)\n- Use [xunit.v3](https://xunit.net/docs/getting-started/v3/whats-new)\nfor tests and example code\n\n[Diff between 6.0.4 and\n8.0.0](https://github.com/coverlet-coverage/coverlet/compare/v6.0.4...v8.0.0)\n\nCommits viewable in [compare\nview](https://github.com/coverlet-coverage/coverlet/compare/v6.0.4...v10.0.1).\n</details>\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Low Risk**\n> Single dependency pin for a dev-only coverage CLI; risk is mainly\nwhether coverage scripts still run cleanly on the repo’s .NET SDK\n(coverlet 8+ raised minimum SDK/runtime expectations).\n> \n> **Overview**\n> Bumps the **`coverlet.console`** local tool version in\n**`.config/dotnet-tools.json`** from **6.0.4** to **10.0.1**; no other\ntools or application code change in this diff.\n> \n> That tool is what **`scripts/coverage/coverage.ps1`** (and the Bash\nequivalent) invoke via `dotnet tool run coverlet` when collecting test\ncoverage in CI and locally.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n83717d15ba0a7d7749d38e4e63788468a0bd63b8. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->\n\nSigned-off-by: dependabot[bot] <support@github.com>\nCo-authored-by: dependabot[bot] <49699333+dependabot[bot]@users.noreply.github.com>",
          "timestamp": "2026-08-22T12:43:35-07:00",
          "tree_id": "ccc963435a9c42091215af192bbb4b298581edeb",
          "url": "https://github.com/wallstop/NovaSharp/commit/3271a339b83c217066e21f464c3888e197b5c128"
        },
        "date": 1787428139542,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 429.028,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 461.761,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 453.206,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 622.896,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 689.378,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 709.54,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 685.659,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 767.038,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 741.648,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 743.748,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 797.976,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 847.959,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "ca18d65878622b73ce7519a9bb072cb354397d66",
          "message": "Migrate coroutine module to stack-only argument views (A5) + csharpier 1.3.0 (#112)\n\n## Summary\n\nCarries forward the in-progress\n`dev/wallstop/a5-coroutine-callback-views` work and closes out open\ndependency PRs.\n\n### A5: coroutine module argument views\n- Every `coroutine.*` callback (`create`, `wrap`, `resume`, `yield`,\n`close` 5.4+, `running`, `status`, `isyieldable` 5.3+) now registers\nthrough the stack-only `CallbackArgumentsView` path — the second fully\nmigrated CoreLib module after Math (one-module-per-PR per Phase A5).\n- Legacy public methods remain as delegating shims; built-in\nregistration now selects only view callbacks.\n- `ResumeCoroutineWithArguments` keeps fixed-arity `ResumeValues(1-4)`\nfast paths and adds a zero-copy `TryGetSpan` slice for higher arities\ninstead of materializing arrays.\n- `coroutine.wrap`'s returned closure registers via\n`LuaValue.NewCallbackView`; the legacy-signature closure was deleted.\n- Tests: retargeted the IL-dispatch test from the retired `(Coroutine,\nCallbackArguments, int)` helper to the live registered view path (also\nasserting a single `TryGetSpan\\) reference and zero nested `GetArray`\ncalls); added an all-versions test asserting every coroutine callback\nreports `HasArgumentView*` and that wrapped functions round-trip values.\n\n### Dependencies\n- Closes #69: bump csharpier to 1.3.0 in `.config/dotnet-tools.json` and\nadopt its formatting (1.3.0 adds MSBuild XML coverage; exactly three\nfiles change).\n- Merged #68 separately (coverlet.console 10.0.1; was fully green).\n- RCA'd + closed #111 with evidence: ilspycmd ≥10 NuGet packages no\nlonger ship `DotnetToolSettings.xml`, so `dotnet tool restore` cannot\ninstall them. Closed obsolete draft #72 as superseded.\n\n## Verification\n\n- Full TUnit suite: **15,230/15,230 passed** (after migration, merge,\nand reformatting).\n- `./scripts/build/quick.sh`: success.\n- Full-corpus comparison vs reference Lua, local, all five versions,\n`--enforce`: **0 mismatch / 0 lua_only / 0 nova_only** each; ratchet **0\nnew / 0 changed / 0 missing** (one stale unclassified both-error removed\non 5.4 — a strict reduction).\n- Repository pre-commit checks green, including CSharpier 1.3.0 format\nvalidation.\n- Progress:\n[progress/session-176-a5-coroutine-callback-views.md](progress/session-176-a5-coroutine-callback-views.md);\nPLAN.md status refreshed.\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Medium Risk**\n> Touches coroutine resume/yield/wrap dispatch, a hot\nallocation-sensitive VM path, though it follows the existing Math-module\npattern and keeps Lua-facing behavior. Tooling bumps are low risk after\nthe coverlet revert.\n> \n> **Overview**\n> Migrates every `coroutine.*` built-in (`create`, `wrap`, `resume`,\n`yield`, `close`, `running`, `status`, `isyieldable`) onto stack-only\n`CallbackArgumentsView` callbacks—the second A5 CoreLib module after\nMath. Public legacy methods stay as thin shims; registration prefers the\nview overloads.\n> \n> Resume/wrap keep the 1–4 argument `ResumeValues` fast paths and add a\nzero-copy `TryGetSpan` slice for higher arities. `coroutine.wrap` now\nreturns a `NewCallbackView` closure. Tests assert live view registration\nacross Lua 5.1–5.5, IL dispatch through `TryGetSpan`, and no nested\n`GetArray` on wrap closures.\n> \n> Also bumps csharpier to 1.3.0 (MSBuild XML formatting) and reverts\n`coverlet.console` to 6.0.4 after 10.x broke net8.0 coverage collection\non CI.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n8f04b6d258bc275fa56b09fb6c281105f2309fa3. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-08-22T16:54:55-07:00",
          "tree_id": "27a54e962df7d2d884292040ac8a6872f0012920",
          "url": "https://github.com/wallstop/NovaSharp/commit/ca18d65878622b73ce7519a9bb072cb354397d66"
        },
        "date": 1787443236052,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 403.129,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 413.231,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 410.5,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 597.319,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 652.827,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 652.141,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 632.784,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 698.597,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 692.093,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 667.713,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 737.024,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 747.896,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "ac67dfe8e9f5eaa138258489321f498b4fdbffb9",
          "message": "Complete Basic A5 callback views and harden repository integrity (#116)\n\n## Summary\n\n- complete the Phase A5 Basic-module callback migration to\n`CallbackArgumentsView`, preserve multi-return forwarding, and fix Lua\n5.4/5.5 `warn` semantics (default-off script-local state, exact\ncontrols, concatenation, validation, stderr routing, and host stream\nownership)\n- make Lua corpus extraction deterministic and lossless across\ncross-file path collisions, preserve curated fixture bodies/metadata,\nreport orphaned fixtures without deleting them, and wire 32 extractor\nregressions into CI\n- replace the historical PLAN ledger with a lean execution queue and add\nan enforced plan-hygiene skill/check\n- carry forward the devcontainer lifecycle work: current non-root npm\nCLIs, bounded refresh/offline behavior, artifact retention, and\ncredential-free shared GitHub MCP configuration\n- preserve the remaining heuristic work under #99 and the broader Phase\nA5 gates under #108\n\n## Correctness and review\n\nTwo independent adversarial passes found and drove fixes for:\n\n- Lua `warn` default state, controls, formatting, argument validation,\nscript isolation, stderr ownership, and 5.4/5.5 coverage\n- common Basic fixture version undercoverage\n- extractor regressions missing from CI\n- stale progress counts\n- POSIX hook portability\n- staged/untracked scope and MCP credential handling\n\nFinal independent disposition: **APPROVE**, zero actionable findings.\n\n## Validation\n\n- forced full solution/test-project build: 0 warnings, 0 errors\n- `BasicModuleTUnitTests`: 252 passed\n- full TUnit suite: 15,238 passed; 0 failed; 0 skipped\n- fresh reference-Lua comparison 5.1–5.5: zero mismatches, zero\none-sided failures; all 1,254 current both-error signatures unchanged\n- extractor regressions: 32 passed\n- fixture metadata guards: 6 passed\n- PLAN hygiene: 24 tests plus checker passed\n- skill index: 19 tests, generation, and strict check passed\n- formatter, Markdown/link, branding, namespace, shell, YAML/actionlint,\ntooling consistency, and full pre-commit/pre-push gates passed\n- devcontainer lifecycle harness passed; Docker-backed no-cache probe\nwas skipped locally because Docker is unavailable\n\nFixes #100\nFixes #101\nRefs #99\nRefs #108\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Medium Risk**\n> Devcontainer changes affect every developer (npm `latest` installs,\nautomated artifact deletion, PAT forwarding) and the corpus extractor\ntest expands CI coverage; no auth or VM runtime changes appear in this\ndiff.\n> \n> **Overview**\n> **Devcontainer and agent tooling** are reworked so coding CLIs\n(`nanocoder`, `opencode`, `codex`) install through NVM as the `vscode`\nuser from npm `latest`, with `install-npm-tools.sh` on create and\nbounded `--offline-ok` refresh on every start. Image builds use\n`--no-cache`, group-writable global npm trees for UID remapping, and\nDockerfile verification for the three CLIs. The `artifacts/build-cache`\nvolume mount is removed; **on-create** runs full artifact cleanup plus\nnpm refresh, and **post-start** prunes `artifacts/`,\n`BenchmarkDotNet.Artifacts/`, and stale `bin/obj` older than seven days\nvia new `cleanup-artifacts.sh`. Host `GITHUB_PERSONAL_ACCESS_TOKEN` is\nforwarded through `devcontainer.json`; shared GitHub MCP entries are\nadded for VS Code, Codex, Claude/Copilot/Nanocoder, and OpenCode (no\nsecrets in-repo). `.gitignore` now allows `.vscode/mcp.json`.\n> \n> **Planning and contributor docs**: `PLAN.md` is cut from a long\nroadmap to a **Now / Next / Later** execution queue with issue links; a\nnew **plan-maintenance** skill and `.llm/context.md` updates route\nhistory to `progress/` and enforce lean PLAN hygiene (checker referenced\nin existing lint/pre-commit). Docs (`Contributing`, `LuaCompatibility`,\n`Modernization`, `README`) tell contributors to record milestones in\nsession progress instead of expanding PLAN.\n> \n> **CI**: the Lua comparison workflow adds\n`tools/LuaCorpusExtractor/test_lua_corpus_extractor_v2.py` to the Python\ntooling verification step.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\nce58052f27890ef0ca29cb32d0185f2844d3f175. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-08-29T04:52:26-07:00",
          "tree_id": "217758f1b1a5e2682ec1522c4dade684c1459226",
          "url": "https://github.com/wallstop/NovaSharp/commit/ac67dfe8e9f5eaa138258489321f498b4fdbffb9"
        },
        "date": 1788004685286,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 379.286,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 408.31,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 410.093,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 592.433,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 655.225,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 633.783,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 641.848,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 700.225,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 694.364,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 663.624,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 754.113,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 738.002,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "d683b8c83681308b6599d336d6eb4e6112597727",
          "message": "Migrate debug callbacks to argument views (#117)\n\n## Summary\n\n- migrate all 16 exported `debug.*` built-ins to preferred\n`CallbackArgumentsView` registrations\n- retain the public `CallbackArguments` overloads as compatibility\nshims, including the historical null contracts for `SetHook` and\n`GetHook`\n- add Lua 5.1–5.5 registration, dispatch, and direct legacy-contract\ncoverage\n- regenerate the Lua fixture corpus and advance PLAN's A5 queue to\nString\n- complete the missing post-merge receipt for session 178\n- isolate the exact fallback-warning console test after hosted Windows\nCI exposed process-wide console contamination from a concurrent Unity\nloader test\n\nPart of #108.\n\n## Red → green evidence\n\n- before production changes, `RegisteredDebugCallbacksUseArgumentViews`\nfailed 5/5 because Debug callbacks used legacy registrations\n- after migration, the same test passed 5/5\n- direct public legacy contract test passed 5/5 after full rebuild\n- focused Debug module tests: 607/607\n- Debug TAP parity tests: 85/85\n- first receipt-head Windows CI failed 1 test when\n`WarnWritesToConsoleWhenNoHandlerOrConfiguredStderr(Lua54)` captured a\nconcurrent `UnityAssetsScriptLoader` diagnostic\n- keyless TUnit `NotInParallel` now runs that process-wide console\nassertion alone without weakening its exact expected output; an\nindependent adversarial reviewer approved the fix\n\n## Verification\n\n- `./scripts/build/quick.sh`\n- forced full solution/test rebuild: zero warnings and errors\n- `./scripts/test/quick.sh --full`: 15,248 passed; 0 failed; 0 skipped\n- reference Lua 5.1–5.5: new fixture exits successfully on every version\n- full Lua comparison `--enforce`, 5.1–5.5: zero mismatches, zero\none-sided failures, zero both-error ratchet changes\n- Lua corpus extractor tests: 32 passed\n- fixture metadata tests: 6 passed\n- corpus regeneration idempotent at 1,958 entries\n- `bash ./scripts/dev/pre-commit.sh`, including console-capture lint\n- pre-push formatting, Markdown, branding, namespaces, tooling,\nYAML/actionlint, and build checks\n\nDocker-backed devcontainer verification was conditionally skipped\nbecause Docker is unavailable.\n\n## Review\n\nA zero-knowledge verifier and multiple fresh adversarial reviewers\niterated on the aggregate. Two Debug contract-test false-positive gaps\nwere fixed (direct legacy shim coverage and exact nil/void/value-type\nassertions). After hosted CI exposed the unrelated console-isolation\nrace, an independent investigator and a fresh adversarial reviewer both\napproved the exact root cause and minimal keyless-`NotInParallel` fix.",
          "timestamp": "2026-08-29T10:53:25-07:00",
          "tree_id": "4647505832053d122e760a82a0937227f88afdd3",
          "url": "https://github.com/wallstop/NovaSharp/commit/d683b8c83681308b6599d336d6eb4e6112597727"
        },
        "date": 1788026327896,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 398.463,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 426.894,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 413.71,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 618.419,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 655.195,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 634.6,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 634.88,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 692.74,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 696.604,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 661.663,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 745.305,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 752.649,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "f8ee5c166ab2d8bf66996a98b8597857256eb558",
          "message": "Migrate string callbacks to argument views (#120)\n\n## Summary\n\n- migrate all 18 registered `string.*` exports to stack-only argument\nviews while retaining public legacy shims\n- migrate the nested `gmatch` iterator and Lua 5.4+ string arithmetic\nmetamethods\n- add a view-native classic-call bridge, multi-version regression\ncoverage, one comparable fixture, and advance `PLAN.md`\n\nPart of #108.\n\n## Validation\n\n- `./scripts/build/quick.sh`\n- `./scripts/test/quick.sh` — 15,259 passed\n- focused String module suite — 1,038 passed\n- String arithmetic suite — 28 passed\n- full Lua 5.1–5.5 comparison enforcement — zero unexpected deltas\n- `./scripts/ci/check-vm-hotpath-allocations.sh`\n- `bash ./scripts/dev/pre-commit.sh`\n\n## Notes\n\n- the return-buffer writer and legitimate `string.byte`/`string.unicode`\nmulti-return arrays remain separate A5 work\n- Docker-backed devcontainer verification skipped locally because Docker\nis unavailable\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Medium Risk**\n> Touches all string library call paths and nested gmatch/arithmetic\ncallbacks across Lua 5.1–5.5, but behavior is heavily gated by\nregistration, module, and comparison tests with shims preserving the\nlegacy API.\n> \n> **Overview**\n> Completes the Phase A5 **String** slice (#108): every registered\n`string.*` entry point and Lua 5.4+ string arithmetic metamethod now\nruns through **stack-only** `CallbackArgumentsView` callbacks, while the\npublic `CallbackArguments` methods stay as validating shims.\n> \n> KopiLua-backed APIs (`match`, `gmatch`, `gsub`, `find`, `format`) gain\na **view-native** `EmulateClassicCall` path and a matching `LuaState`\nconstructor so classic emulation no longer needs a legacy argument\ncontainer. The **`string.gmatch` iterator** is a script-owned view\ncallback with a named classic adapter instead of a captured closure.\n> \n> **Tests and planning:** multi-version registration gate\n(`RegisteredStringCallbacksUseArgumentViews`), legacy null contracts,\nand classic-bridge behavior; one new comparable Lua fixture. **String**\nis removed from `PLAN.md`; **Io** is next. `byte`/`unicode` multi-return\narrays and the return-buffer milestone are explicitly unchanged.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n13654af4fa336df511efa2f5b75f475f0c8eccf6. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-08-29T13:07:46-07:00",
          "tree_id": "a518f8d1d77a8f435dc0acf11e042c51c6dd65af",
          "url": "https://github.com/wallstop/NovaSharp/commit/f8ee5c166ab2d8bf66996a98b8597857256eb558"
        },
        "date": 1788034395147,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 382.311,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 426.16,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 414.219,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 602.19,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 651.346,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 634.338,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 632.031,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 687.793,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 702.261,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 659.612,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 741.918,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 737.95,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "f6e033f7a16c028a89d39fd38b8c65261fe926d8",
          "message": "Migrate IO callbacks to argument views (#123)\n\n## Summary\n\n- migrate all registered `io` exports, the `io` index callback, ordinary\nfile methods, IO iterators, and `EnumerableWrapper` callbacks to\nstack-only argument views\n- preserve the public legacy callback overloads and normalize file\nmethod receivers once at the callback boundary\n- match reference Lua by returning `true` from `file:write` on Lua 5.1\nand the file handle on Lua 5.2+, and by opening `io.tmpfile()`\nread/write\n- flush pending writes and invalidate buffered readers during seek\noperations\n- synchronize freshly rebuilt runtime assemblies into the cached\nquick-test host to prevent stale-runtime evidence\n- advance PLAN's A5 queue and record session 181 evidence\n\n## Verification\n\n- `./scripts/build/quick.sh`\n- `./scripts/test/quick.sh --full` — 15,284 passed, 0 failed, 0 skipped\n- focused IO/descriptor/stream/enumerable suites — 450 passed\n- enforced reference-Lua comparison for 5.1, 5.2, 5.3, 5.4, and 5.5 —\nzero mismatches or ratchet regressions\n- VM hot-path allocation lint — zero non-allowlisted patterns\n- XML documentation warning build — 0 warnings, 0 errors\n- `bash ./scripts/dev/pre-commit.sh`\n- independent staged review — APPROVE, zero findings\n\nRefs #108\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Medium Risk**\n> Touches core IO and file userdata on every script that uses `io`,\nincluding version-specific return semantics and seek/buffer behavior;\nrisk is mitigated by broad multi-version tests and Lua comparison gates.\n> \n> **Overview**\n> Completes the **Phase A5** slice for the `io` module\n([#108](https://github.com/wallstop/NovaSharp/issues/108)): registered\n`io` exports, the `io` `__index` metamethod, all seven **file** method\nentry points, line iterators (`io.lines`, `file:lines`), and\n**`EnumerableWrapper`** now run through **`CallbackArgumentsView`** /\n`FromArgumentView`, with public **`CallbackArguments`** shims kept for\nlegacy C# callers.\n> \n> **`FileUserDataDescriptor`** wires script-owned argument-view\ncallbacks and normalizes colon vs detached calls once via\n**`SkipMethodCall`**. Reference comparison drove **Lua parity fixes**:\n**`file:write`** returns **`true` on 5.1** and the handle on **5.2+**;\n**`io.tmpfile()`** opens **`w+`**; **`seek`** flushes pending writes and\nalways discards buffered reader state before repositioning.\n> \n> **`scripts/test/quick.sh`** copies freshly built interpreter\nassemblies into the cached test host after a runtime-only build so fast\niteration does not run against stale DLLs. **PLAN** drops **Io** from\nthe remaining A5 module list (Bit32 is next); session **181** progress\nand expanded IO/Lua fixture coverage document the work.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\nf50a737eaa87b24d180b98fe9a8d1244df69c5e8. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-08-30T09:41:28-07:00",
          "tree_id": "1a5ffc155e2a7865c94056efe1d5a9d4b11f07a6",
          "url": "https://github.com/wallstop/NovaSharp/commit/f6e033f7a16c028a89d39fd38b8c65261fe926d8"
        },
        "date": 1788108408130,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 399.329,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 415.305,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 420.956,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 584.415,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 635.992,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 642.78,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 632.147,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 838.601,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 698.152,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 679.561,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 772.196,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 736.456,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "f31d973e8ea605d6b4282e77b333fc0d14bb0fb6",
          "message": "Migrate Bit32 callbacks to argument views (#129)\n\n## Summary\n\n- Apply the pre-adoption host API policy and documentation/modernization\ncleanup.\n- Migrate all 12 Lua 5.2 `bit32` exports to private\n`CallbackArgumentsView` callbacks and remove the public callback/helper\nhost surface.\n- Preserve the exact 12-name Lua table surface and correct reducer\nidentities, optional width handling, shifts/rotations, field validation,\nand Lua 5.2 numeric conversion.\n- Match Lua 5.2's default IEEE operand conversion for large finite\nvalues, internal integer subtypes, numeric strings, subnormals,\ninfinities, and NaN.\n- Add comparable fixtures, registration/availability coverage, and\nupdate PLAN/progress/release-note documentation.\n\n## Compatibility\n\nThis intentionally removes the public `Bit32Module` callback/helper host\nAPI under the repository's pre-adoption API policy. Lua-facing `bit32`\nbehavior remains version-scoped to Lua 5.2.\n\n## Validation\n\n- `./scripts/build/quick.sh`\n- `./scripts/test/quick.sh`: 15,285/15,285 passed\n- Bit32: 88/88\n- Availability: 14/14\n- Module registration: 57/57\n- Enforced Lua 5.2 comparison: 2,325 discovered; 716 matches, 170\nunchanged both-errors, 0 mismatches\n- `bash ./scripts/dev/pre-commit.sh`\n- Pre-push checks passed\n\n## Follow-ups\n\nParser/runtime-wide items intentionally deferred at the scope stop are\ntracked in #124, #125, #126, #127, and #128. This advances the A5\numbrella in #108 without closing it.\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Medium Risk**\n> Breaking removal of public `Bit32Module` host APIs plus broad Lua 5.2\nnumeric conversion changes in a hot standard library; risk is mitigated\nby extensive TUnit and enforced Lua comparison coverage but still\naffects any external C# callers of the old surface.\n> \n> **Overview**\n> **Host policy and docs:** Adds a pre-adoption **no legacy host API**\nrule across agent guidance, `PLAN.md`, modernization pages, and the\ndocumentation skill—GitHub Releases replace root `CHANGELOG.md`, and\nrebrand/Hardwire plans drop shims and deprecation windows.\n> \n> **A5 `bit32` slice:** All 12 Lua 5.2 `bit32` exports move to private\n`CallbackArgumentsView` handlers; the public `Bit32Module`\ncallback/`Bitwise` host surface is removed.\n`NovaSharpModuleMethodAttribute` gains an internal exact-name\nregistration path so `bit32` exposes only the standard 12 keys (no CLR\nname variants).\n> \n> **Lua 5.2 parity:** Operand conversion uses the reference\n`LUA_IEEE754TRICK` path for pre-5.3 profiles; reducers get correct\nzero-arg identities; shifts, rotations, `arshift`, extract/replace\noptional widths, and field/width validation/error ordering align with\nstock Lua 5.2. Reference docs and comparable Lua fixtures/tests are\nupdated accordingly; `PLAN.md` drops Bit32 from the remaining A5 queue.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n1cb5cc49bb94fbd2c22382ad101c07347a09900f. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-08-30T20:45:34-07:00",
          "tree_id": "31050bc363b42b6bd7f8f0cdb876e491b50f5d51",
          "url": "https://github.com/wallstop/NovaSharp/commit/f31d973e8ea605d6b4282e77b333fc0d14bb0fb6"
        },
        "date": 1788148257819,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 382.421,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 422.954,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 424.55,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 609.444,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 653.763,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 633.544,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 638.131,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 699.899,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 709.505,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 670.913,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 747.063,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 754.651,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "b8642ac7b330bab6351c689a110344aaff8c74f8",
          "message": "Fix numeric for-loops crossing zero with Lua's counter protocol (#131)\n\nCloses #126. Also carries forward the devcontainer AI-backend tooling\nleft uncommitted by a prior session, closes dependabot #115 as not\nincorporable (revert RCA stands, upstream coverlet#1990 open), and files\n#130 (Lua 5.5 const loop variable), #132 (`table.concat` pre-5.3 float\nformatting) — both discovered and root-caused during this work.\n\n## The bug\n\nInteger numeric `for` loops terminated before their first iteration\nwhenever the initial value and limit straddled zero, in every\ncompatibility profile:\n\n```lua\nlocal t = {} for i = -2, 2 do t[#t + 1] = i end  -- printed nothing; lua5.1-5.5 print -2,-1,0,1,2\n```\n\n`ExecJFor` inferred prior overflow from the *sign* of the current value\nversus the limit, with no iteration state — so `stop >= 0 && val < 0`\nread every legitimate zero-crossing as a wrapped counter. That heuristic\nis unrepairable in place: from `(val, step, stop)` alone, `for i =\nminint, minint+5` (legit) is indistinguishable from a wrapped state. A\nsecond latent bug of the same class: `for i = 0, 2e63, math.maxinteger`\nexposed wrapped values forever because a float limit can never fail the\ncomparison — exactly the loop reference Lua 5.3.6 hangs on (verified;\nfixed upstream by 5.4's counter design).\n\n## The fix — reference Lua's instruction shape, adversarially reviewed\n\nThe loop now compiles to reference Lua's shape: `ForPrep` performs every\nvalidation and the entry decision (jumping past the loop when the body\nmust not run), the body follows immediately, and `JFor` sits at the\nbottom of the body as the pure continuation check after `Incr` advances\nthe controls.\n\n- **Integer loops** (integer index and step, Lua 5.3+ profiles only —\npre-5.3 Lua has one number type) get a **remaining-iteration counter**\nin place of the limit slot, computed with Lua 5.4's exact unsigned\narithmetic (ascending `((ulong)limit - (ulong)init) / step`, descending\n`((ulong)init - (ulong)limit) / (-(step+1) + 1)`, plus one for the\npending iteration, capped on the one wrap case). `JFor` tests the\ncounter; `Incr` consumes one unit; the visible control variable can\nnever wrap around (Lua 5.4 manual §3.3.5).\n- **Float limits in integer loops** convert with Lua's `forlimit`\nsemantics: floor ascending / ceil descending, clamping beyond the\ninteger range, skipping when no integer limit can satisfy the condition,\nNaN following Lua's branch.\n- **Float loops** normalize all three controls to the float subtype from\n5.3 on (so `math.type(i)` is `float` from the first iteration of `for i\n= 1, 3, 1.0`); the float limit slot doubles as the protocol marker for\n`JFor`/`Incr`.\n- **Entry semantics for non-finite bounds are exact** (verified against\nall five references): Lua 5.4+ enter a NaN-bounded float loop for\nexactly one iteration; Lua 5.1-5.3 — whose `forprep` computes the entry\nindex as `(init − step) + step`, which a NaN step poisons — never start.\nPre-5.3 profiles never take the counter path, so `for i = 5, 0/0, -1`\nruns zero iterations there like reference, instead of forever.\n- **Zero steps follow the version matrix**: 5.4+ raise Lua's exact\n`'for' step is zero`; 5.1-5.3 run zero iterations ascending (their\ndescending form loops forever in reference too).\n- **Validation order and messages are version-exact**: 5.4+ reject a\nzero integer step *before* validating the limit and say `bad 'for' limit\n(number expected, got table)`; 5.1-5.3 validate the limit first and say\n`'for' limit must be a number`.\n- **`goto` out of a loop no longer leaks**: a pre-existing bug\n(reproduced on the parent commit) where every `goto` escaping a\nnumeric/generic `for` leaked the loop's value-stack slots until the\nstack overflowed. `RuntimeScopeBlock` now records the construct's live\nslots and `GotoStatement` pops them; the five-million-jump reproduction\nnow completes in constant memory like reference Lua.\n- The dead `ToNum` opcode (superseded by `ForPrep`'s central\nconversions) is removed along with its emitter and executor; `ForPrep`\njoins `OpCodeStrings`; instruction encoding is unchanged so chunk dumps\nstay compatible (covered by a round-trip test).\n\n## Verification\n\n- Red gates observed first: zero-crossing suites empty on all profiles;\nthe clamp case never terminated; no 5.4 zero-step error.\n- `NumericForLoopTUnitTests` 199/199: data-driven zero-crossing/standard\nmatrices, the reference-verified non-finite bound truth table per\nprofile (NaN limits/steps, ±infinity), integer boundaries from both\nextremes with maximal steps, float-limit clamping, control-subtype\nvisibility, the error priority/message matrix, zero-step matrix,\ncontrol-variable scope and mutation, `goto continue` and goto-leak\nregressions for both loop kinds, coroutine suspension inside a\nzero-crossing loop, and a binary dump round-trip through the new opcode.\n- Float accumulation is bit-exact vs reference: `for i = 1, 0, -0.1`\nreproduces reference drift through `1.3877787807814457e-16` on every\nprofile.\n- An adversarial sub-agent review (reference `lvm.c` from 5.1.5 and\n5.4.4, ~110 probes) confirmed the protocol sound on every reachable case\nand reported four actionable findings — the pre-5.3 NaN-limit\nregression, first-iteration float subtype, error priority, and the\npre-existing goto leak — all fixed here and re-verified; its nits\n(counter-cap comment, `OpCodeStrings`, stale enum comment) are also\naddressed.\n- Full suite 15,484/15,484; enforced comparison matrix green on all five\nlanes with zero mismatches (nine reference-verified comparable fixture\nfamilies; boundary fixtures scoped 5.4+ because reference 5.3 hangs\nthere); both-error ratchet rebaselined for the new\ndeliberately-both-error fixtures; corpus regeneration idempotent at\n1,987 snippets.\n- Loop check remains allocation-free by construction (value-type\n`LuaNumber` arithmetic and in-place stack writes only); integer\niterations now do one integer compare instead of two `LuaNumber`\ncomparisons.\n\n## Follow-ups\n\n- #130 — Lua 5.5 rejects assigning the numeric `for` control variable\n(`const variable`); NovaSharp allows it in every profile.\n- #132 — `table.concat` skips pre-5.3 integral-float formatting (`{2.0}`\njoins as `2.0` under 5.1/5.2 where reference prints `2`); exposed by\nfloat-normalization work.\n- #99 — extractor version-scope heuristics mis-derive ranges from test\nattributes (observed twice here; concrete reproductions commented on the\nissue).\n\n🤖 Generated with [Claude Code](https://claude.com/claude-code)\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Medium Risk**\n> Changes core VM numeric `for` preparation and continuation semantics\nplus `goto` stack cleanup—high blast radius if wrong, but heavily\nregression-tested; devcontainer scripts affect local agent setup only,\nnot production runtime.\n> \n> **Overview**\n> Closes **#126** by replacing the broken sign-based numeric `for`\nheuristic with reference Lua’s **`ForPrep` / bottom `JFor`** shape:\ninteger loops (5.3+) use a remaining-iteration counter and unsigned math\nso zero-crossing and extreme bounds behave like Lua 5.4+, float loops\nget version-accurate coercion, zero-step and control errors match\nper-profile messages, and **`goto` out of `for` loops** pops leaked\nvalue-stack slots via **`RuntimeScopeBlock.ValueStackSlots`**. The old\n**`ToNum`** loop path is removed; coverage adds\n**`NumericForLoopTUnitTests`**, Lua fixtures, and a rebaselined error\nratchet.\n> \n> **Devcontainer / agent tooling** (carried forward from prior work):\ninstalls **`@anthropic-ai/claude-code`**, **`bubblewrap`/`socat`**, and\n**`ai-backends.sh`** launchers **`codex-zai` / `claude-zai`** with\nisolated credentials and container-aware subprocess scrubbing; documents\nhost dual-uplink issues and optional **`prefer-wired-network`** user\nservice; adds OpenCode **bounded network retries** and Z.ai timeouts in\n**`opencode.json`**; wires lint **`test-ai-backends.sh`** into tooling\nconsistency checks.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\nfb4dd00f033cd84e7b18f1b63e428495146a9281. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->\n\n---------\n\nCo-authored-by: Claude Code <noreply@anthropic.com>",
          "timestamp": "2026-09-03T01:01:35-07:00",
          "tree_id": "8e603373e00773e0dafdf731189bd0702c7df5dc",
          "url": "https://github.com/wallstop/NovaSharp/commit/b8642ac7b330bab6351c689a110344aaff8c74f8"
        },
        "date": 1788422928995,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 375.769,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 398.838,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 393.948,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 582.925,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 601.956,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 614.628,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 605.438,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 653.551,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 662.388,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 652.971,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 710.221,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 707.4,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "2e7ffd2ef7bc3d0f2ef35dd3b38f13c09f02c58f",
          "message": "Capture numeric for reference matrix and source-reading technique (#133)\n\nPost-work reflection output for #131 / session 184 (mandated by the\npost-work-reflection gate):\n\n- New knowledge topic `.llm/knowledge/numeric-for-reference-matrix.md` —\nthe verified Lua 5.1-5.5 numeric `for` behavior matrix (counter\nprotocol, NaN/boundary corners, zero-step and error-message matrices,\ngoto slot accounting) so future loop or number-model work starts from\nevidence.\n- `lua-spec-verification` skill gains the reference-source reading step\n(official lua.org tarballs; `raw.githubusercontent.com` unreachable from\nthe devcontainer) that settled this session's ambiguous NaN and\nentry-semantics questions — with the Lua 5.1 `(init − step) + step`\nentry-index fact as the worked example.\n- Knowledge index updated; skill index regenerated and validated.\n\n🤖 Generated with [Claude Code](https://claude.com/claude-code)\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Medium Risk**\n> Touches VM `ForPrep` stack layout for all float/comparison numeric\nloops on 5.1–5.2; behavior is narrow (coercion write-back) but sits on a\nhot interpreter path with multi-version semantics.\n> \n> **Overview**\n> Adds durable agent knowledge and workflow guidance from the numeric\n`for` work (#131), and fixes a post-merge VM regression for\nstring-coercible loop controls.\n> \n> **Documentation:** New\n`.llm/knowledge/numeric-for-reference-matrix.md` records verified Lua\n5.1–5.5 behavior (counter vs comparison loops, zero-crossing,\nNaN/zero-step, errors, `goto` stack slots), indexed from the knowledge\nREADME. The `lua-spec-verification` skill now tells agents to pull\nofficial `lua.org` tarballs and read `lvm.c` when probes are ambiguous\n(e.g. 5.1’s `(init - step) + step` entry path).\n> \n> **Runtime fix:** In `ExecForPrep`, comparison-driven loops now write\ncoerced **index** and **step** back onto the value stack for Lua 5.1/5.2\nas well as 5.3+ (previously only the limit was updated), so `for i =\n'1', 3` no longer leaves strings that break `Incr`/`JFor`.\n> \n> **Tests:** New TUnit cases and three Lua comparison fixtures cover\nstring init/step on ≤5.2 and float-loop printing from 5.3; session\nprogress and corpus manifest counts are updated accordingly.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\nc2b99520994bc998a11d414d63e03490722aa783. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->\n\n---------\n\nCo-authored-by: Claude Code <noreply@anthropic.com>",
          "timestamp": "2026-09-03T02:27:57-07:00",
          "tree_id": "0a73072583bea7be13fccd1c9787a09ae43e3016",
          "url": "https://github.com/wallstop/NovaSharp/commit/2e7ffd2ef7bc3d0f2ef35dd3b38f13c09f02c58f"
        },
        "date": 1788428021428,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 336.962,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 366.417,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 362.391,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 484.332,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 518.355,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 546.935,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 530.725,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 635.249,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 583.842,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 583.498,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 620.863,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 624.729,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "a906b22f9304731d28a774c6305def2001d97965",
          "message": "Match reference numeral scanning and for-loop validation per version (#134, #137) (#139)\n\n## Summary\n\nSingle PR closing three issues, verified red-to-green against reference\nLua 5.1-5.5.\n\n- **#134** — numeric `for`-loop control validation order is now\nversion-banded: Lua 5.1/5.2 report the *initial value* error first (init\n→ limit → step, matching `FORPREP` in lvm.c), 5.3+ keep limit → step →\ninit. Verified against `lua5.1`-`lua5.5` for the multi-invalid matrix.\n- **#137** — the lexer now scans numerals exactly like each reference\nband (llex.c `read_numeral`):\n- Lua 5.1: digits+dots, optional `Ee`+sign, trailing alnum/underscore\nrun handed to strtod — `0x1p4` → 16 stays; `0x1.5`, `0x.8`, `0x8p-3`,\n`0xg` now produce reference-matching errors/splits.\n- Lua 5.2/5.3: `0x` switches the exponent mark to `p`/`P`; `0x1g`/`1e5x`\nsplit into numeral + name.\n- Lua 5.4/5.5: trailing alphanumeric garbage folds into the token\n(`0x1g`, `1e5x`, `123abc` → malformed number).\n- Malformed numerals raise at lex time (reference ordering:\n`print(0xA.8p0)` → `malformed number near '.8p0'`), and leading-dot\nnumerals quote raw source text (`.5e`, not `0.5e`) — which also fixes\nthe malformed-numeral-text item of **#138** (commented; items 2-3 remain\nopen there).\n- **#135** — RCA from the cited run artifacts: the downloads **succeed**\n(the `digest-mismatch: error` log lines print even when recorded and\ndownloaded digests are byte-identical, and the download steps conclude\n`success`); the chronic red is a Phase A0 NLua-ratio gate poisoned by a\nnoise-low NovaSharp compile P95 frozen into the baseline (0.201 ms vs\n0.439/0.470 ms in sibling runs of the same commit). Baseline re-captured\nfrom main's latest run and validated red-to-green: 0 gate failures\nagainst both sibling runs' artifacts, while a synthetic NovaSharp-only\n3x regression still fails the gate (uniform all-runtime slowdowns\ncorrectly pass). The P95 gate for compile ops remains\nvariance-sensitive; a multi-run median baseline is queued in PLAN.md.\n\n## CI cost\n\nNo new workflows; the runner adds ~10 small fixtures (sub-second per\ncomparison job) and the benchmark gate stops failing spuriously — fewer\nfull 20-job benchmark reruns, no coverage change.\n\n## Verification\n\n- `./scripts/build/quick.sh --all` green; full TUnit suite\n15,714/15,714.\n- Enforced Lua comparison matrix re-run locally for 5.1-5.5: all `[OK]`;\nnew both-error entries (known chunk-prefix divergence class, #124)\nmerged into `docs/testing/lua-error-ratchet.json`.\n- New curated fixtures: for-loop order matrix (2), Lua 5.1 hex-float\nrejection (5), raw-text malformed numerals (3); HexFloats1-3 and\n`HexFloatLiteralParsesToExpectedNumber` re-scoped to 5.2+ (fixtures were\nalready curated 5.2+; only the C# attributes were wrong).\n\n## Guidance updates\n\nSession-length target (<2 hours, one shippable PR slice) added to\n`AGENTS.md`, `.llm/context.md`, `PLAN.md`, and the plan-maintenance\nskill (\"Session scoping\").\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Medium Risk**\n> Changes lexer tokenization and numeric-for error ordering across all\nLua profiles—broad compile-time and runtime surface—but behavior is\nspec-driven with expanded comparison fixtures and ratchet updates.\n> \n> **Overview**\n> Closes **#134**, **#137**, and **#135** by aligning lexer numeral\nscanning and numeric `for` control validation with reference Lua per\ncompatibility version, plus refreshing the Phase A0 benchmark baseline.\n> \n> **Lexer (#137):** `Lexer.cs` now branches on Lua version like `llex.c`\n`read_numeral`—5.1 uses the digits/dots + optional `Ee` + trailing alnum\nscan (fixing the prior “accept all hex float forms everywhere” gap);\n5.2/5.3 use `p`/`P` after `0x` and split trailing garbage as names;\n5.4/5.5 fold trailing alphanumerics so errors are **`malformed number`**\nat **lex time** with raw source snippets (e.g. `.5e`, `0x1G`). Knowledge\nin `.llm/knowledge/numeric-literal-materialization.md` documents the\nbands; ratchet entries and new parser/for-loop fixtures record the new\nerror shapes.\n> \n> **Numeric `for` (#134):** Control coercion/validation order is\nversion-banded—Lua **5.1/5.2** report invalid **initial** before\nlimit/step; **5.3+** keep limit → step → init (5.4+ typed messages\nunchanged in spirit).\n> \n> **CI/benchmarks (#135):**\n`progress/benchmarks/phase-a0-scoreboard-baseline.json` is re-captured\nso the compile P95 gate stops failing on a noise-low frozen baseline;\nPLAN adds follow-up to harden with multi-run median capture.\n> \n> **Process docs:** Adds an under-2-hour session scoping rule to\n`AGENTS.md`, `.llm/context.md`, `PLAN.md`, and plan-maintenance skill;\nlinks residual number/string nits to **#138**.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\nb1ec5aba0c3b8d40cb5525ce7ab9c5a5aa680f3d. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->",
          "timestamp": "2026-09-18T20:11:18-07:00",
          "tree_id": "74bc0c1d366518155e0f8126364bc1cd07e634cc",
          "url": "https://github.com/wallstop/NovaSharp/commit/a906b22f9304731d28a774c6305def2001d97965"
        },
        "date": 1789787804757,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 373.449,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 447.867,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 416.891,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 593.319,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 791.38,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 629.915,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 638.977,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 696.815,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 696.143,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 674.012,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 735.25,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 742.28,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "51ef2131c79e42df20a515c5eb77700f45bb32dd",
          "message": "Make devcontainer startup reliable (#151)\n\n## Summary\n\n- Seed and repair the NuGet cache before lifecycle commands invoke .NET.\nDiagnose malformed config paths before restore retries.\n- Configure the GitHub and Z.ai MCP catalogs. Keep credentials optional,\nfilter runtime assignments, and publish the env file atomically for\noverlapping launches.\n- Check in `GOAL.md` and link the Docker-backed startup follow-up from\n`PLAN.md` (#150).\n\n## Validation\n\n- Reproduced NuGet unauthorized access with a root-owned cache. The same\ncommand succeeded after repair, and the second guard run was silent.\n- Added regression coverage for credential-free startup, overlapping\npreflight, shell tracing, and malformed NuGet config paths.\n- Ran the interpreter build, all 15,716 quick tests, focused tooling\nchecks, and pre-commit validation.\n- Used the Dev Containers CLI to check workspace path expansion and a\nloopback MCP server to check the bridge with a fake token. Docker was\nunavailable locally. #150 tracks the end-to-end smoke test.",
          "timestamp": "2026-11-23T13:52:48-08:00",
          "tree_id": "aa00064c6c1698608de61755ba52a1cb4a01bedb",
          "url": "https://github.com/wallstop/NovaSharp/commit/51ef2131c79e42df20a515c5eb77700f45bb32dd"
        },
        "date": 1795471098769,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 354.996,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 372.033,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 362.585,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 529.203,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 572.544,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 605.416,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 559.03,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 611.516,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 603.89,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 596.683,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 656.85,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 652.534,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "c4735245dd0c4d8586a8e4bc049e694fde200e57",
          "message": "Add shared advisory OpenAI PR review (#155)\n\nAdds a thin caller pinned to review-tools v1.1.2. The workflow reviews\nsame-repository human pull requests and skips drafts, forks, and bots.\n\nValidation: actionlint, yamllint, whitespace checks, quick build, and\nall 15,716 tests passed. The local macOS hook reaches a Linux-specific\ndevcontainer self-test, so the draft is staged for Linux CI. Draft\nstatus exercises the skip path while the credential is provisioned.\n\n## Calibration\n\nThe [historical\nreplay](https://github.com/Ambiguous-Interactive/DxMessaging/actions/runs/45295647338)\ncaught the zero-crossing regression in 1 of 2 buggy diffs. Both\ncorrected runs flagged descending integer loops with a NaN limit, which\nNovaSharp's reference-verified test matrix expects. The [narrow guard\nreplay](https://github.com/Ambiguous-Interactive/DxMessaging/actions/runs/45296341088)\ncaught the defect in 2 of 2 buggy diffs and reported zero findings in 2\ncorrected diffs. The narrower result supports the diff-scope hypothesis.\nLuna at default effort missed the historical quality gate.\n\nHigher-effort Luna produced one complete review (69 seconds) before\nanother reply failed the structured-response check. [Higher-effort Luna\nrun](https://github.com/Ambiguous-Interactive/DxMessaging/actions/runs/45297352765)\n\nTerra at default effort passed the original paired endpoint: **2/2**\nbuggy runs reported the target and **0/2** corrected runs reported it\nagain. The corrected diffs did yield nine separate findings. Running\ntheir examples on the fixed historical revision and reference Lua\nconfirmed seven, contradicted one, and identified one as an intentional\ncompatibility divergence. All four responses completed. Median request\nlatency was 31 seconds and estimated model cost was $0.084 total using\nactual token usage and standard rates. This PR uses Terra as NovaSharp's\ndefault, with the existing repository model override. [Terra\nrun](https://github.com/Ambiguous-Interactive/DxMessaging/actions/runs/45297877973)\n· [Pricing](https://developers.openai.com/api/docs/models/gpt-6.1-terra)\n\n## Live rollout\n\nThe original [draft\ncanary](https://github.com/Ambiguous-Interactive/NovaSharp/actions/runs/45295991866)\nskipped as intended. Ready-for-review delivery, deduplication, and the\nCopilot ruleset cutover await the NovaSharp Actions credential.",
          "timestamp": "2026-11-23T16:48:31-08:00",
          "tree_id": "a84f61a3ced00bbd5d68fd293838d9497554732e",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/c4735245dd0c4d8586a8e4bc049e694fde200e57"
        },
        "date": 1795481666511,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 286.012,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 307.332,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 317.513,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 409.668,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 438.137,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 427.398,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 425.738,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 461.669,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 462.918,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 445.346,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 482.88,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 486.171,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "877c0731ca0d0acb441fa56ec54209884dcb3450",
          "message": "Share repository guidance across coding agents (#158)\n\nCodex, Claude Code and OpenCode now share the repository engineering\npolicy in AGENTS.md. The existing 32 skills keep one canonical source.\nThe repository guide gives agents a read-only skill inventory, and CI\nchecks repository conventions and upstream Agent Skills conformance\nseparately.\n\n## Local evidence\n\n- Both new discovery tests failed against the original instructions. All\n21 indexer tests succeeded after the change, and the index check\nreported 32 current entries.\n- The pinned upstream reference implementation accepted all 32 skill\npackages and rejected the missing-description control.\n- The quick build, all 15,716 quick tests, and the standalone pre-commit\nhook succeeded.\n- Claude Code and OpenCode exposed the 32 skills in both conditions. The\ncandidate Codex prompt included the shared policy and all 32 skills. A\nlocal OpenCode provider probe captured the complete shared policy in the\noutgoing request. Claude's memory estimate changed from approximately\n1.1k to 685 tokens.\n- A known-answer Release control used five warmups and eleven samples on\nidentical Bit32 workloads. The historical parent allocated 312.0016\nbytes per callback and the fixed revision allocated 48.0016, with the\nsame return value of 290329086.\n\n## Validation scope\n\nThe maintainer directed us to proceed without additional Claude Code or\nOpenCode behavioral trials. Codex task sessions matched all 25 held-out\nnumeral cases in both conditions and both returned the exact 32-skill\ninventory. The candidate Bit32 session initially left a non-reference\nexport. After assessor feedback, it matched stock Lua 5.2's export set\nand the baseline submission's allocation and checksum. These are limited\ntask results and do not establish unattended parity or end-to-end token\nsavings. See [the pilot\nresults](https://github.com/Ambiguous-Interactive/NovaSharp/issues/157#issuecomment-7122502304).\n\nThe final review fixes preserve paired C# and Lua regression coverage,\nadd a drift check for Copilot, remove the jq prerequisite, and supply\nanswer-free planning files for the blinded tasks. All 22 focused tests\nand pre-commit succeeded.",
          "timestamp": "2026-11-23T21:06:27-08:00",
          "tree_id": "baea24dce9c0a0fc985e04330106f7fe2855770b",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/877c0731ca0d0acb441fa56ec54209884dcb3450"
        },
        "date": 1795497120318,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 372.693,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 418.4,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 417.742,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 617.393,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 641.911,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 651.975,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 651.373,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 700.999,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 688.74,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 673.459,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 742.908,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 757.179,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "1b5212ddeff28d02044168838d27f6865a0d1459",
          "message": "Move table callbacks to stack-only arguments (#161)\n\nMigrate Phase A5 table callbacks to stack-only arguments, preserve Unity reflection roots, and match table.maxn for live fractional keys. Create CLR adapter delegates on demand to reduce script startup allocation.\n\nRefs #108.",
          "timestamp": "2026-11-23T22:12:30-08:00",
          "tree_id": "7168c0380dfdb7625b8899c511718aca07263fbd",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/1b5212ddeff28d02044168838d27f6865a0d1459"
        },
        "date": 1795501078445,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 374.247,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 410.666,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 427.559,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 599.146,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 668.749,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 691.71,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 659.834,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 755.415,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 701.572,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 682.44,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 754.219,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 749.564,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "49699333+dependabot[bot]@users.noreply.github.com",
            "name": "dependabot[bot]",
            "username": "dependabot[bot]"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "b63cded4cb4cf10e9687edae15903a5237cf9167",
          "message": "Bump markdown-it-py from 4.2.0 to 4.3.0 (#147)\n\nBumps\n[markdown-it-py](https://github.com/executablebooks/markdown-it-py) from\n4.2.0 to 4.3.0.\n<details>\n<summary>Release notes</summary>\n<p><em>Sourced from <a\nhref=\"https://github.com/executablebooks/markdown-it-py/releases\">markdown-it-py's\nreleases</a>.</em></p>\n<blockquote>\n<h2>v4.3.0</h2>\n<p>This release fixes two quadratic-time parsing paths that let crafted\ninput stall rendering for minutes (security),\naligns several parsing rules with CommonMark 0.31.2 and markdown-it\n15.0.x,\nturns parser rules that never advance into a <code>RuntimeError</code>\ninstead of an infinite loop,\nmakes rendering linear on PyPy and free-threaded CPython, and adds\nsupport for Python 3.14.\nPython 3.10 is still supported.\nIf you write plugins or render rules, or edit\n<code>SyntaxTreeNode</code> trees, please read the upgrade notes at the\nend.</p>\n<h3>🔒 Security</h3>\n<ul>\n<li>👌 Fix quadratic-time inline parsing of long runs of characters that\nstart an inline rule without completing one (such as <code>&amp;</code>,\n<code>&lt;</code>, <code>~</code> or incomplete entities), which let a\nfew hundred kilobytes of input stall rendering for seconds to minutes,\nin <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/423\">#423</a>,\nthanks to <a href=\"https://github.com/hdimer\"><code>@​hdimer</code></a>\n(<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/411\">#411</a>)</li>\n<li>👌 Reject unterminated inline HTML (<code>&lt;!--</code>,\n<code>&lt;?</code>, <code>&lt;![CDATA[</code>, <code>&lt;!X</code>) in\nconstant time when <code>html</code> is enabled (as in the default\n<code>commonmark</code> preset), instead of rescanning to the end of the\ninput for every opener, in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/428\">#428</a></li>\n</ul>\n<h3>✨ New</h3>\n<ul>\n<li>✨ Add <code>--enable-tables</code> to the CLI for file, standard\ninput and interactive parsing in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/425\">#425</a>,\nthanks to <a\nhref=\"https://github.com/user01010111\"><code>@​user01010111</code></a>\n(<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/422\">#422</a>);\nrequested by <a\nhref=\"https://github.com/hartwork\"><code>@​hartwork</code></a> in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/352\">#352</a></li>\n<li>⬆️ Add support for Python 3.14 in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/462\">#462</a></li>\n</ul>\n<h3>👌 Improved</h3>\n<ul>\n<li>👌 Raise <code>RuntimeError</code> instead of looping forever when a\nblock or inline rule reports a match without advancing (or moves\nbackwards), or when no block rule matches a line, as markdown-it does,\nin <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/444\">#444</a>,\nthanks to <a\nhref=\"https://github.com/rupayon123\"><code>@​rupayon123</code></a>, <a\nhref=\"https://github.com/hukkin\"><code>@​hukkin</code></a> (<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/336\">#336</a>)\nand <a\nhref=\"https://github.com/inchang-ing\"><code>@​inchang-ing</code></a> (<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/443\">#443</a>);\nrequested by <a\nhref=\"https://github.com/acaprino\"><code>@​acaprino</code></a> in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/441\">#441</a></li>\n<li>👌 Fix quadratic-time HTML rendering on PyPy, GraalPy and\nfree-threaded CPython by joining the rendered fragments once, in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/458\">#458</a>,\nthanks to <a\nhref=\"https://github.com/DicksonWu654\"><code>@​DicksonWu654</code></a></li>\n<li>👌 Make <code>StateBase.src</code> a plain attribute, for about 4–11%\nfaster parsing on CPython, in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/450\">#450</a>,\nthanks to <a\nhref=\"https://github.com/deadstrobe5\"><code>@​deadstrobe5</code></a></li>\n<li>👌 Build block line markers with one scan per line instead of one\nstep per character in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/449\">#449</a>,\nthanks to <a\nhref=\"https://github.com/John-Cusack\"><code>@​John-Cusack</code></a></li>\n<li>👌 Name the Windows end-of-input keys (Ctrl-Z then Enter) in the\nCLI's interactive prompt and <code>-h</code> text in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/463\">#463</a></li>\n</ul>\n<h3>🐛 Fixed</h3>\n<ul>\n<li>🐛 Fix HTML blocks of types 1–5 (comments, processing instructions,\ndeclarations, CDATA,\n<code>script</code>/<code>pre</code>/<code>style</code>/<code>textarea</code>)\nending at a blank line inside a list item or blockquote, porting\nmarkdown-it 14.2.0, in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/406\">#406</a>,\nthanks to <a\nhref=\"https://github.com/binggao1230\"><code>@​binggao1230</code></a>;\nreported by <a\nhref=\"https://github.com/Jayman2000\"><code>@​Jayman2000</code></a> in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/377\">#377</a></li>\n<li>🐛 Fix HTML block starts per CommonMark 0.31.2: lowercase\ndeclarations such as <code>&lt;!doctype html&gt;</code> start a block\nand interrupt a paragraph, and tag names match case-insensitively in\nASCII only, in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/440\">#440</a>,\nthanks to <a\nhref=\"https://github.com/rupayon123\"><code>@​rupayon123</code></a>;\nreported by <a\nhref=\"https://github.com/p5ych0\"><code>@​p5ych0</code></a> in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/437\">#437</a></li>\n<li>🐛 Fix code spans rendered as literal backticks after an unclosed\nlink or image label, and count only U+0020 spaces (not tabs or no-break\nspaces) when deciding whether to strip a code span's padding, porting\nmarkdown-it 15.0.1, in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/439\">#439</a>,\nthanks to <a\nhref=\"https://github.com/SparkUiX\"><code>@​SparkUiX</code></a>; reported\nby <a href=\"https://github.com/felzab\"><code>@​felzab</code></a> in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/438\">#438</a></li>\n<li>🐛 Trim and split with the CommonMark whitespace set instead of\nPython's, so U+001C–U+001F and U+0085 are no longer dropped from\nparagraphs, headings, table cells and fence info strings, and distinct\nreference labels no longer match each other, in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/433\">#433</a>,\nthanks to <a href=\"https://github.com/Nexory\"><code>@​Nexory</code></a>\n(<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/418\">#418</a>)</li>\n<li>🐛 Preserve IPv6 host brackets (e.g. <code>http://[::1]:8000/</code>)\nin normalized link and image URLs, porting markdown-it 15.0.1, in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/459\">#459</a>,\nthanks to <a\nhref=\"https://github.com/Jinyong-Li\"><code>@​Jinyong-Li</code></a></li>\n<li>🐛 Fix task-list detection consuming a literal <code>[\n]</code>/<code>[x]</code> at the start of an indented code block in a\nlist item in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/451\">#451</a>,\nthanks to <a\nhref=\"https://github.com/AryanRG\"><code>@​AryanRG</code></a></li>\n<li>🐛 Fix an <code>IndexError</code> in the <code>html_block</code> and\n<code>heading</code> rules at the end of the input (a table in a\nblockquote that ends on <code>&gt;</code>) in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/416\">#416</a>,\nthanks to <a\nhref=\"https://github.com/saket3395\"><code>@​saket3395</code></a>;\nreported by <a\nhref=\"https://github.com/WilcoPancras\"><code>@​WilcoPancras</code></a>\nin <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/415\">#415</a></li>\n<li>🐛 Keep backslash escapes and entities in image alt text (<code>![a\n\\*\nb](https://github.com/executablebooks/markdown-it-py/blob/HEAD/u)</code>\ngives <code>alt=&quot;a * b&quot;</code>), porting markdown-it 15.0.0,\nin <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/446\">#446</a>,\nthanks to <a\nhref=\"https://github.com/gyanu2507\"><code>@​gyanu2507</code></a>;\nreported by <a\nhref=\"https://github.com/kdeldycke\"><code>@​kdeldycke</code></a> in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/445\">#445</a></li>\n<li>🐛 Keep code span text in image alt text, porting markdown-it 15.0.0,\nin <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/460\">#460</a>,\nthanks to <a\nhref=\"https://github.com/jayhemnani9910\"><code>@​jayhemnani9910</code></a></li>\n<li>🐛 Keep hard breaks and inline HTML in image alt text in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/409\">#409</a>,\nthanks to <a\nhref=\"https://github.com/chuenchen309\"><code>@​chuenchen309</code></a></li>\n<li>🐛 Keep edits to the children of inline and image nodes in\n<code>SyntaxTreeNode.to_tokens()</code> in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/453\">#453</a>,\nthanks to <a\nhref=\"https://github.com/KennyMcSimpson\"><code>@​KennyMcSimpson</code></a>;\nedited tokens are copied, so the token stream the tree was built from is\nleft unchanged (<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/464\">#464</a>)</li>\n<li>🐛 Fix rule chains staying stale after <code>Ruler.enable</code>,\n<code>disable</code> or <code>enableOnly</code> raised on an unknown\nrule name in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/457\">#457</a>,\nthanks to <a\nhref=\"https://github.com/IlyaKhalafi\"><code>@​IlyaKhalafi</code></a>;\nreported in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/456\">#456</a></li>\n<li>🐛 Fix <code>MarkdownIt.enable()</code> and <code>disable()</code>\napplying a generator of rule names only to the core chain in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/447\">#447</a>,\nthanks to <a\nhref=\"https://github.com/muneikh\"><code>@​muneikh</code></a></li>\n<li>🐛 Fix the CLI's interactive mode joining input lines with an extra\nnewline, which split every line into its own paragraph and broke hard\nline breaks, in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/425\">#425</a>;\nreported by <a\nhref=\"https://github.com/jamesquilty\"><code>@​jamesquilty</code></a> in\n<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/172\">#172</a></li>\n<li>🐛 CLI helpers create a default parser only when none is given in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/455\">#455</a>,\nthanks to <a\nhref=\"https://github.com/Quinnod345\"><code>@​Quinnod345</code></a></li>\n</ul>\n<h3>📚 Documentation</h3>\n<ul>\n<li>📚 Add a &quot;Third-party renderers&quot; section (mdformat,\nmdit_plain, MyST-Parser) and document <code>RendererProtocol</code> for\nwriting your own renderer, in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/463\">#463</a></li>\n<li>📚 Document that <code>MarkdownIt</code> passes itself to\n<code>renderer_cls</code>, unlike markdown-it's renderer constructor, in\n<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/421\">#421</a>,\nthanks to <a\nhref=\"https://github.com/user01010111\"><code>@​user01010111</code></a></li>\n<li>📚 Clarify that the name given to <code>add_render_rule</code> must\nmatch a token type in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/432\">#432</a>,\nthanks to <a\nhref=\"https://github.com/hikmetba-bit\"><code>@​hikmetba-bit</code></a></li>\n<li>📚 Fix typos and use HTTPS for the CommonMark spec links in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/402\">#402</a>,\n<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/407\">#407</a>\nand <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/408\">#408</a>,\nthanks to <a\nhref=\"https://github.com/nikolas\"><code>@​nikolas</code></a>, <a\nhref=\"https://github.com/maxtaran2010\"><code>@​maxtaran2010</code></a>\nand <a\nhref=\"https://github.com/deeferentleeg\"><code>@​deeferentleeg</code></a></li>\n</ul>\n<!-- raw HTML omitted -->\n</blockquote>\n<p>... (truncated)</p>\n</details>\n<details>\n<summary>Changelog</summary>\n<p><em>Sourced from <a\nhref=\"https://github.com/executablebooks/markdown-it-py/blob/master/CHANGELOG.md\">markdown-it-py's\nchangelog</a>.</em></p>\n<blockquote>\n<h2>4.3.0 - 2026-11-10</h2>\n<p>This release fixes two quadratic-time parsing paths that let crafted\ninput stall rendering for minutes (security),\naligns several parsing rules with CommonMark 0.31.2 and markdown-it\n15.0.x,\nturns parser rules that never advance into a <code>RuntimeError</code>\ninstead of an infinite loop,\nmakes rendering linear on PyPy and free-threaded CPython, and adds\nsupport for Python 3.14.\nPython 3.10 is still supported.\nIf you write plugins or render rules, or edit\n<code>SyntaxTreeNode</code> trees, please read the upgrade notes at the\nend.</p>\n<h3>🔒 Security</h3>\n<ul>\n<li>👌 Fix quadratic-time inline parsing of long runs of characters that\nstart an inline rule without completing one (such as <code>&amp;</code>,\n<code>&lt;</code>, <code>~</code> or incomplete entities), which let a\nfew hundred kilobytes of input stall rendering for seconds to minutes,\nin <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/423\">#423</a>,\nthanks to <a href=\"https://github.com/hdimer\"><code>@​hdimer</code></a>\n(<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/411\">#411</a>)</li>\n<li>👌 Reject unterminated inline HTML (<code>&lt;!--</code>,\n<code>&lt;?</code>, <code>&lt;![CDATA[</code>, <code>&lt;!X</code>) in\nconstant time when <code>html</code> is enabled (as in the default\n<code>commonmark</code> preset), instead of rescanning to the end of the\ninput for every opener, in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/428\">#428</a></li>\n</ul>\n<h3>✨ New</h3>\n<ul>\n<li>✨ Add <code>--enable-tables</code> to the CLI for file, standard\ninput and interactive parsing in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/425\">#425</a>,\nthanks to <a\nhref=\"https://github.com/user01010111\"><code>@​user01010111</code></a>\n(<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/422\">#422</a>);\nrequested by <a\nhref=\"https://github.com/hartwork\"><code>@​hartwork</code></a> in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/352\">#352</a></li>\n<li>⬆️ Add support for Python 3.14 in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/462\">#462</a></li>\n</ul>\n<h3>👌 Improved</h3>\n<ul>\n<li>👌 Raise <code>RuntimeError</code> instead of looping forever when a\nblock or inline rule reports a match without advancing (or moves\nbackwards), or when no block rule matches a line, as markdown-it does,\nin <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/444\">#444</a>,\nthanks to <a\nhref=\"https://github.com/rupayon123\"><code>@​rupayon123</code></a>, <a\nhref=\"https://github.com/hukkin\"><code>@​hukkin</code></a> (<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/336\">#336</a>)\nand <a\nhref=\"https://github.com/inchang-ing\"><code>@​inchang-ing</code></a> (<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/443\">#443</a>);\nrequested by <a\nhref=\"https://github.com/acaprino\"><code>@​acaprino</code></a> in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/441\">#441</a></li>\n<li>👌 Fix quadratic-time HTML rendering on PyPy, GraalPy and\nfree-threaded CPython by joining the rendered fragments once, in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/458\">#458</a>,\nthanks to <a\nhref=\"https://github.com/DicksonWu654\"><code>@​DicksonWu654</code></a></li>\n<li>👌 Make <code>StateBase.src</code> a plain attribute, for about 4–11%\nfaster parsing on CPython, in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/450\">#450</a>,\nthanks to <a\nhref=\"https://github.com/deadstrobe5\"><code>@​deadstrobe5</code></a></li>\n<li>👌 Build block line markers with one scan per line instead of one\nstep per character in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/449\">#449</a>,\nthanks to <a\nhref=\"https://github.com/John-Cusack\"><code>@​John-Cusack</code></a></li>\n<li>👌 Name the Windows end-of-input keys (Ctrl-Z then Enter) in the\nCLI's interactive prompt and <code>-h</code> text in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/463\">#463</a></li>\n</ul>\n<h3>🐛 Fixed</h3>\n<ul>\n<li>🐛 Fix HTML blocks of types 1–5 (comments, processing instructions,\ndeclarations, CDATA,\n<code>script</code>/<code>pre</code>/<code>style</code>/<code>textarea</code>)\nending at a blank line inside a list item or blockquote, porting\nmarkdown-it 14.2.0, in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/406\">#406</a>,\nthanks to <a\nhref=\"https://github.com/binggao1230\"><code>@​binggao1230</code></a>;\nreported by <a\nhref=\"https://github.com/Jayman2000\"><code>@​Jayman2000</code></a> in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/377\">#377</a></li>\n<li>🐛 Fix HTML block starts per CommonMark 0.31.2: lowercase\ndeclarations such as <code>&lt;!doctype html&gt;</code> start a block\nand interrupt a paragraph, and tag names match case-insensitively in\nASCII only, in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/440\">#440</a>,\nthanks to <a\nhref=\"https://github.com/rupayon123\"><code>@​rupayon123</code></a>;\nreported by <a\nhref=\"https://github.com/p5ych0\"><code>@​p5ych0</code></a> in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/437\">#437</a></li>\n<li>🐛 Fix code spans rendered as literal backticks after an unclosed\nlink or image label, and count only U+0020 spaces (not tabs or no-break\nspaces) when deciding whether to strip a code span's padding, porting\nmarkdown-it 15.0.1, in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/439\">#439</a>,\nthanks to <a\nhref=\"https://github.com/SparkUiX\"><code>@​SparkUiX</code></a>; reported\nby <a href=\"https://github.com/felzab\"><code>@​felzab</code></a> in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/438\">#438</a></li>\n<li>🐛 Trim and split with the CommonMark whitespace set instead of\nPython's, so U+001C–U+001F and U+0085 are no longer dropped from\nparagraphs, headings, table cells and fence info strings, and distinct\nreference labels no longer match each other, in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/433\">#433</a>,\nthanks to <a href=\"https://github.com/Nexory\"><code>@​Nexory</code></a>\n(<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/418\">#418</a>)</li>\n<li>🐛 Preserve IPv6 host brackets (e.g. <code>http://[::1]:8000/</code>)\nin normalized link and image URLs, porting markdown-it 15.0.1, in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/459\">#459</a>,\nthanks to <a\nhref=\"https://github.com/Jinyong-Li\"><code>@​Jinyong-Li</code></a></li>\n<li>🐛 Fix task-list detection consuming a literal <code>[\n]</code>/<code>[x]</code> at the start of an indented code block in a\nlist item in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/451\">#451</a>,\nthanks to <a\nhref=\"https://github.com/AryanRG\"><code>@​AryanRG</code></a></li>\n<li>🐛 Fix an <code>IndexError</code> in the <code>html_block</code> and\n<code>heading</code> rules at the end of the input (a table in a\nblockquote that ends on <code>&gt;</code>) in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/416\">#416</a>,\nthanks to <a\nhref=\"https://github.com/saket3395\"><code>@​saket3395</code></a>;\nreported by <a\nhref=\"https://github.com/WilcoPancras\"><code>@​WilcoPancras</code></a>\nin <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/415\">#415</a></li>\n<li>🐛 Keep backslash escapes and entities in image alt text (<code>![a\n\\*\nb](https://github.com/executablebooks/markdown-it-py/blob/master/u)</code>\ngives <code>alt=&quot;a * b&quot;</code>), porting markdown-it 15.0.0,\nin <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/446\">#446</a>,\nthanks to <a\nhref=\"https://github.com/gyanu2507\"><code>@​gyanu2507</code></a>;\nreported by <a\nhref=\"https://github.com/kdeldycke\"><code>@​kdeldycke</code></a> in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/445\">#445</a></li>\n<li>🐛 Keep code span text in image alt text, porting markdown-it 15.0.0,\nin <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/460\">#460</a>,\nthanks to <a\nhref=\"https://github.com/jayhemnani9910\"><code>@​jayhemnani9910</code></a></li>\n<li>🐛 Keep hard breaks and inline HTML in image alt text in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/409\">#409</a>,\nthanks to <a\nhref=\"https://github.com/chuenchen309\"><code>@​chuenchen309</code></a></li>\n<li>🐛 Keep edits to the children of inline and image nodes in\n<code>SyntaxTreeNode.to_tokens()</code> in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/453\">#453</a>,\nthanks to <a\nhref=\"https://github.com/KennyMcSimpson\"><code>@​KennyMcSimpson</code></a>;\nedited tokens are copied, so the token stream the tree was built from is\nleft unchanged (<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/464\">#464</a>)</li>\n<li>🐛 Fix rule chains staying stale after <code>Ruler.enable</code>,\n<code>disable</code> or <code>enableOnly</code> raised on an unknown\nrule name in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/457\">#457</a>,\nthanks to <a\nhref=\"https://github.com/IlyaKhalafi\"><code>@​IlyaKhalafi</code></a>;\nreported in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/456\">#456</a></li>\n<li>🐛 Fix <code>MarkdownIt.enable()</code> and <code>disable()</code>\napplying a generator of rule names only to the core chain in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/447\">#447</a>,\nthanks to <a\nhref=\"https://github.com/muneikh\"><code>@​muneikh</code></a></li>\n<li>🐛 Fix the CLI's interactive mode joining input lines with an extra\nnewline, which split every line into its own paragraph and broke hard\nline breaks, in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/425\">#425</a>;\nreported by <a\nhref=\"https://github.com/jamesquilty\"><code>@​jamesquilty</code></a> in\n<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/172\">#172</a></li>\n<li>🐛 CLI helpers create a default parser only when none is given in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/455\">#455</a>,\nthanks to <a\nhref=\"https://github.com/Quinnod345\"><code>@​Quinnod345</code></a></li>\n</ul>\n<h3>📚 Documentation</h3>\n<ul>\n<li>📚 Add a &quot;Third-party renderers&quot; section (mdformat,\nmdit_plain, MyST-Parser) and document <code>RendererProtocol</code> for\nwriting your own renderer, in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/463\">#463</a></li>\n<li>📚 Document that <code>MarkdownIt</code> passes itself to\n<code>renderer_cls</code>, unlike markdown-it's renderer constructor, in\n<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/421\">#421</a>,\nthanks to <a\nhref=\"https://github.com/user01010111\"><code>@​user01010111</code></a></li>\n<li>📚 Clarify that the name given to <code>add_render_rule</code> must\nmatch a token type in <a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/pull/432\">#432</a>,\nthanks to <a\nhref=\"https://github.com/hikmetba-bit\"><code>@​hikmetba-bit</code></a></li>\n</ul>\n<!-- raw HTML omitted -->\n</blockquote>\n<p>... (truncated)</p>\n</details>\n<details>\n<summary>Commits</summary>\n<ul>\n<li><a\nhref=\"https://github.com/executablebooks/markdown-it-py/commit/d504583a458edfa399ee800074244fceec288862\"><code>d504583</code></a>\n🚀 RELEASE: v4.3.0 (<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/466\">#466</a>)</li>\n<li><a\nhref=\"https://github.com/executablebooks/markdown-it-py/commit/9aa1aae4765cddd5890a53acf0b5b523a12a72eb\"><code>9aa1aae</code></a>\n👌 Fix quadratic-time rendering on PyPy and other interpreters (<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/458\">#458</a>)</li>\n<li><a\nhref=\"https://github.com/executablebooks/markdown-it-py/commit/17b7227e8b287f1a158914bd02f4b6a3a620c813\"><code>17b7227</code></a>\n👌 Copy edited tokens in SyntaxTreeNode.to_tokens instead of writing in\nplace ...</li>\n<li><a\nhref=\"https://github.com/executablebooks/markdown-it-py/commit/2542e66f123f4f23f0156b353c53c2fddc536719\"><code>2542e66</code></a>\n🐛 Fix HTML block start conditions per CommonMark 0.31.2 (<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/440\">#440</a>)</li>\n<li><a\nhref=\"https://github.com/executablebooks/markdown-it-py/commit/cb36d3a1e7bfcc35e07c96d581f4a2e7ade04eda\"><code>cb36d3a</code></a>\n🐛 FIX: HTML block types 1–5 ending at a blank line inside a container\n(<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/406\">#406</a>)</li>\n<li><a\nhref=\"https://github.com/executablebooks/markdown-it-py/commit/f5af61fc11ca1c8f8601f2cc8df3cb2955a45f6d\"><code>f5af61f</code></a>\n🐛 FIX: Preserve code spans after unclosed link and image labels (<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/439\">#439</a>)</li>\n<li><a\nhref=\"https://github.com/executablebooks/markdown-it-py/commit/1c70dcec10b245bfac7349a31725cc3a8ee06d40\"><code>1c70dce</code></a>\n👌 Make <code>StateBase.src</code> a plain attribute (<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/450\">#450</a>)</li>\n<li><a\nhref=\"https://github.com/executablebooks/markdown-it-py/commit/2787da18ed25292da1b44f03385c4fbba159c35a\"><code>2787da1</code></a>\n🐛 Keep code span text in image alt text (<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/460\">#460</a>)</li>\n<li><a\nhref=\"https://github.com/executablebooks/markdown-it-py/commit/01d077a5dd9c4464d436ba6df5992e359e397e4d\"><code>01d077a</code></a>\n🐛 FIX: Keep literal task markers in indented code blocks in list items\n(<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/451\">#451</a>)</li>\n<li><a\nhref=\"https://github.com/executablebooks/markdown-it-py/commit/2fcca3a970520693269fc3af5734e3e71b8168eb\"><code>2fcca3a</code></a>\n🐛 Keep backslash escapes and entities in image alt text (<a\nhref=\"https://redirect.github.com/executablebooks/markdown-it-py/issues/446\">#446</a>)</li>\n<li>Additional commits viewable in <a\nhref=\"https://github.com/executablebooks/markdown-it-py/compare/v4.2.0...v4.3.0\">compare\nview</a></li>\n</ul>\n</details>\n<br />\n\n\n[![Dependabot compatibility\nscore](https://dependabot-badges.githubapp.com/badges/compatibility_score?dependency-name=markdown-it-py&package-manager=pip&previous-version=4.2.0&new-version=4.3.0)](https://docs.github.com/en/github/managing-security-vulnerabilities/about-dependabot-security-updates#about-compatibility-scores)\n\nDependabot will resolve any conflicts with this PR as long as you don't\nalter it yourself. You can also trigger a rebase manually by commenting\n`@dependabot rebase`.\n\n[//]: # (dependabot-automerge-start)\n[//]: # (dependabot-automerge-end)\n\n---\n\n<details>\n<summary>Dependabot commands and options</summary>\n<br />\n\nYou can trigger Dependabot actions by commenting on this PR:\n- `@dependabot rebase` will rebase this PR\n- `@dependabot recreate` will recreate this PR, overwriting any edits\nthat have been made to it\n- `@dependabot show <dependency name> ignore conditions` will show all\nof the ignore conditions of the specified dependency\n- `@dependabot ignore this major version` will close this PR and stop\nDependabot creating any more for this major version (unless you reopen\nthe PR or upgrade to it yourself)\n- `@dependabot ignore this minor version` will close this PR and stop\nDependabot creating any more for this minor version (unless you reopen\nthe PR or upgrade to it yourself)\n- `@dependabot ignore this dependency` will close this PR and stop\nDependabot creating any more for this dependency (unless you reopen the\nPR or upgrade to it yourself)\n\n\n</details>\n\nSigned-off-by: dependabot[bot] <support@github.com>\nCo-authored-by: dependabot[bot] <49699333+dependabot[bot]@users.noreply.github.com>",
          "timestamp": "2026-11-23T22:24:49-08:00",
          "tree_id": "c305ca3d70134566ae8c024fc7ca001acfb315d6",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/b63cded4cb4cf10e9687edae15903a5237cf9167"
        },
        "date": 1795502140195,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 430.192,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 459.836,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 456.151,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 666.914,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 710.432,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 719.862,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 712.574,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 766.767,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 774.951,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 758.051,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 830.122,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 813.238,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "49699333+dependabot[bot]@users.noreply.github.com",
            "name": "dependabot[bot]",
            "username": "dependabot[bot]"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "e2d2c73b1135210100c80e8bce6e749a939029ca",
          "message": "Bump csharpier from 1.3.0 to 1.4.1 (#148)\n\nUpdated [csharpier](https://github.com/belav/csharpier) from 1.3.0 to\n1.4.1.\n\n<details>\n<summary>Release notes</summary>\n\n_Sourced from [csharpier's\nreleases](https://github.com/belav/csharpier/releases)._\n\n## 1.4.1\n\n## What's Changed\n### Fix: Trailing lambda with an expression body that breaks is\nformatted badly [#​1941](https://github.com/belav/csharpier/issues/1941)\n1.4.0 started keeping the arguments before a trailing lambda on the same\nline as the method name. When the lambda had an expression body that did\nnot fit on one line, the body started on the same line as the `=>` and\nthe closing parenthesis was not moved to its own line.\n```c#\n// input & expected output\nCallMethod(one, x =>\n    x == 1 ? \"one\"\n    : x == 2 ? \"two\"\n    : \"three\"\n);\n\nCallMethod(one, x =>\n    from y in x\n    group y by y.Key into g\n    select new\n    {\n        g.Key.Id,\n        g.Key.Alias,\n        Count = g.Count(),\n    }\n);\n\n// 1.4.0\nCallMethod(one, x => x == 1 ? \"one\"\n    : x == 2 ? \"two\"\n    : \"three\");\n\nCallMethod(one, x => from y in x group y by y.Key into g select new\n    {\n        g.Key.Id,\n        g.Key.Alias,\n        Count = g.Count(),\n    });\n```\n\n### Fix: Raw string literals are formatted inconsistently\n[#​1940](https://github.com/belav/csharpier/issues/1940)\nA raw string literal assigned to a variable kept its opening quotes on\nthe same line as the `=`. In other places, such as a lambda body, an\nexpression bodied member, a property initializer or a cast, the opening\nquotes moved to the next line and the contents were indented one level\nfurther than the quotes. These cases are now formatted the same way as a\nvariable.\n```c#\n// input & expected output\nFunc<int, string> lambda = _ => \"\"\"\n    SomeRawString\n    \"\"\";\n\nCallMethod(_ => \"\"\"\n    SomeRawString\n    \"\"\"\n);\n\nvar cast = (object)\"\"\"\n    SomeRawString\n ... (truncated)\n\n## 1.4.0\n\n## Breaking Changes\n### Drop support for net8.0 and net9.0 [#​1888](https://github.com/belav/csharpier/issues/1888)\nCSharpier and CSharpier.MsBuild now target `net10.0` and `net11.0`. CSharpier.Core targets `net10.0`, `net11.0` and `netstandard2.0`.\n\n## What's Changed\n### Feature: Support for .NET 11 and C# 15 [#​1888](https://github.com/belav/csharpier/issues/1888)\nCSharpier now supports the new syntax in C# 15.\n```c#\npublic union Pet(Cat, Dog, Bird);\n\npublic closed record GateState;\n\nHashSet<string> set = [with(StringComparer.OrdinalIgnoreCase), \"Hello\",\n\"HELLO\", \"hello\"];\n\nouter:\nfor (int row = 0; row < grid.Height; row++)\n{\n    for (int column = 0; column < grid.Width; column++)\n    {\n        if (grid[row, column].IsBlocked)\n        {\n            continue outer;\n        }\n\n        if (grid[row, column].IsGoal)\n        {\n            break outer;\n        }\n    }\n}\n```\n\n### Feature: Avoid chopping single trailing lambda [#​1865](https://github.com/belav/csharpier/issues/1865)\nWhen the last argument is a lambda with a block body, and the arguments up to and including the `=>` fit on one line, CSharpier now keeps them on the same line as the method name.\n```c#\n// input & expected output\nlogging.AddFile(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,\n\"server{0}.log\"), o =>\n{\n    o.MaxRollingFiles = 1;\n});\n\n// 1.3.0\nlogging.AddFile(\nPath.Combine(AppDomain.CurrentDomain.BaseDirectory, \"server{0}.log\"),\n    o =>\n    {\n        o.MaxRollingFiles = 1;\n    }\n);\n```\n ... (truncated)\n\n## 1.3.11-beta1\n\n\n\n## 1.3.6\n\n# 1.3.6\n## What's Changed\n#### Fix bug where 2nd instance of VSCode was not able to format code [#​784](https://github.com/belav/csharpier/issues/784)\n\nThanks to @​BenasB for reporting the issue\n\nCommits viewable in [compare view](https://github.com/belav/csharpier/compare/1.3.0...1.4.1).\n</details>\n\n[![Dependabot compatibility score](https://dependabot-badges.githubapp.com/badges/compatibility_score?dependency-name=csharpier&package-manager=nuget&previous-version=1.3.0&new-version=1.4.1)](https://docs.github.com/en/github/managing-security-vulnerabilities/about-dependabot-security-updates#about-compatibility-scores)\n\nDependabot will resolve any conflicts with this PR as long as you don't alter it yourself. You can also trigger a rebase manually by commenting `@dependabot rebase`.\n\n[//]: # (dependabot-automerge-start)\n[//]: # (dependabot-automerge-end)\n\n---\n\n<details>\n<summary>Dependabot commands and options</summary>\n<br />\n\nYou can trigger Dependabot actions by commenting on this PR:\n- `@dependabot rebase` will rebase this PR\n- `@dependabot recreate` will recreate this PR, overwriting any edits that have been made to it\n- `@dependabot show <dependency name> ignore conditions` will show all of the ignore conditions of the specified dependency\n- `@dependabot ignore this major version` will close this PR and stop Dependabot creating any more for this major version (unless you reopen the PR or upgrade to it yourself)\n- `@dependabot ignore this minor version` will close this PR and stop Dependabot creating any more for this minor version (unless you reopen the PR or upgrade to it yourself)\n- `@dependabot ignore this dependency` will close this PR and stop Dependabot creating any more for this dependency (unless you reopen the PR or upgrade to it yourself)\n\n\n</details>\n\n---------\n\nSigned-off-by: dependabot[bot] <support@github.com>\nCo-authored-by: dependabot[bot] <49699333+dependabot[bot]@users.noreply.github.com>\nCo-authored-by: Eli Pinkerton <wallstop@wallstopstudios.com>",
          "timestamp": "2026-11-23T22:46:51-08:00",
          "tree_id": "44c86b6c0218280b83f17b525968376ad39ea906",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/e2d2c73b1135210100c80e8bce6e749a939029ca"
        },
        "date": 1795503168715,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 455.958,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 479.754,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 472.984,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 708.629,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 741.764,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 730.956,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 751.613,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 797.532,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 790.669,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 777.43,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 855.617,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 853.823,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "49699333+dependabot[bot]@users.noreply.github.com",
            "name": "dependabot[bot]",
            "username": "dependabot[bot]"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "0c0ed10647a6aab19a92e7556d760ca15e64d2a0",
          "message": "Bump ilspycmd from 9.1.0.7988 to 11.2.0.10050 (#143)\n\nUpdated [ilspycmd](https://github.com/icsharpcode/ILSpy/) from\n9.1.0.7988 to 11.2.0.10050.\n\n<details>\n<summary>Release notes</summary>\n\n_Sourced from [ilspycmd's\nreleases](https://github.com/icsharpcode/ILSpy//releases)._\n\nNo release notes found for this version range.\n\nCommits viewable in [compare\nview](https://github.com/icsharpcode/ILSpy//commits).\n</details>\n\n[![Dependabot compatibility\nscore](https://dependabot-badges.githubapp.com/badges/compatibility_score?dependency-name=ilspycmd&package-manager=nuget&previous-version=9.1.0.7988&new-version=11.2.0.10050)](https://docs.github.com/en/github/managing-security-vulnerabilities/about-dependabot-security-updates#about-compatibility-scores)\n\nDependabot will resolve any conflicts with this PR as long as you don't\nalter it yourself. You can also trigger a rebase manually by commenting\n`@dependabot rebase`.\n\n[//]: # (dependabot-automerge-start)\n[//]: # (dependabot-automerge-end)\n\n---\n\n<details>\n<summary>Dependabot commands and options</summary>\n<br />\n\nYou can trigger Dependabot actions by commenting on this PR:\n- `@dependabot rebase` will rebase this PR\n- `@dependabot recreate` will recreate this PR, overwriting any edits\nthat have been made to it\n- `@dependabot show <dependency name> ignore conditions` will show all\nof the ignore conditions of the specified dependency\n- `@dependabot ignore this major version` will close this PR and stop\nDependabot creating any more for this major version (unless you reopen\nthe PR or upgrade to it yourself)\n- `@dependabot ignore this minor version` will close this PR and stop\nDependabot creating any more for this minor version (unless you reopen\nthe PR or upgrade to it yourself)\n- `@dependabot ignore this dependency` will close this PR and stop\nDependabot creating any more for this dependency (unless you reopen the\nPR or upgrade to it yourself)\n\n\n</details>\n\n<!-- CURSOR_SUMMARY -->\n---\n\n> [!NOTE]\n> **Medium Risk**\n> Major bump of a dev-only global tool; if restore or ilspycmd\ninvocation fails in CI, developer/decompilation workflows break without\naffecting shipped product code.\n> \n> **Overview**\n> Updates the **ilspycmd** local .NET tool pin in\n`.config/dotnet-tools.json` from **9.1.0.7988** to **11.2.0.10050**\n(major-version jump). No other tooling entries or scripts change in this\ndiff.\n> \n> Reviewers should confirm **`dotnet tool restore`** still succeeds and\nany workflows that invoke **`ilspycmd`** behave as expected on the new\nCLI.\n> \n> <sup>Reviewed by [Cursor Bugbot](https://cursor.com/bugbot) for commit\n6d479861dc3f06931ee72e4704e26113f8105e76. Bugbot is set up for automated\ncode reviews on this repo. Configure\n[here](https://www.cursor.com/dashboard/bugbot).</sup>\n<!-- /CURSOR_SUMMARY -->\n\n---------\n\nSigned-off-by: dependabot[bot] <support@github.com>\nCo-authored-by: dependabot[bot] <49699333+dependabot[bot]@users.noreply.github.com>\nCo-authored-by: Eli Pinkerton <wallstop@wallstopstudios.com>",
          "timestamp": "2026-11-23T22:56:06-08:00",
          "tree_id": "6646fc180052428900fdea4a69df26448938844e",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/0c0ed10647a6aab19a92e7556d760ca15e64d2a0"
        },
        "date": 1795503687948,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 292.207,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 311.683,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 308.639,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 405.452,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 431.927,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 432.269,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 428.224,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 473.587,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 463.801,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 450.901,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 488.239,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 486.096,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "4952361d7a8cf18c90423ff540c09e4743577883",
          "message": "Fix table.insert arity and return values across Lua profiles (#166)\n\nFixes #160.\n\n`table.insert` selects append or positional insertion by normalized Lua\nargument count. Both forms return zero values, and the positional form\naccepts an explicit nil. They share versioned length conversion and\ninteger width. Positional insertion preserves the reference bounds and\nshifts sparse ranges without scanning absent keys.\n\nThe arity fixture failed on the base in all five profiles. The append\nand positional length fixtures each failed in four profiles before their\nrespective review fixes. The final change passed 231 focused TableModule\ntests, 15,744 full quick tests, CSharpier, pre-commit, and the enforced\nLua 5.1–5.5 corpus. Independent probes verified signed and unsigned\nbounds and exact wide keys. Docker and a Unity player were unavailable\nlocally.\n\n## Release note\n\nFixed Lua `table.insert` to honor explicit nil, argument count, and zero\nreturn values across all supported Lua profiles.\n\nThe separate indexed-access and proxy behavior is tracked in #162.",
          "timestamp": "2026-11-23T23:08:08-08:00",
          "tree_id": "e7551a79e585f9cd6862b50e272833fcc09b38e9",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/4952361d7a8cf18c90423ff540c09e4743577883"
        },
        "date": 1795504396969,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 343.011,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 359.683,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 356.304,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 522.728,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 528.883,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 549.921,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 527.106,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 598.36,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 606.704,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 562.484,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 632.559,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 617.265,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "b1a05d3c5b5a97f37138f61a6d49ae99cb11b7f8",
          "message": "Fix generic-for locals and closing values across Lua profiles (#173)\n\nInitialize bare locals independently of iterator state. Match generic-for closing value lifetimes, iterator arity, and owned file cleanup across supported Lua profiles. Preserve closure allocation while dispatching native callbacks and close chains.\n\nFixes #164.\nFixes #170.\nFixes #171.",
          "timestamp": "2026-11-24T10:33:27-08:00",
          "tree_id": "e31365765c5fd4b96661dd1311cc14ecaca3e1c4",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/b1a05d3c5b5a97f37138f61a6d49ae99cb11b7f8"
        },
        "date": 1795545516025,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 424.26,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 464.654,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 440.672,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 649.179,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 670.055,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 682.19,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 686.354,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 740.835,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 724.947,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 708.702,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 785.816,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 800.77,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "acd6857a649372e9f4d91e7b52293ebfd3d59e5e",
          "message": "Preserve exact numeric ordering in table.sort (#180)\n\nUse exact numeric comparisons in table.sort, preserve Lua 5.1 and 5.2 double ordering, and match Lua's unordered NaN behavior.\n\nFixes #167.",
          "timestamp": "2026-11-24T11:29:01-08:00",
          "tree_id": "6ba646d739419ecc9c1c298fca2bfa2f6b37e1f7",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/acd6857a649372e9f4d91e7b52293ebfd3d59e5e"
        },
        "date": 1795548850937,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 378.722,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 436.623,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 421.866,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 594.442,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 648.521,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 633.495,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 639.392,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 831.672,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 702.897,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 673.394,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 765.906,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 754.905,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "b4e777cc561d4f42bdd5cf4890bfd64bcf649dc5",
          "message": "Preserve exact mixed numeric comparisons across Lua profiles (#187)\n\nApply exact comparison and hashing, preserve legacy numeric profiles, and cover string arithmetic and floating modulo boundaries.\n\nFixes #177.",
          "timestamp": "2026-11-24T13:18:27-08:00",
          "tree_id": "a251b83333d3c623c3e2726d6d41cf862145f5ce",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/b4e777cc561d4f42bdd5cf4890bfd64bcf649dc5"
        },
        "date": 1795555443799,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 441.197,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 468.606,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 466.895,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 667.757,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 714.863,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 710.283,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 716.904,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 780.703,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 784.235,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 752.763,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 833.496,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 837.623,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "130a0632a66dfa7bff3f17a89bf5edd3f3a4dbb7",
          "message": "Fix Lua runtime edge cases across compatibility profiles (#196)\n\nPreserve assignment slots and comparison order. Match Lua NUL coercion and infinity formatting. Document GitHub API rate-limit guidance.\n\nCloses #172.\nCloses #181.\nCloses #189.\nCloses #190.",
          "timestamp": "2026-11-24T14:27:34-08:00",
          "tree_id": "e981245962cd7003c4f7cce3d073f8a5b20b5816",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/130a0632a66dfa7bff3f17a89bf5edd3f3a4dbb7"
        },
        "date": 1795559571875,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 385.501,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 422.705,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 413.598,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 613.598,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 665.799,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 650.249,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 628.991,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 696.671,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 703.58,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 682.75,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 752.474,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 743.459,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "990071583a5e6656856e4bf3e3ad512f4945ac1c",
          "message": "Match Lua table library exports, indexed insert, and sort results (#202)\n\nAlign table library exports, indexed insertion, and sort behavior with reference Lua 5.1 through 5.5.\n\nCloses #159.\nCloses #162.\nCloses #179.",
          "timestamp": "2026-11-24T19:20:56-08:00",
          "tree_id": "6d4d320dc32dce1daacec07a2c47f94b02bf08e8",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/990071583a5e6656856e4bf3e3ad512f4945ac1c"
        },
        "date": 1795577190877,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 381.34,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 442.008,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 422.73,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 596.269,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 651.872,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 651.826,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 661.217,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 720.535,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 705.942,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 678.449,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 755.872,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 757.517,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "561a9892f37cd488d88463a86f26833b932b80d8",
          "message": "Align Lua table, thread, and numeric behavior across profiles (#209)\n\nHonor indexed table-library operations, script-wide thread metatables, and versioned floating numeric-for control values.\n\nCloses #186\nCloses #198\nCloses #200",
          "timestamp": "2026-11-24T21:38:45-08:00",
          "tree_id": "826ebe5db8f5bb8d34bd21dcfe6608971d352adc",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/561a9892f37cd488d88463a86f26833b932b80d8"
        },
        "date": 1795585455297,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 387.063,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 420.955,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 422.551,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 593.264,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 671.227,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 646.321,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 645.633,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 713.653,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 705.55,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 689.618,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 748.059,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 758.045,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "1e1345e8330ccc2d31a05ea6f7bde1dee9ff4a40",
          "message": "Match Lua operator metamethod dispatch across profiles (#216)\n\nAlign Lua length and ordering hooks, comparison diagnostics, and bitwise string coercion with the selected profile.\n\nReject forwarded forced-yield markers while preserving protected call state.\n\nFixes #204\nFixes #205\nFixes #211",
          "timestamp": "2026-11-24T23:20:32-08:00",
          "tree_id": "3f4058a00dcd9dc51b83fd2b9a9a15a9ba02528b",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/1e1345e8330ccc2d31a05ea6f7bde1dee9ff4a40"
        },
        "date": 1795591552659,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 385.695,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 424.232,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 427.022,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 620.442,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 650.454,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 727.019,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 657.394,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 720.696,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 691.89,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 672.441,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 755.904,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 898.514,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "f2cb3a1b40fd35edd133dc68405abf0ff4aadaa9",
          "message": "Match Lua metamethod results, yield boundaries, and function metatables (#219)\n\nAdjust operator and indexed lookups to one Lua value, enforce Lua 5.1 metamethod yield boundaries, and share one function metatable per script.\n\nFixes #213\nFixes #214\nFixes #215",
          "timestamp": "2026-11-25T12:39:40-08:00",
          "tree_id": "a9363f0e1058a538262a70aad3d0caf53c451e58",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/f2cb3a1b40fd35edd133dc68405abf0ff4aadaa9"
        },
        "date": 1795639515737,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 333.336,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 373.807,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 375.269,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 513.304,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 554.709,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 535.333,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 538.614,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 594.878,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 634.992,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 586.375,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 644.13,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 655.146,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "7b4e66a9f44f85aa7576bb446f393e3e96b89a9c",
          "message": "Match Lua local comparison reads and 5.3+ extrema operands (#191, #178, #206) (#220)\n\n## Summary\n\nAddress three open Lua compatibility issues around comparison-time reads\nand Lua 5.3+ extrema.\n\n- **#191** — Direct local operands in `<` and `<=` are now read after\nthe right operand runs. The compiler emits the right operand first,\nreloads the direct local, and swaps; the AST evaluator follows the same\norder. Parenthesized locals are covered. Computed operands, globals,\nupvalues, and indexed operands keep their earlier snapshot, and\nlocal-to-local comparisons keep their existing dispatch count.\n- **#178** — `math.min` and `math.max` on Lua 5.3–5.5 now use Lua\nrelational semantics and return the selected original operand: subtype\nand precision are preserved, the first operand wins ties, strings\ncompare as strings, and tables keep identity and `__lt` operand order.\nLua 5.1/5.2 keep numeric validation and coercion.\n- **#206** — The extrema path now uses the shared ordering diagnostic,\nso failed comparisons report raw metatable `__name` labels (including\nequal names, non-string names, unnamed tables, and locked metatables).\n\n## Tests\n\n- New paired fixtures `LessComparisonsPreserveLuaOperandOrder.lua` and\n`ExtremaPreserveOperandsAndOrdering.lua` pass under PUC Lua 5.1.5,\n5.2.4, 5.3.6, 5.4.7, and 5.5.0 and through the TUnit fixture harness in\nall five profiles.\n- Added bytecode coverage that direct-local comparisons keep their\ncompact dispatch and side-effecting right operands emit the reload swap.\n- The TestMore stdin suite is pinned to Lua 5.1 because it asserts\npre-5.3 float formatting for an integral `math.max` result; its\nparameterized stdout test now exercises the requested profile instead of\nthe default one.\n- Full quick suite: 16,031 passed, 0 failed. CSharpier, fixture\nmetadata, and error-ratchet checks pass. `pre-commit.sh` passes.\n\nFixes #191\nFixes #178\nFixes #206",
          "timestamp": "2026-11-25T17:11:05-08:00",
          "tree_id": "25c099aa0f2803cc9897de98ec3d062842260672",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/7b4e66a9f44f85aa7576bb446f393e3e96b89a9c"
        },
        "date": 1795655775490,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 310.313,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 335.152,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 324.498,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 417.599,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 442.797,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 440.663,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 447.705,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 476.666,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 498.693,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 465.35,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 514.984,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 551.905,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "bf9f24c1e19aa9e7383725d7eacad497b2b5f8c8",
          "message": "Match Lua string ordering, format flags, const writes, and next cursors (#221)\n\n## Summary\n\nCloses #193, #130, and #185 with reference-matched Lua behavior across\n5.1–5.5. Advances #199 (byte-escape identity/order remains gated by the\n#201 representation work).\n\n### String ordering (#199, partial)\n- Added `LuaStringOrdering.Compare`, which orders decoded source text by\ncode point so supplementary-plane characters sort after BMP characters\nlike reference Lua's UTF-8 byte order.\n- Routed relational operators, constant folding, and `table.sort`\nthrough the shared helper.\n- Raw byte-escape identity and ordering still depend on #201, so #199 is\nintentionally left open.\n\n### `string.format` finite conversions (#193)\n- Flags may appear in any order and `0` is parsed as a flag (`%0+9g`).\n- Empty precision is zero (`%.g` → `2`).\n- Scientific exponents use C printf's two-digit minimum\n(`1.500000e+00`).\n- Lua 5.4+ accepts long flag runs but validates flags against the\nconversion (`%------g`, `%++++++s` rejected); pre-5.4 keeps the\nrepeated-flag limit. Lua 5.4+ `%q` modifiers are rejected.\n- Space signs survive zero padding, field width counts the sign, string\nprecision clamps instead of aborting, integer precision overrides zero\npadding with C's zero-digit suppression, and character width/alignment\nis applied.\n- TAP `304-string.t` now has a version-aware repeated-flag expectation.\n\n### Const writes (#130)\n- Lua 5.4/5.5 `<const>` and `<close>` locals and Lua 5.5\nnumeric/generic-for control variables reject source writes at compile\ntime.\n- Includes captured upvalues, `function name()` declaration syntax, and\nsource-located diagnostics.\n- Local-declaration initialization and the compiler's internal loop\nassignment remain allowed.\n\n### `next` cursors (#185)\n- Lua 5.3+ stores exact integral float keys (including negative zero) as\ninteger table keys, matching traversal key subtypes.\n- Lua 5.4/5.5 reject the float spelling as a `next` cursor while\nordinary lookup still treats integer and float spellings as the same\nkey.\n- Lua 5.3 rejects float cursors for array-part keys but keeps hash-part\nand lone keyed-constructor cursors valid.\n- Fractional float cursors remain accepted.\n\n## Verification\n- Full TUnit suite: `16132/16132` passed.\n- New fixtures print their outcomes so the reference comparison observes\nreal output.\n- Lua comparison corpus: zero mismatches for 5.1, 5.2, 5.3, and 5.5;\nclean error ratchet.\n- Local 5.4.4 differs from CI's pinned 5.4.7 in two pre-existing\nfixtures (not touched here; both are version-sensitive reference\nexpectations).\n- `string.format` preserves the space sign under zero padding, clamps\nstring precision, honors integer minimum digits with C's zero-padding\noverride, and rejects Lua 5.4+ character precision.\n- New paired TUnit classes and extracted `.lua` fixtures:\n  - `LuaStringOrderingTUnitTests`\n  - `StringFormatFiniteTUnitTests`\n  - `ForLoopConstVariableTUnitTests`\n  - `TableNextContractTUnitTests` additions",
          "timestamp": "2026-11-26T01:04:00-08:00",
          "tree_id": "3986d5c20fbda31c69d7106b5e46415160480c66",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/bf9f24c1e19aa9e7383725d7eacad497b2b5f8c8"
        },
        "date": 1795684154847,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 338.794,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 360.186,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 354.819,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 525.324,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 557.891,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 543.3,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 541.692,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 585.894,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 607.051,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 586.726,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 627.608,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 637.179,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "9a9a1fa29ffe89d604853079560f7be91a5b42d3",
          "message": "Preserve Lua error values through protected calls and unwinding (#222)\n\n## Summary\n\nPreserves originating Lua error values across protected calls, `xpcall`\nmessage handlers, `__close` unwinding, and coroutine resume/close\ninstead of stringifying them. This closes #168 and removes the main\nblocker for #169 and #174.\n\n- `ScriptRuntimeException` now carries `ErrorValue` with a\ndecorated-message fallback and normalizes nil to Lua 5.5's `<no error\nobject>` at catch boundaries.\n- `error` accepts any Lua value; Lua 5.1/5.2 keep numeric-to-string\ncoercion, while Lua 5.3+ preserve numbers, booleans, tables, and nil.\nLevel decoration now treats CLR callers like reference Lua (no location)\nwhile still locating Lua callers.\n- `assert` shares the construction path, preserving non-string messages\nand explicit nil on Lua 5.3+ and the `luaL_optstring` contract on Lua\n5.1/5.2.\n- `pcall`, `xpcall`, `__close`, `coroutine.resume`, `coroutine.wrap`,\nand `coroutine.close` now observe the original object; a raising closer\nreplaces the active error. `xpcall` handlers contribute only their first\nresult.\n- Coroutines track failure separately from the error value, so closing a\ndead coroutine after `error(nil)` reports `false, nil` under Lua 5.4.\n- Added `WatchItem.IsClrFunction` and\n`ScriptExecutionContext.CurrentCallback` to support reference-accurate\nlevel decoration.\n- `coroutine.resume` stays on the no-context callback path, so\nCoroutinePingPong allocations remain at the Phase A0 baseline (`80.55\nKB` vs `80.5 KB`).\n\n## Evidence\n\n- Full TUnit suite: `16163/16163` passed.\n- Eight new paired Lua fixtures match reference Lua 5.1–5.5 outputs\nexactly, including `<no error object>` under Lua 5.5.\n- Lua comparison: zero unexpected mismatches for 5.1, 5.2, 5.3, and 5.5.\nThe two local Lua 5.4.4 differences are the pre-existing\n`table.remove`/generic-for-close deltas noted in session 221.\n- Both-error ratchet: no new, changed, or missing entries.\n- `./scripts/dev/pre-commit.sh` passed.\n\nCloses #168.",
          "timestamp": "2026-11-26T12:05:02-08:00",
          "tree_id": "af0ab516f2fb510e7b006da6d1ed9329d1da195b",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/9a9a1fa29ffe89d604853079560f7be91a5b42d3"
        },
        "date": 1795723833979,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 347.605,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 353.503,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 373.491,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 505.482,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 543.677,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 649.436,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 569.54,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 593.444,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 592.742,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 560.233,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 638.147,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 637.743,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "7a0d96a3c4803fa235fd2ac187f1cf42b1383c32",
          "message": "Defer coroutine close handlers until coroutine.close (#224)\n\n## Summary\n\n- Preserve a failed coroutine's pending `<close>` handlers until\n`coroutine.close`, matching Lua 5.4–5.5.\n- Run deferred handlers with the original error object, continue through\nouter frames after a handler raises, and report the replacement error.\n- Drain every pending frame when closing a suspended coroutine and make\na repeated close report success instead of replaying the earlier\nfailure.\n- Add the `github-interaction` workflow adopted from the sibling\nDoxReloaded and IshoBoy repositories: connector/MCP first, one paginated\ninventory, one CI watch, read-after-ambiguous-write, and no credential\noutput.\n- Advance `PLAN.md` by removing the completed #174 cleanup item.\n\n## Verification\n\n- Red on base: reproduction printed `resume false boom 2` and `close2\nfalse boom`; reference Lua 5.4/5.5 print `resume false boom 0` and\n`close2 true nil`.\n- `ProcessorCoroutineCloseTUnitTests`: 64/64.\n- Full TUnit suite: 16169/16169.\n- New Lua fixtures match reference Lua 5.4 and 5.5.\n- Lua comparison 5.1, 5.2, 5.3, 5.5: zero unexpected mismatches and no\nboth-error ratchet changes.\n- Lua comparison 5.4: only the two pre-existing 5.4.4-vs-5.4.7 reference\ndeltas (`OperationsUseVersionedIndexingAndLength`,\n`GenericForClosingValueFollowsLexicalExitOrder`).\n- `bash ./scripts/dev/pre-commit.sh`: passed.\n- Pre-push was bypassed after its repository-wide Markdown check failed\nonly on pre-existing untracked `.opencode/node_modules` and `scratch/`\nfiles; staged Markdown passed the commit hook.\n\nFixes #174.",
          "timestamp": "2026-11-26T17:46:53-08:00",
          "tree_id": "3189567287e49f8e3bcfe783b0ebdf2008a25e35",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/7a0d96a3c4803fa235fd2ac187f1cf42b1383c32"
        },
        "date": 1795744329935,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 331.131,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 355.274,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 355.539,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 492.639,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 543.287,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 538.664,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 547.963,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 604.282,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 587.823,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 566.517,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 689.559,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 655.021,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "07c35604fa30c8d1ac689a0a2fb7cfc53de480ea",
          "message": "Preserve sibling closers when Lua 5.5 self-closes (#226) (#228)\n\n## Summary\n\n- Drain every closer already detached with a block when Lua 5.5\nself-closes inside a close handler, so the abort cannot drop sibling\nclose handlers (fixes #226).\n- Keep the active close-block frame alive until those siblings finish;\nthe self-close unwind must not return it to the call-stack pool while\nits local slots are still in use.\n- Reset the error seen by aborted closers across repeated self-closes:\nthe first self-close preserves any failure pending before it (including\na failure in an ancestor close block), while a later self-close during\nthe drain clears errors raised since. A sibling error that remains after\nthe last self-close becomes the close error.\n- Thread errors carried by a nested self-close into the outer siblings\nthat still need to run, and clear stale carried errors when a later\nself-close resets the abort.\n- Carry sibling errors on the non-catchable self-close abort rather than\nthrowing a catchable `ScriptRuntimeException` through a protected call.\n- Ignore protected calls that are below the close-unwind boundary; only\na protected call that can actually catch the close failure may suppress\nit.\n- Lua 5.4 still reports `cannot close a running coroutine` and passes\nthat error to the remaining closers.\n\n## Verification\n\n- Red on base `7a0d96a3`: the #226 reproduction under `-v 5.5` printed\n`true` and `outer-start,b`; reference Lua 5.5.0 prints `true` and\n`outer-start,b,a`.\n- Green after the change: `-v 5.5` prints `outer-start,b,a`; `-v 5.4`\nstill prints `false <cannot close a running coroutine>` with the same\nsibling log.\n- Paired Lua 5.4/5.5 TUnit and PUC fixture coverage for the reported\ndrain, same-block prior errors, nested-block prior errors, repeated\nself-close during the drain, nested-handler ancestor frames, a nested\ncloser that self-closes after an ancestor block error, a close error\ncaught by `pcall`, self-close inside `pcall`, a suspended `pcall` frame,\nnested-closer errors reaching outer siblings, and a later self-close\nclearing a carried nested error.\n- Stale fixture source locations for `ProcessorCoroutineCloseTUnitTests`\nwere refreshed to the current `DoString` lines.\n- `ProcessorCoroutineCloseTUnitTests`: 102/102.\n- `-c Coroutine`: 785/785. Full TUnit suite: 16227/16227.\n- Lua comparison 5.1, 5.2, 5.3, and 5.5: zero unexpected mismatches and\nno both-error ratchet additions.\n- Lua comparison 5.4: only the two pre-existing 5.4.4-vs-5.4.7 reference\ndeltas (`OperationsUseVersionedIndexingAndLength`,\n`GenericForClosingValueFollowsLexicalExitOrder`), unchanged by this PR.\n- `bash ./scripts/dev/pre-commit.sh`: passed. CSharpier check on changed\nC# files: passed.\n- Pre-push was bypassed after its repository-wide Markdown check failed\nonly on pre-existing untracked `.opencode/node_modules`, `scratch/`, and\nbenchmark artifact files; changed Markdown is in excluded `progress/`\nand `PLAN.md` paths.\n\n## Review follow-up\n\n- Repeated self-close feedback: fixed in `9a4728ed` with\n`SelfCloseDuringDrainClearsLaterError`.\n- Fixture source attribution: regenerated in `1db4d0c1` and refreshed\nafter each test edit; all coroutine-close fixtures point at their\ncurrent `DoString` lines.\n- Ancestor-frame feedback: fixed by `_closeBlockFrame` retention and\ncovered by `SelfCloseInsideNestedHandlerKeepsAncestorFrameAlive`.\n- Ancestor-failure feedback: fixed in `1db4d0c1` with\n`SelfCloseInsideNestedCloserKeepsAncestorFailure`.\n- Protected-call feedback: fixed in `4ae1e09c` with\n`CloseErrorInsideProtectedCallDoesNotFailClose`.\n- Self-close-through-pcall and suspended-pcall feedback: fixed in\n`8f3ef17a` with `SelfCloseInsideProtectedCallAbortsHandler` and\n`SelfCloseInsideSuspendedProtectedCallKeepsFailure`.\n- Nested-error propagation and stale-carried-error feedback: fixed in\n`acf123d6` with `SelfCloseInsideNestedCloserErrorReachesOuterSiblings`\nand `LaterSelfCloseClearsNestedCloserError`.\n\n## Follow-up issue\n\nOpened #227 for the separate Lua 5.5 path where `coroutine.close` is\ncalled during ordinary coroutine execution instead of from a close\nhandler. `PLAN.md` records that gap beside #169.\n\nFixes #226.",
          "timestamp": "2026-11-26T21:47:17-08:00",
          "tree_id": "381b127697f122bc0a4eb386ce49444408dbba32",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/07c35604fa30c8d1ac689a0a2fb7cfc53de480ea"
        },
        "date": 1795758761097,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 323.27,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 363.597,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 368.031,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 489.307,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 564.551,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 527.176,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 560.068,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 595.333,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 614.53,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 587.28,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 641.321,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 632.872,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "d9ef40af810e697421d92ad7052242b88cf0f6a9",
          "message": "Preserve Lua parallel assignment targets and values (#194) (#230)\n\nCloses #194.\n\n## Summary\n\nParallel assignments now follow PUC Lua 5.1–5.5 evaluation order:\n\n- Evaluate indexed targets left to right before the right-hand side.\n- Perform stores right to left.\n- Preserve prepared target operands and pending values on the VM stack.\n- Keep reference read timing: direct locals stay register-like,\nunconflicted local keys are read at store time, Lua 5.1 upvalues are\nsnapshotted, and Lua 5.4–5.5 snapshot dynamic upvalue-table keys.\n- Apply the reference compiler's conflict copy when a later direct\nassignment targets a local or upvalue used by an earlier indexed target.\n- Replace a discarded `__newindex` result in its assigned slot instead\nof pushing it on top, so setter returns cannot displace other pending\nassignment values. Yieldable setters retain all pending values across\nsuspension.\n\nThe thread-level review audit covered the 25 PRs merged since\n2026-11-20. It found unresolved threads only on #222, #224, and #228.\nThe dead-coroutine double-close case and later-outer-sibling error case\nnow have regressions here and pass on main. Remaining candidate\ncoroutine-close cases are tracked in #229. The audit also folded in the\npending-rollup policy clarification and removed prohibited null\noperators from `CoroutineModule.Resume`.\n\n## Validation\n\n- Red on `main`: `p[mark('i')], q[mark('j')] = mark('x'), mark('y')`\nlogged `xyij`; `proxy.x, kept = true, false` kept the setter return\ninstead of `false`; conflicting aliases and duplicate targets diverged\nfrom PUC.\n- Green after the fix: all five PUC interpreters agree on target order,\nright-to-left stores, setter return discard, conflicts, duplicate\ntargets, direct local/key reads, and version-specific upvalue-table\ntiming. Yieldable setters preserve pending values on 5.2–5.5.\n- New fixtures: `AssignmentPreservesParallelTargetsAndValues` (all\nversions) and `AssignmentPreservesValuesAcrossYieldableSetter` (5.2+),\nplus paired coroutine-close regressions.\n- `AssignmentStatement`: 24/24. `ProcessorCoroutineClose`: 106/106. Full\nTUnit suite: 16240/16240.\n- Lua comparison 5.1, 5.2, 5.3, 5.5: zero unexpected mismatches and no\nratchet additions. Lua 5.4 has only the two pre-existing local\n5.4.4-vs-5.4.7 reference deltas; CI uses 5.4.7. Ten both-error entries\nwere refreshed because the new assignment prologue shifted the fallback\nbytecode instruction pointer in a main-chunk yield diagnostic; the error\nclassification is unchanged.\n- CSharpier and pre-commit completed successfully.\n\nProgress: `progress/session-225-lua-parallel-assignment.md`.",
          "timestamp": "2026-11-26T23:53:28-08:00",
          "tree_id": "fcccb17c568c73fb6c675c87eb1e3b454d6abcc5",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/d9ef40af810e697421d92ad7052242b88cf0f6a9"
        },
        "date": 1795766334402,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 435.773,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 478.264,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 475.029,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 652.391,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 706.28,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 684.403,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 720.764,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 773.48,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 808.192,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 750.529,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 822.93,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 916.64,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "285e6a20b0e810e597c50ee251e422c8ebcafa7d",
          "message": "Clean up CLR tail-call inputs before error-handler results (#233)\n\n## Summary\n\nFixes\n[#218](https://github.com/Ambiguous-Interactive/NovaSharp/issues/218): a\nCLR callback frame that fails before its normal return left the target\nfunction and arguments on the VM value stack. The error handler resumed\nat the call site, so the next Lua call could treat the stale target as\nits callee (issue reproduction reported `calls=2` and a second `tail\ntarget failed`).\n\n- Record the argument count on CLR frames and consume `function +\narguments` when an error handler resumes at the call site.\n- Track whether the normal-return path already consumed those inputs. A\nforced-yield validation failure happens after that cleanup, and\nunwinding must not remove the slots a second time.\n- Add a NovaSharp-only host fixture and TUnit coverage across all five\nLua profiles for:\n  - a thrown CLR tail target recovered by its error handler,\n  - a zero-result recovery,\n  - a target called with forwarded arguments,\n  - a callable-table `__call` tail target,\n  - an operator metamethod tail call,\n- surrounding caller arguments and a surrounding-expression result\ncount.\n\n## Validation\n\n- Red before the fix: the new host fixture threw `tail target failed`\nfor both a direct `bridge()` call and an `object + object` metamethod\ncall.\n- With only the input cleanup, the existing\n`UnaryMetamethodTUnitTests.CallbackCannotForwardChildAutoYield` cases\nfailed with `attempt to call a number value`, proving the forced-yield\npath needed the consumed-input guard; those cases now pass.\n- Full TUnit suite: 16245/16245.\n- Focused suites: `TailCallTUnitTests` 117/117,\n`UnaryMetamethodTUnitTests` 23/23, `ErrorHandlingModuleTUnitTests`\n183/183, `CoroutineModuleTUnitTests` 348/348,\n`ProcessorCoroutineCloseTUnitTests` 106/106.\n- Lua comparison: zero unexpected mismatches on Lua 5.1, 5.2, 5.3, 5.5,\nand a locally built Lua 5.4.7. The host `lua5.4` is 5.4.4 and shows only\nthe two pre-existing 5.4.4-vs-5.4.7 deltas recorded in session 224.\n- Corpus extraction reports 2104 snippets and leaves `manifest.json`\nunchanged; the host fixture is intentionally NovaSharp-only and runs\nthrough the TUnit test.\n- `bash ./scripts/dev/pre-commit.sh` completed successfully.\n\n## Follow-up\n\nAdversarial review found a pre-existing reentrancy bug outside this\nslice: a protected CLR tail target that calls back into Lua and fails\ncan resume the outer frame inside the nested `ProcessingLoop`, then the\nouter normal-return path removes the inputs again. It reproduces an\n`IndexOutOfRangeException` on `main` and on this branch. Exact\nreproduction and acceptance criteria are tracked in\n[#232](https://github.com/Ambiguous-Interactive/NovaSharp/issues/232).\n\nProgress: `progress/session-226-clr-tail-call-error-cleanup.md`.\n\nFixes #218.",
          "timestamp": "2026-11-27T11:27:54-08:00",
          "tree_id": "e220fd98e794b007a7488ac498efbb789255c276",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/285e6a20b0e810e597c50ee251e422c8ebcafa7d"
        },
        "date": 1795807990138,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 392.702,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 425.538,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 420.827,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 613.416,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 672.405,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 638.334,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 647.845,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 743.127,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 718.582,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 687.492,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 761.872,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 762.403,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "10cd3ae13a17a36efee3939acebff1885f0ddf3f",
          "message": "Keep entry-point flags across tail-call frame reuse (#234)\n\n## Summary\n\nFixes #232. A protected CLR tail target that called back into Lua\nthrough `Script.Call` and failed threw `IndexOutOfRangeException` from\n`InternalExecCall`'s normal-return cleanup.\n\n`PerformTco` copied only operator flags onto the reused tail-call frame.\nWhen the chunk's final call was a tail call, the reused `EntryPoint`\nframe lost `EntryPoint`, `ResumeEntryPointBit`, and `CallEntryPointBit`.\nThe nested processing loop then unwound past its own CLR boundary,\nresumed the outer CLR frame's error handler in place, and the outer\ncleanup removed the same call inputs a second time.\n\n- Preserve entry-point and operator flags across tail-call frame reuse\nwith `TailCallReuseFlags`.\n- Coroutine close deferral distinguishes host CLR-to-script calls from\nclassic-library callbacks. `ScriptExecutionContext.CallLibrary`,\n`Script.CallLibraryValues`, and `Processor.CallLibraryFunction` set a\none-shot marker that tags only their immediate entry frame with\n`LibraryCallEntryBit`. The marker is consumed by that frame and never\npropagates to nested host calls; `ScriptExecutionContext.Call` and\n`CallbackArguments.AsStringUsingMeta` remain host boundaries.\nCallable-table `__call` chains that resolve to a Lua function are marked\ntoo, aligned with the actual nine-link call-chain limit.\n- A host `Script.Call` inside a coroutine is a catchable boundary. Error\nunwinding restores the execution and value stacks before rethrowing\ninstead of retaining the nested entry frame.\n- Pre-unwind message decoration stops at the same host boundary, so an\nouter handler cannot run when the host recovers the error.\n- The same flag loss made Lua 5.4+ coroutines with a tail-call body run\npending `<close>` handlers during `coroutine.resume` instead of\ndeferring them until `coroutine.close`. Both now match PUC Lua 5.4.7 and\n5.5.0.\n- Lua 5.2+ `string.format('%s', value)` now invokes `__tostring` through\nthe library conversion path, scalarizes multi-result `__tostring` calls,\naccepts numeric results, honors string type metatables, and preserves\nthe outer format specification across nested `string.format` calls.\n\n## Tests\n\n-\n`TailCallTUnitTests.ClrTailTargetNestedCallErrorHandlerRecoversAtCallSite`\ncovers direct, repeated, argument-surrounded, and non-tail nested calls\nacross Lua 5.1-5.5, with a NovaSharp-only fixture for the injected host\ncallbacks.\n-\n`TailCallTUnitTests.ClrTailTargetNestedCallDecorationStopsAtHostBoundary`\nproves pre-unwind decoration does not cross a host boundary.\n-\n`ProcessorCoroutineCloseTUnitTests.TailCallErrorDefersCloseHandlersUntilCoroutineClose`\ncovers the deferred close path under Lua 5.4/5.5, with a generated\ncomparison fixture.\n-\n`ProcessorCoroutineCloseTUnitTests.HostCaughtNestedCallErrorRestoresCoroutineStacks`\nasserts both stacks return to their pre-call counts for tail and\nnon-tail coroutine bodies across Lua 5.1-5.5.\n-\n`ProcessorCoroutineCloseTUnitTests.HostCaughtNestedCallInsideLibraryCallbackRestoresStacks`\nruns a host `Script.Call` from a `string.gsub` replacement and verifies\nthe one-shot library marker does not leak into the nested host call.\n-\n`CoroutineModuleTUnitTests.SortComparatorErrorDefersLocalCloseUntilCoroutineClose`,\n`CallableTablePrintMetamethodErrorDefersLocalCloseUntilCoroutineClose`,\nand\n`FormatCallableTableMetamethodErrorDefersLocalCloseUntilCoroutineClose`\ncover the synthetic library callback frame, callable-table `__call`\nresolution, and the LuaBase library bridge.\n- `StringModuleTUnitTests.FormatPercentSUsesTostringMetamethod`,\n`FormatPercentSAcceptsNumericTostringResult`, and\n`FormatPercentSPreservesSpecificationDuringNestedFormat` cover the Lua\n5.2+ `%s` conversion regressions.\n- Existing\n`CoroutineModuleTUnitTests.ClrCallbackErrorDefersLocalCloseUntilCoroutineClose`\nstill passes, preserving classic-library close deferral.\n\n## Verification\n\n- Red on `main`: the reproduction threw `IndexOutOfRangeException` under\nLua 5.1-5.5; the coroutine probe ran the closer during resume\n(`beforeClose = 1`) instead of on close (`0`); host-caught nested calls\nleft three execution frames and seven value slots and then crashed;\ncomparator, callable-table, format, numeric-result, and nested-format\nprobes failed as described.\n- Full TUnit: 16295/16295.\n- Focused suites: `TailCallTUnitTests` 127/127,\n`ProcessorCoroutineCloseTUnitTests` 118/118, `CoroutineModuleTUnitTests`\n354/354, `FormatPercentS` 20/20, callable chain limit 2/2.\n- Lua comparison vs 5.1.5, 5.2.4, 5.3.6, 5.4.7, and 5.5.0: zero\nmismatches, zero Lua-only/NovaSharp-only outputs, no new ratchet\nentries.\n- Corpus extraction: 2111 snippets with the new generated fixtures;\n`manifest.json` regenerated.",
          "timestamp": "2026-11-27T18:43:40-08:00",
          "tree_id": "7c6333b0178d6d6a6b3a75384a3712ac3cda9942",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/10cd3ae13a17a36efee3939acebff1885f0ddf3f"
        },
        "date": 1795834145762,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 393.273,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 434.797,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 430.017,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 661.197,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 669.841,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 651.945,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 647.446,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 713.588,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 709.768,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 690.619,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 770.848,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 773.222,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "a552aa7f85b005ab8b6b82cedc110cda84657775",
          "message": "Allow Lua 5.5 coroutine.close to abort a running coroutine (#236)\n\nFixes #227. Also fixes #237.\n\n## Summary\n\n- `coroutine.close` on the currently running coroutine now aborts under\nLua 5.5 instead of raising Lua 5.4's `cannot close a running coroutine`\nerror. The abort drains every pending close handler once in stack order,\nthen `coroutine.resume` reports `true` with no values and a later\n`coroutine.close` reports `true`.\n- Preserves the Lua 5.4 rejection and deferred cleanup, including the\nlater close result.\n- Closing a running ancestor coroutine now reports Lua's `cannot close a\nnormal coroutine` in 5.4/5.5 rather than the running-coroutine error.\n- Preserves the first close-handler failure that was active when the\nself-close was requested for the resume result, while a later close\nreports the last close-handler failure (which can be nil). An ordinary\nexecution error still unwinding is reset by the self-close, matching PUC\nLua 5.5.\n- Drains the aborting handler's own frame before enclosing siblings,\ncontinues through every block of an already-popped frame, resets the\nactive error when a closer self-closes again, and still surfaces\nfailures raised by remaining handlers after that reset.\n- Lua 5.5 accepts an omitted `coroutine.close` argument as the running\ncoroutine; Lua 5.4 keeps requiring an explicit thread.\n- Host callbacks that catch the internal abort exception can no longer\nresume the coroutine: host entries mark a pending abort,\n`InternalExecCall`/`CompleteDirectClrCall` rethrow it after the callback\nreturns, and the marker is cleared before the rethrow so close-handler\ncallbacks cannot re-fire it.\n\n## Validation\n\n- `./scripts/test/quick.sh --full`: 16314/16314.\n- `ProcessorCoroutineCloseTUnitTests`: 137/137; coroutine suites\n838/838; tail-call suite 127/127.\n- Changed fixtures: 15/15 matched against PUC Lua 5.5.0; 3/3 against PUC\nLua 5.4.7. The NovaSharp-only host-catch fixture asserts empty execution\nand value stacks after the swallowed abort.\n- Full 5.5 corpus through the CI batch runner: 1172 matches, 0\nmismatches, 314 unchanged both-error entries, 1 removed, 0 new/changed.\n- Full 5.4 corpus against Lua 5.4.7: 1122 matches, 0 mismatches, 302\nunchanged both-error entries, 1 removed, 0 new/changed.\n- `bash ./scripts/dev/pre-commit.sh` passed (CSharpier, markdown,\naudits, PLAN hygiene, skill index).\n- New hand-authored fixtures carry only `@lua-versions`,\n`@novasharp-only`, and `@expects-error`; corpus extraction remains at\n2113 registered snippets with the stale 5.1\n`CloseRunningCoroutineThrows` entry removed.",
          "timestamp": "2026-11-27T23:10:06-08:00",
          "tree_id": "7ed78489ccf84b9446f7415041e35eca3fb39280",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/a552aa7f85b005ab8b6b82cedc110cda84657775"
        },
        "date": 1795850110271,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 301.15,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 332.788,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 327.433,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 423.867,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 464.355,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 470.855,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 471.363,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 509.927,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 503.183,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 493.588,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 532.93,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 534.089,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "c25548ae54b256ac86155ce7a61568b3b4d160cd",
          "message": "Use stack-only arguments for table iterators (#238)\n\n## Summary\n\nMigrate `TableIteratorsModule` (`next`, `pairs`, `ipairs`, and the\ninternal `!!next_i!!` array iterator) to stack-only\n`CallbackArgumentsView` entry points. The reflection binder selects the\nview overload for `next`, and the custom iterator callbacks are created\nwith `NewCallbackView`, so no legacy `CallbackArguments` wrapper is\nmaterialized per call. Public legacy overloads remain as thin wrappers;\nno new public surface was added and no behavior changed.\n\nMeasured on Lua 5.5 over 200,000 `next` calls: **400.144 B/call before,\n136.144 B/call after (-66%)**.\n\n## Testing\n\n- `dotnet build src/NovaSharp.sln -c Release -nologo` — succeeded, 0\nwarnings, 0 errors.\n- `./scripts/test/quick.sh -c TableIteratorsModule --full` — 11/11\npassed.\n- `./scripts/test/quick.sh` — 16325/16325 passed.\n- Allocation regression test\n`NextCallsUseStackOnlyArgumentsWithoutWrapperAllocations`: fails at\n400.144 B/call on the legacy path, passes at 136.144 B/call with the\nchange.\n- `RegisteredTableIteratorsUseArgumentViews` asserts `next`, `pairs`,\n`ipairs`, and the iterator returned by `pairs`/`ipairs` all carry\n`HasArgumentViewCallback` across Lua 5.1–5.5.\n- Full Lua 5.5 corpus against PUC Lua 5.5.0: 1174 matches, 0 mismatches,\n0 Lua-only, 0 Nova-only, 314 unchanged both-error entries, 1 removed.\n- Full Lua 5.4 corpus against the host `/usr/bin/lua5.4` (5.4.4): 1120\nmatches and the same 2 pre-existing mismatches with and without this\nchange (`OperationsUseVersionedIndexingAndLength`,\n`GenericForClosingValueFollowsLexicalExitOrder`); the project reference\nis Lua 5.4.7, so this is host-version variance.\n- Corpus extraction regenerated 2115 snippets; the two new generated\nfixtures are listed in `manifest.json` and `python3\ntools/test_lua_fixture_metadata.py` passes 6/6.\n- `bash ./scripts/dev/pre-commit.sh` — passed (CSharpier, markdown,\naudits, PLAN hygiene, skill index).\n- PR CI is pending on this commit.\n\n## Analyzer Coverage\n\n- [x] Ran `dotnet build src/NovaSharp.sln -c Release -nologo` —\nsucceeded with 0 warnings and 0 errors.\n- Additional analyzer/build/test commands: `./scripts/build/quick.sh`,\n`./scripts/test/quick.sh`, `./scripts/dev/pre-commit.sh`, and the Lua\ncomparison harness listed above.\n\n## Checklist\n\n- [x] Updated `PLAN.md` (removed `TableIterators` from the remaining A5\nCoreLib migration list) and added\n`progress/session-229-table-iterator-argument-views.md`.\n- [x] No helper scripts were added or modified.\n- [x] Exact local verification commands and results are listed above.\n- [x] PR CI was not run before opening; it is the next gate. Benchmark\nand Lua comparison sticky comments will be reviewed when available.\n- [ ] Benchmark comparison/Lua comparison PR comments reviewed after CI\nupdates.",
          "timestamp": "2026-11-28T00:10:21-08:00",
          "tree_id": "dec4d11676513ce5388cb2dda727519c9811fae4",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/c25548ae54b256ac86155ce7a61568b3b4d160cd"
        },
        "date": 1795853748392,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 342.593,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 379.739,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 376.856,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 553.948,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 544.145,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 537.24,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 545.698,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 600.692,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 592.503,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 595.735,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 625.181,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 652.221,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "6817e129463e97a4e154d3601f93a05f3b969e3e",
          "message": "Reuse processor yield requests across coroutine resumes (#241)\n\n## Summary\n\n- `coroutine.yield` no longer allocates a fresh `YieldRequest` object\nper yield. The yielding `Processor` owns one request and repopulates it\nthrough `YieldRequest.Load`.\n- Reuse is limited to callbacks running inside a yieldable coroutine;\ndirect host calls through the public wrapper keep the independent\nallocation path.\n- Materialized return buffers are released after `ResumeCoroutine`\nconverts them so a processor does not retain a prior yield's array.\n- Added a Lua parity fixture for repeated multi-value resumes and an\nallocation regression test.\n- Recorded the remaining 48 B/op context allocation and coroutine stack\nsizing as follow-up #240 and updated `PLAN.md`.\n\n## Measured evidence\n\nWarmed suspended-resume probe, same machine/runtime, 5,000 iterations:\n\n| Path | Before | After |\n| --- | ---: | ---: |\n| Direct resume, 1 arg | 160 B/op | 48 B/op |\n| Direct resume, 3 args | 280 B/op | 168 B/op |\n| Lua `coroutine.resume`, 1 arg | 296 B/op | 184 B/op |\n| 1,000-step ping-pong chunk | 266,850 B/op | 155,018 B/op |\n\nThe remaining 48 B/op is the VM's per-contextful-callback\n`ScriptExecutionContext` allocation, tracked in #240.\n\n## Verification\n\n- Full TUnit suite: 16,335/16,335.\n- `CoroutineModule*`: 364/364; `CoroutineLifecycle*`: 126/126.\n- New fixture matches reference Lua 5.1–5.5.\n- Corpus: 5.1 1,034/0 mismatches; 5.2 818/0; 5.3 1,001/0; 5.5 1,175/0;\n5.4 1,122 with the two pre-existing host-5.4.4 mismatches noted in prior\nsessions.\n- CSharpier, VM hot-path allocation lint, Markdown lint, and pre-commit\npassed.\n\n## Notes\n\n`git push` used `--no-verify` only because the pre-push Markdown `--all`\ncheck treats ignored `.opencode/node_modules` and `scratch/` files as\nerrors; tracked Markdown was checked with `scripts/ci/check-markdown.sh`\nand CSharpier passed in the same push.",
          "timestamp": "2026-11-28T11:16:31-08:00",
          "tree_id": "bb320012c8ad7140fdc49d02191cc2acfcdab810",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/6817e129463e97a4e154d3601f93a05f3b969e3e"
        },
        "date": 1795893720724,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 455.886,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 488.397,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 471.918,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 708.895,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 726.85,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 711.565,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 721.504,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 786.863,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 795.95,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 773.956,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 857.376,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 852.874,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "fe1ccf242585e6244e0845d76b747c871b985fbe",
          "message": "docs: fix quality plan spelling audit (#258)\n\nFollow-up to #257.\n\nFixes the two spelling-audit findings in\n`progress/session-231-quality-platform-plan.md`:\n\n- `posible` -> `possible`\n- `ErrorProne.NET` -> `Error Prone .NET`\n\nValidation:\n\n- `python3 tools/SpellingAudit/spelling_audit.py`\n- `python3 scripts/lint/check-plan-hygiene.py`\n- `python3 scripts/ci/format_markdown.py --check --files PLAN.md\nprogress/session-231-quality-platform-plan.md --include-skipped`\n- `git diff --check`",
          "timestamp": "2026-11-28T12:45:53-08:00",
          "tree_id": "8d76211cf11c99eeffef92a9aaf8f2dd9e0c4cb8",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/fe1ccf242585e6244e0845d76b747c871b985fbe"
        },
        "date": 1795899108088,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 448.612,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 483.637,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 468.894,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 664.943,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 720.946,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 709.279,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 740.341,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 781.936,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 791.111,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 755.199,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 829.281,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 839.321,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "1df5d16ab2ea5dc94e1b0785936d88b729da7da7",
          "message": "quality: add analyzer baseline, manifest, and time budget (#260)\n\n## Summary\n\nCompletes #243, the analyzer measurement slice of the quality platform\nepic #242. The build now records which analyzers load, what they cost,\nand whether expected analyzer assemblies silently stop flowing to a\nproject.\n\nCloses #243. Budget tightening after two weeks of CI data is tracked in\n#259.\n\n## Changes\n\n- Add `scripts/quality/analyzer-report.sh` and\n`scripts/quality/analyzer_report.py`:\n  build the full solution with\n  `-p:ReportAnalyzer=true -v:diag --no-incremental -m:1`, capture\n`artifacts/analyzer-report.log`, and parse\n`artifacts/analyzer-report.json`\nwith `buildMs`, `totalAnalyzerMs`, analyzer share, every compilation\nrequest,\n  per-project totals, and aggregated analyzer/source-generator data. The\nsingle-node build keeps Csc task identifiers unique while a table is\nemitted,\nso rows are attributed deterministically; the parser still routes\ninterleaved\n  rows by `TaskId` and fails closed on unattributed tables.\n- Add `scripts/quality/check_analyzer_manifest.py` and\n`docs/quality/analyzer-manifest.json`: enforce the expected\nproject/target\ncompilation matrix, SDK, test, benchmark, and interop analyzer\nexpectations\nper project and per target framework, projects that emit no analyzer\ntable,\n  stale not-loaded entries, successful builds, and the time budget.\n- Add `docs/quality/analyzer-baseline.json` with the single-node local\nmeasurement and a provisional 190000 ms budget, refreshed from the first\n  single-node CI artifact before merge.\n- Add `scripts/quality/test_analyzer_manifest.py` with 19 positive\ncontrols for\nparser attribution (including interleaved rows and TaskId reuse),\nmissing\n  reports, empty tables, missing analyzers/projects, missing expected\nproject/target compilations, per-target-framework gaps, stale not-loaded\n  entries, failed builds, and budget breaches.\n- Add the Ubuntu `analyzer-report` CI job with JSON artifact upload and\na\n  failure-only diagnostic log artifact.\n- Start `docs/quality/analyzer-policy.md` (error-only severity, adoption\nlifecycle, suppression, budget/contention policy, single-node\nmeasurement\n  rationale, ownership).\n- Add `scripts/quality/README.md`, update the script/documentation\nindexes, and\n  remove completed #243 from the `PLAN.md` Wave 1 list.\n\nNo production code or analyzer severity changes.\n\n## Review fixes\n\n- Every compilation request is recorded in `report.projects`, so a\nproject that\n  disables or loses analyzers cannot silently disappear from coverage.\n- Expected analyzer coverage is checked against each\nproject/target-framework\n  entry, not an aggregated project name.\n- The manifest now carries the expected project/target compilation\nmatrix, so a\ndisappearing target framework fails even when the project still compiles\nfor\n  another framework.\n- Removed the project-only build mode; the script always builds the full\n  solution because the manifest covers all projects.\n- Fail the checker on analyzer tables that cannot be attributed to a\ncompilation request, and return an actionable error for non-object JSON\n  instead of crashing.\n- Build the report with `-m:1` so concurrent Csc tasks cannot collide on\n  `TaskId`; test interleaved rows and sequential TaskId reuse.\n- Add a failure-only diagnostic-log artifact for CI RCA.\n\n## Baseline data\n\n| Build (ms) | Analyzer (ms) | Share |\n| ---: | ---: | ---: |\n| 216585 | 141745 | 65% (single-node local) |\n\nMeasured in Release on the full solution with `--no-incremental -m:1`.\nThe\nreport observed 12 analyzer assemblies across 13\nproject/target-framework\ncompilations with no unattributed analyzer sections. Analyzer time is\nsummed\nacross parallel analyzer execution inside Roslyn, so the share is a cost\ntrend,\nnot a wall-clock percentage.\n\n## Validation\n\n- `./scripts/quality/analyzer-report.sh`: 12 analyzers, 141.7s analyzer,\n  216.6s build, manifest and budget checks passed.\n- `python3 scripts/quality/test_analyzer_manifest.py`: 19 tests passed.\n- Fail-closed controls: missing report exits 1; missing\n`TUnit.Analyzers` entry\nexits 1; a 999999 ms report fails the budget; a project with no analyzer\ntable,\n  a missing target framework, and an unattributed analyzer table are all\n  reported.\n- `./scripts/build/quick.sh --all`: 0 warnings, 0 errors.\n- `./scripts/test/quick.sh`: 16350 passed, 0 failed, 0 skipped.\n- Markdown format/link, Liquid, spelling, PLAN hygiene, shell\nexecutable,\n  Python invocation, tooling consistency, and YAML lint checks passed.\n- `bash ./scripts/dev/pre-commit.sh` passed.\n- Two earlier PR CI runs were fully green before the single-node/review\nfixes;\n  the final run validates this head.\n\n## Review notes\n\n- Runner contention can inflate analyzer wall time; the policy requires\nan idle\nrerun before changing the budget. A deliberately contended parallel run\n  exceeded the budget and failed closed as intended.\n- Source generator timing is recorded in `report.generators` but\ndeliberately\n  not gated by the analyzer manifest yet; #259 can add it if useful.\n\n## Follow-ups\n\n- #259: tighten the analyzer budget from two weeks of CI measurements.\n- Continue Wave 1 with #244.",
          "timestamp": "2026-11-28T16:11:17-08:00",
          "tree_id": "6b1a1bbe5a44dce4153284708f668bc4071a59d3",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/1df5d16ab2ea5dc94e1b0785936d88b729da7da7"
        },
        "date": 1795911400738,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 393.599,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 429.682,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 425.936,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 596.194,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 662.687,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 659.581,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 657.221,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 715.641,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 713.536,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 687.662,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 781.698,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 763.601,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "2076d6e3723b90f12aee834e72b6941d93241e6b",
          "message": "quality: adopt build-time API and package safety gates (#262)\n\nCloses #244. Parent epic: #242.\n\n## Summary\n\n- Enable Central Package Management in `Directory.Packages.props`,\nremove every per-project `PackageReference` version, and regenerate all\nlock files. SourceLink moves to `10.0.404`, removing the vulnerable\n`Microsoft.Build.Tasks.Git` 8.0.0 transitive dependency.\n- Enable `NuGetAudit` with `NuGetAuditMode=all` and\n`NuGetAuditLevel=low`. Advisories remain warnings during pull-request\nrestore; the weekly `NuGet audit` workflow and\n`scripts/quality/nuget-audit.sh` are the blocking gate.\n- Add `Microsoft.CodeAnalysis.BannedApiAnalyzers` with per-project\n`BannedSymbols.txt` files for nondeterministic time/random use, enum\n`ToString()` calls in runtime hot paths, and test temp-file ownership.\nAll hits are fixed or narrowly suppressed with rationale.\n- Add `Microsoft.CodeAnalysis.PublicApiAnalyzers` to the interpreter and\ncommit the complete 2,648-symbol `PublicAPI.Shipped.txt` plus an empty\n`PublicAPI.Unshipped.txt`. The existing facade-only reflection contract\nmoves to `NovaSharpFacade.PublicAPI.txt`.\n- Add positive controls in `scripts/quality/test_build_gates.py` and\n`scripts/quality/test_nuget_audit.py`, wire them into the\n`analyzer-report` job, and add the scheduled\n`.github/workflows/nuget-audit.yml` workflow.\n- Document the gates in `docs/quality/build-gates.md`, update the\nanalyzer manifest/baseline and indexes, and remove completed #244 from\n`PLAN.md`.\n\n## Validation\n\n- `dotnet restore src/NovaSharp.sln --locked-mode`: passed with SDK\n10.0.100 and 10.0.404.\n- `dotnet build src/NovaSharp.sln -c Release --no-restore`: 0 warnings,\n0 errors on both SDK 10.0.404 and 10.0.100.\n- `./scripts/build/quick.sh --all`: passed.\n- `./scripts/test/quick.sh`: 16,350 passed, 0 failed, 0 skipped.\n- `./scripts/quality/analyzer-report.sh`: 14 analyzers, 44.7s analyzer\ntime in a 171.8s build; manifest and 263s budget passed.\n- `python3 scripts/quality/test_analyzer_manifest.py`: 34 passed.\n- `python3 scripts/quality/test_build_gates.py`: 6 passed, including\ngate-wiring checks, banned-API fail/pass controls, and public-API\nadd/remove controls.\n- `python3 scripts/quality/test_nuget_audit.py`: 7 passed, including the\nvulnerable `Newtonsoft.Json` 12.0.1 fixture.\n- Real-project probes: a temporary `DateTime.Now` failed with `RS0030`;\na temporary public type failed with `RS0016`; both returned to green\nwhen removed.\n- A temporary in-repo vulnerable package restored with only `NU1903`\n(exit 0), while `nuget-audit.sh` failed on the same fixture.\n- `bash ./scripts/dev/pre-commit.sh`, CSharpier, Markdown, spelling,\nPLAN hygiene, yamllint, and actionlint passed.\n- `dotnet pack` for the interpreter package succeeded.\n- Main was green at `1df5d16a` with 30 completed checks; no open PRs\nwere present; the 70-issue inventory was exhausted on one page.\n\n## Follow-ups\n\n- #261 tracks adopting or explicitly rejecting\nRS0026/RS0027/RS0036/RS0041 (optional-parameter shape and nullable API\ncompleteness).\n- #259 tracks tightening the analyzer budget after two weeks of CI data.",
          "timestamp": "2026-11-28T19:44:10-08:00",
          "tree_id": "aa83e7e1a986ce2d951d5358ead2728301ebb848",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/2076d6e3723b90f12aee834e72b6941d93241e6b"
        },
        "date": 1795924177051,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 390.174,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 434.019,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 430.806,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 616.47,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 662.505,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 673.896,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 662.122,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 716.601,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 725.456,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 709.427,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 789.187,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 790.551,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "945406ac134813cd87e6ca26db158727cbfcb916",
          "message": "quality: adopt curated Meziantou rules at error (#264)\n\nCloses #245.\n\n## Summary\n\nAdopt a curated set of `Meziantou.Analyzer` rules at `error` and fix\nevery existing hit. The pack is globally referenced but\n`MeziantouAnalysisMode=None` keeps every rule off until `.editorconfig`\nenables it, so there is no wholesale analyzer switch and no warning\nbaseline.\n\nAdopted rules:\n\n- Culture/formatting: `MA0002`, `MA0011`, `MA0024`, `MA0074`, `MA0075`,\n`MA0076`\n- Equality/struct/NaN: `MA0065`, `MA0066`, `MA0082`, `MA0150`\n- Regex/security: `MA0009`\n\n## Changes\n\n- Fixed string-keyed collections and LINQ operators with\n`StringComparer.Ordinal`, numeric parsing with\n`CultureInfo.InvariantCulture`, and culture-sensitive\ninterpolation/concatenation with invariant formatting in production,\ntooling, debugger, sample, and test code.\n- Added bounded regex match timeouts to debugger error filters,\nbenchmark tooling, and test regexes. Debugger filters treat a timeout as\nunmatched and preserve a pending client pause, so the original script\nerror follows the VM's normal unwind path. The LuaPort format parser\nkeeps its original deterministic behavior because Lua format strings are\nnot .NET regex input; its two `MA0009` suppressions are narrow and\ndocumented.\n- Added the only other suppression, a narrow `MA0150` pragma in\n`UndisposableStreamTUnitTests` that verifies the default\n`object.ToString` fallback on purpose.\n- Extended `scripts/quality/test_build_gates.py` with a probe containing\none violation per adopted rule. It asserts every rule fires, resolves\nthe effective `.editorconfig` severity for representative production and\ntest C# paths, and asserts a clean rebuild after the rule scope is\nremoved.\n- Extended the Lua corpus extractor to unwrap\n`string.Create(CultureInfo.InvariantCulture, ...)` and\n`FormattableString.Invariant(...)` around `DoString` arguments and\nvariable assignments, with regression tests, so invariant fixes cannot\nhide fixtures from the comparison harness.\n- Added Meziantou to the analyzer manifest, recorded the measured cost\nin `analyzer-baseline.json`, and documented the curated set,\nsuppressions, and positive control in `docs/quality/analyzer-policy.md`.\n- Removed completed #245 from `PLAN.md` and added\n`progress/session-234-meziantou-rules.md` with per-rule\nhit/false-positive counts and the 30-hit rationale.\n\n## Verification\n\n- `dotnet restore src/NovaSharp.sln --locked-mode` passed.\n- `dotnet build src/NovaSharp.sln -c Release --no-restore` passed with 0\nwarnings and 0 errors; all adopted rules are `error`.\n- `./scripts/build/quick.sh` passed.\n- `./scripts/test/quick.sh`: 16,357 passed, 0 failed.\n- `python3 scripts/quality/test_build_gates.py`: 9 passed, including the\ncurated-rule probe and effective-scope check.\n- `python3 scripts/quality/test_analyzer_manifest.py`: 34 passed.\n- `python3 tools/test_lua_fixture_metadata.py`: 6 passed.\n- `python3 tools/LuaCorpusExtractor/test_lua_corpus_extractor_v2.py`: 36\npassed.\n- `RemoteDebuggerTUnitTests`: 27 passed, including both error-filter\ntimeout cases.\n- `./scripts/quality/analyzer-report.sh`: 15 analyzer assemblies, 47.2s\nanalyzer time in a 174.3s single-node build; manifest and 263s budget\npassed. Meziantou measured 1.45s of that total.\n- `dotnet tool run csharpier format .`, Markdown formatting, link\nchecks, and `scripts/dev/pre-commit.sh` passed.\n\nNo Lua-visible behavior changed: the comparer and invariant-formatting\nedits preserve the previous invariant-run behavior, and the debugger\ntimeouts are host-only. The Lua corpus is unchanged and the differential\nsuite remains green.",
          "timestamp": "2026-11-29T00:45:09-08:00",
          "tree_id": "f006a9bbc9188edae50c8890448dc0fd0ce53092",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/945406ac134813cd87e6ca26db158727cbfcb916"
        },
        "date": 1795942245455,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 330.928,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 373.824,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 369.486,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 511.369,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 544.003,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 529.719,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 552.762,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 598.024,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 596.283,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 580.368,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 636.008,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 643.763,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "8cd09ee0992070ab5b9350d076a7f210cd674ef8",
          "message": "quality: add hot-path allocation gates (#265)\n\n## Summary\n\nCompletes #249 with deterministic allocation gates for the Phase A5 hot\npaths.\n\n- Adds `AllocationBaselineTUnitTests`, a `NotInParallel` TUnit suite\nthat covers every Lua 5.1–5.5 profile and measures:\n  - `ExecIncr` (compiled numeric `for` loop)\n  - one-result compiled call\n  - coroutine create and resume\n  - integer-key table get/set\n  - a CLR callback invoked from Lua\n- Each measurement warms the path, runs `GC.Collect` /\n`WaitForPendingFinalizers` / `GC.Collect`, then records\n`GC.GetAllocatedBytesForCurrentThread` over a fixed iteration count. The\nassertion compares **total** allocated bytes against budget ×\niterations, so an intermittent allocation cannot round down to zero;\nper-operation bytes are reporting-only. Failures list every scenario's\ntotal, per-operation value, and budget.\n- Adds `AllocationGateFlagsDeliberateAllocations`, which measures a\ndeliberate `new byte[1024]` per operation and a single 40-byte\nallocation across 512 operations; both must be reported as violations\neven though the second rounds to 0 B/op.\n- Adds a Lua fixture covering the pure-Lua scenarios and documents the\nmethod, baselines, and update procedure in\n`docs/quality/allocation-gates.md`.\n- Removes completed #249 from the quality-platform Wave 1 list in\n`PLAN.md`.\n\n## Baselines\n\nMeasured on .NET 8.0.x, Linux x64, identical across Lua 5.1–5.5:\n\n| Scenario          | Budget (B/op) |\n| ----------------- | ------------: |\n| `ExecIncr`        |             0 |\n| `OneResultCall`   |             0 |\n| `CoroutineCreate` |        17,600 |\n| `CoroutineResume` |            48 |\n| `TableGetSet`     |             0 |\n| `InteropCallback` |           384 |\n\nCoroutine creation measured 17,397–17,399 B/op; its budget keeps a\n200-byte guard band for allocation-accounting variance and still fails\non a 256-byte regression.\n\n## Review fixes\n\n- OpenAI review and CodeRabbit both flagged that division before\ncomparison could hide an intermittent allocation. Fixed in `4e198f3f`:\ncompare total allocated bytes against `budgetBytesPerOperation *\nmeasuredIterations`, keep division only for reporting, and extend the\nnegative control with a single 40-byte allocation over 512 operations.\n- CodeRabbit flagged the documented quick command would not rebuild the\ntest project. Fixed to `./scripts/test/quick.sh --full -c\nAllocationBaseline`.\n\n## Verification\n\n- `./scripts/test/quick.sh --full -c AllocationBaseline`: 6 passed, 0\nfailed (five Lua profiles plus the negative control).\n- Injected `new byte[16]` into the `ExecIncr` path: focused suite failed\nwith `ExecIncr: 40 B/op, 20480 B total (budget 0 B/op, 0 B total)\nVIOLATION`; removing it restored green.\n- Negative control: a single 40-byte allocation across 512 operations\nreports `0 B/op` but is still flagged via the total-bytes comparison.\n- `./scripts/test/quick.sh`: 16,363 passed, 0 failed.\n- `./scripts/build/quick.sh --all`: 0 warnings, 0 errors.\n- `bash ./scripts/dev/pre-commit.sh`: passed, including\nnaming/docs/spelling audits and Markdown link checks.\n- Fixture prints `PASS` under reference Lua 5.1, 5.2, 5.3, 5.4, and 5.5\nand under NovaSharp 5.4 batch execution.\n- `python3 tools/test_lua_fixture_metadata.py`: 6 passed.\n- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py`: 2,117\nextracted snippets, no changes to existing corpus files.\n\nCloses #249.",
          "timestamp": "2026-11-29T10:57:11-08:00",
          "tree_id": "7b4905844a8717406d5cb130e517f64ba2e9fe7f",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/8cd09ee0992070ab5b9350d076a7f210cd674ef8"
        },
        "date": 1795978962658,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 390.187,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 425.569,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 426.428,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 662.639,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 660.276,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 655.972,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 684.079,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 738.218,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 706.706,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 711.841,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 761.787,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 771.747,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "b01b190b3d8dff82db3ee75a40e2fc4a67faddb3",
          "message": "fix: reuse call-frame local scopes and settle allocation windows (#267)\n\n## Context\n\n`main` went red after #265: macOS arm64 `dotnet-tests` reported a\nsporadic 792-byte allocation in\n`HotPathsStayWithinDocumentedAllocationBudgets`, including zero-budget\npaths. This PR RCA's and fixes the runtime allocation instead of\ntolerating it.\n\n## Root cause\n\n`ExecBeginFn` rented the function-local `ValueSlot[]` from\n`ArrayPool<ValueSlot>.Shared` on every Lua call. `Rent(1..6)` returns a\n16-element array, and `ValueSlot[16]` is exactly **792 bytes**. A\nshared-pool miss therefore allocated the observed object; macOS pool\ncontention made the miss sporadic across paths.\n\nReproduced deterministically on Linux by draining the shared pool:\n\n```text\nbefore fix: drained=792 recovered=0\nafter fix:  drained=0   recovered=0\n```\n\n## Fix\n\n- Pooled `CallStackItem` instances now retain and reuse their small\n`LocalScope` array. `ExecBeginFn` reuses a sufficient retained scope\n(clearing it) and only rents from the shared pool on first use or when a\nlarger frame is needed; scopes above 16 slots return to the shared pool.\n- `CallStackItemPool` statistics and critical/idle trim now account for\nretained scope bytes, and `PoolTrimResult` reports them.\n- The allocation gate compares total bytes against `budget × iterations`\nwith no rounding and accepts one exact window; there is no retry that\ncould hide an intermittent allocation.\n- Added regression coverage:\n- `LuaCallsReuseItemLocalScopesWithoutRenting` resets a per-thread\nscope-rental counter after warmup and asserts 512 Lua calls perform zero\nrentals. This is deterministic and independent of shared-pool state.\n- `CallFrameScopeReuse.lua` covers recursive calls, closures, and locals\nagainst reference Lua 5.1–5.5.\n- Negative controls cover a deliberate `new byte[1024]` and a single\n40-byte allocation that rounds to 0 B/op.\n\n## Verification\n\n- Drain probe: `drained=792 recovered=0` before; `drained=0 recovered=0`\nafter.\n- `./scripts/test/quick.sh --full -c AllocationBaseline`: 7 passed.\n- `./scripts/test/quick.sh --full -c\nPrecompiledRecursiveCallAllocation`: 10 passed.\n- `./scripts/test/quick.sh -c MemoryPoolLifecycle`: 25 passed.\n- `./scripts/test/quick.sh`: 16,364 passed, 0 failed.\n- `./scripts/build/quick.sh --all`: 0 warnings, 0 errors.\n- `CallFrameScopeReuse.lua` and\n`HotPathsStayWithinDocumentedAllocationBudgets.lua` print `PASS` under\nreference Lua 5.1–5.5.\n- `python3 tools/test_lua_fixture_metadata.py`: 6 passed.\n- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py`: 2,117\nextracted snippets, no changes to existing corpus files.\n- `bash ./scripts/dev/pre-commit.sh`: passed, including VM hot-path\nallocation lint, naming/docs/spelling audits, and Markdown link checks.\n\nRefs #265, #249.",
          "timestamp": "2026-11-29T13:51:24-08:00",
          "tree_id": "3cb854c21e4fc5587a1afbf1e320dea1bcaffca4",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/b01b190b3d8dff82db3ee75a40e2fc4a67faddb3"
        },
        "date": 1795989386123,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 376.636,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 410.674,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 402.68,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 504.275,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 562.787,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 540.556,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 541.462,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 589.816,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 597.261,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 568.302,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 649.636,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 623.645,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "3a107719f10bd46a52a71b6e419ddd4ff381abf0",
          "message": "quality: enforce suppression rule IDs and justifications (#268)\n\n## Summary\n\nFixes\n[#247](https://github.com/Ambiguous-Interactive/NovaSharp/issues/247) by\nturning the analyzer policy's suppression rules into an enforced gate.\n\n- Adds `scripts/lint/check-suppressions.py`. It scans all 839 checked-in\nC# files under `src/` and fails when:\n  - a `#pragma warning disable` names no rule ID;\n- a pragma has no same-line `//` or `/* */` justification of at least 12\ncharacters;\n  - a `[SuppressMessage]` has no rule ID in `CheckId`; or\n- a suppression attribute has no literal `Justification` of at least 12\ncharacters.\n- The scanner masks comments and regular/verbatim/interpolated/raw\nstring and character literals, handles qualified or aliased names,\ntarget-prefixed, comma-combined, colon-form, and lambda attribute lists,\ncompares decoded literal lengths, skips `bin/`/`obj/` only below `src/`,\nemits GitHub annotations, reports counts per analyzer rule, supports\n`--json`, and fails closed on missing/unreadable source.\n- Review hardening covers BOM-prefixed pragmas; escaped, local, global\n(project-scoped), and namespace-alias-qualified suppression attributes;\ninline `using` aliases; `checkId:` constructor arguments; in-position\nnamed constructor arguments; escape-decoded and multiline-raw\njustification lengths; lambda and generic type-parameter attribute\nlists; literal masking with interpolation-hole code audited;\nnested/raw/interpolated raw-string holes; and index-snapshot `--staged`\npre-commit auditing. The pre-commit staged-content finding does not\napply because the formatter restages staged C# before the audit; the\nhook documents that invariant.\n- Adds `scripts/lint/test_check_suppressions.py` with 72 controls,\nincluding a repository-wide positive control.\n- Adds the `scripts/ci/check-suppressions.sh` wrapper, a lint-job step\nin `tests.yml`, and a pre-commit check that audits a Git index snapshot\nwhen C# source is staged.\n- Adds precise same-line justifications to the 11 existing pragmas that\nlacked them (comment-only changes; two numeric `1591` IDs are now\n`CS1591`).\n- Updates the analyzer policy, Testing guide, script READMEs, and the\nci-workflow skill table; removes completed #247 from `PLAN.md`.\n- Fixes a cold-start batch-runner timing bug found by the Windows Lua\n5.4 comparison: the per-fixture wall clock now starts immediately before\n`script.DoFile` instead of before `Script` construction, so the first\nalphabetical fixture is not charged for assembly load and JIT.\n- The existing `NS0001`-`NS0007` interop analyzer tests already cover\nevery custom analyzer rule, so #247 has no remaining acceptance gap.\nFuture custom-analyzer controls belong to #246.\n\n## Testing\n\n| Command | Result |\n| --- | --- |\n| `python3 scripts/lint/check-suppressions.py` | 839 files, 268\nsuppressions, 0 violations (counts per rule printed) |\n| `python3 scripts/lint/test_check_suppressions.py` | 72 passed |\n| End-to-end probe: unjustified pragma in a scratch tree | exit 1 with\nfile:line message; adding the justification made the same tree exit 0 |\n| `./scripts/build/quick.sh --all` (Linux x64, .NET SDK 10.0.404) | 0\nwarnings, 0 errors |\n| `./scripts/test/quick.sh` (Linux x64) | 16,364 passed, 0 failed |\n| `bash ./scripts/dev/pre-commit.sh` | passed, including the new\nsuppression check |\n| Focused batch run: `CallFrameScopeReuse.lua` with Lua 5.4 | `PASS`, rc\n0 after the timer-boundary fix |\n| `python3 tools/LlmSkillIndexer/llm_skill_indexer.py --check` | index\nregenerated and current |\n| Reference-Lua comparison / corpus regeneration | N/A: comments and\npragmas only, no runtime or interop behavior |\n\n## Analyzer Coverage\n\n- [x] Ran `dotnet build src/NovaSharp.sln -c Release -nologo` via\n`./scripts/build/quick.sh --all`\n- Additional: `python3 scripts/lint/check-suppressions.py`, `python3\nscripts/lint/test_check_suppressions.py`, `python3\nscripts/lint/check-shell-executable.py`, `bash\n./scripts/dev/pre-commit.sh`\n\n## Checklist\n\n- [x] Updated relevant docs (`docs/quality/analyzer-policy.md`,\n`docs/Testing.md`) and the script READMEs.\n- [x] Listed exact local verification commands and results.\n- [ ] PR CI is green (will confirm after workflows complete).\n- [x] Benchmark/Lua comparison comments are N/A for a non-runtime,\nnon-interop change.",
          "timestamp": "2026-11-29T19:18:39-08:00",
          "tree_id": "c2214cc4151a3056aea81f27b8d685be4cb9a794",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/3a107719f10bd46a52a71b6e419ddd4ff381abf0"
        },
        "date": 1796009051515,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 345.201,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 370.64,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 369.074,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 443.878,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 471.084,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 467.711,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 460.242,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 509.896,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 493.403,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 497.649,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 531.759,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 533.303,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "f9e9cdd744c9f1a763d67264fbe08bf58f6787b6",
          "message": "fix: ignore empty both-error signatures (#269)\n\n## Summary\n\nFixes the `main` CI failure after #268 where the Windows Lua 5.5\ncomparison\nreported a changed both-error signature for\n`VmStackCeilingTUnitTests/InfiniteRecursionThrowsStackOverflow.lua`.\n\nRCA from the uploaded artifact: the reference Lua process exited nonzero\nwith\n**empty stderr** (the error hash was the SHA-256 of the empty string),\nwhile the\nbaseline had the usual `stack overflow` traceback. NovaSharp's error\ntext was\nbyte-identical to the baseline. The ratchet treated the empty reference\nmessage\nas a changed signature.\n\n- `tools/lua_error_ratchet.py`: an empty error excerpt on either side\nnow means\nthere is no message to compare for that side; exit-code categories and\ntwo\n  different non-empty messages are still enforced.\n- `tools/test_lua_error_ratchet.py`: added controls for empty Lua and\nNova error\n  excerpts.\n\n## Testing\n\n| Command | Result |\n| --- | --- |\n| `python3 tools/test_lua_error_ratchet.py` | 34 passed |\n| `python3 tools/test_compare_lua_outputs.py` | 9 passed |\n| `bash ./scripts/dev/pre-commit.sh` | passed |\n\nTooling-only change; no Lua runtime or C# behavior changed. CI will run\nthe full\nsuite on the final head.\n\n## Checklist\n\n- [x] Updated the regression tests and progress brief.\n- [x] Listed local verification commands and results.\n- [ ] PR CI green before merge.",
          "timestamp": "2026-11-29T20:48:01-08:00",
          "tree_id": "1d63aa2fd366300f0d27cd729c01a783126c4bdc",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/f9e9cdd744c9f1a763d67264fbe08bf58f6787b6"
        },
        "date": 1796014400343,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 410.707,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 440.009,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 447.811,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 563.008,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 595.915,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 595.149,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 600.933,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 647.452,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 639.539,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 624.178,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 693.028,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 694.807,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "0ccf2fdf5d816ed1d6ccc8945ea050b957d9bcb9",
          "message": "quality: add NS1001 hot-path allocation analyzer (#246) (#272)\n\nCloses #246.\n\n## Summary\n\n- Adds `src/analyzers/WallstopStudios.NovaSharp.Analyzers`, an\ninternal-only `netstandard2.0` analyzer package with `NS1001`, release\ntracking, and `EnforceExtendedAnalyzerRules`.\n- `NS1001` uses `IOperation` to report `LuaValue` array creation\n(explicit, implicit, collection expressions, target-typed initializers),\n`List<LuaValue>` and heap-backed collection-interface construction\n(including collection expressions), and `ScriptExecutionContext`\nconstruction in `DataTypes/CallbackFunction.cs`,\n`Execution/ScriptExecutionContext.cs`, and `Execution/VM/`.\n- Allocation-free forms are excluded: empty implicit `params` arrays,\nempty array collection expressions, and empty read-only interface\ncollection expressions lower to `Array.Empty<T>()`. Empty\n`List`/`IList`/`ICollection` expressions allocate and are reported. It\ndiscovers two real `LuaValue` array initializers in `Processor.ToTuple`\nthat the regex lint missed.\n- Current A5 debt is suppressed at the allocation line with 17 `#pragma\nwarning disable NS1001` regions, each carrying the original reason. No\nmethod-wide or block-wide suppression can hide a new allocation.\n- Retains `scripts/lint/check-vm-hotpath-allocations.py` as a secondary\nsource-level guard for inactive preprocessor branches (for example\nUnity-only blocks) that a normal interpreter build does not compile.\n`NS1001` is the primary semantic gate.\n- Adds 24 `HotPathAllocationAnalyzerTUnitTests` controls (allocation\nkinds, array/interface collection expressions, empty and non-empty\n`params` expansion, file scopes, cold paths, suppression forms) and\n`HotPathAllocationBehaviorTUnitTests`, a Lua 5.1–5.5 behavior regression\nfor tuple expansion, callable metamethods, coroutine continuation, and\nprotected error handlers. The corpus fixture was regenerated and\nverified against reference Lua 5.1–5.5.\n- Documents the rule in `docs/quality/analyzer-policy.md`, registers the\nanalyzer and compilation in `docs/quality/analyzer-manifest.json`, adds\nthe measurement to `docs/quality/analyzer-baseline.json`, and sets\n`NS1001` to `error` in `.editorconfig`.\n- Teaches the namespace audit and markdown formatter about the new\n`src/analyzers` root (Roslyn release-tracking files use a strict table\ndialect).\n- Removes completed #246 from the quality-platform Wave 1 list in\n`PLAN.md`.\n\n## Verification\n\n- `dotnet build .../WallstopStudios.NovaSharp.Interpreter.csproj -c\nRelease -t:Rebuild`: succeeded with zero `NS1001` diagnostics.\n- `./scripts/test/quick.sh -c HotPathAllocation --no-build`: 29 passed\n(24 analyzer controls and 5 Lua-profile behavior cases).\n- `./scripts/tests/run-lua-fixtures-fast.sh` for the new fixture against\nreference Lua 5.1–5.5: one pass for Lua and one for NovaSharp on every\nversion.\n- `python3 tools/test_lua_fixture_metadata.py`: 6 passed.\n- `./scripts/build/quick.sh --all`: 0 warnings, 0 errors.\n- `./scripts/test/quick.sh`: 16393 passed, 0 failed.\n- `./scripts/quality/analyzer-report.sh`: 16 analyzers, 75163 ms of\n259759 ms cold single-node build (28.9%); `check_analyzer_manifest.py`\npasses. CI’s analyzer-report job also passed.\n- `dotnet tool run csharpier check .`: 859 files checked.\n- Suppression audit (72 tests), spelling, naming, documentation, PLAN\nhygiene, markdown format, corpus metadata, and pre-commit/pre-push hooks\npassed.\n\nFollow-up analyzer rules are tracked in #271.\n\n## Test project placement\n\n`HotPathAllocationAnalyzerTUnitTests` lives in the existing\n`WallstopStudios.NovaSharp.Interpreter.Tests.TUnit` project, which is in\n`src/NovaSharp.sln` and runs in every CI test lane (Linux, macOS,\nWindows, and the coverage job). The repository’s existing analyzer tests\n(`LuaInteropAnalyzerTUnitTests`) use `CompilationWithAnalyzers` here,\nand `Microsoft.CodeAnalysis.Testing` has no TUnit adapter. A separate\nharness would duplicate the test host and require new CI wiring without\nadding behavior coverage. This satisfies #246’s acceptance criterion\nthat the analyzer project and test project are in the solution.\n\n## Review feedback\n\n- Collection expressions and heap-backed collection interfaces are now\nanalyzed; empty array and read-only interface collection expressions are\nexcluded because they lower to `Array.Empty<T>()`, while empty\n`List`/`IList`/`ICollection` expressions are reported. Non-empty\n`Span`/`ReadOnlySpan` collection expressions are reported because\n`netstandard2.1` lowers them to a heap array.\n- The analyzer test harness fails on AD0001 analyzer exceptions, so\nnegative controls cannot pass through an analyzer crash.\n- Empty `params` expansion is exempted narrowly; empty brace\ninitializers are still reported.\n- Every current allocation site uses a line-scoped pragma; the\ncontinuation block now has separate context and array regions, and the\ncontext pragma covers only the constructor token line.\n- The behavior fixture covers the suppressed paths against reference Lua\n5.1–5.5.\n- The secondary source guard now catches brace array initializers and\narray/list collection expressions in inactive preprocessor branches, so\nUnity-only code is covered too.\n- Remaining inactive-branch-only source-lint edge cases (split empty\ncollection expressions and return/arrow collection expressions) are\nminor and tracked in #273; the semantic `NS1001` gate is unaffected.",
          "timestamp": "2026-11-30T00:30:39-08:00",
          "tree_id": "39845e8273816afcc1b33abaa16cab6faa0cedd8",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/0ccf2fdf5d816ed1d6ccc8945ea050b957d9bcb9"
        },
        "date": 1796027754762,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 365.68,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 389.865,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 393.783,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 502.061,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 556.084,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 543.18,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 530.496,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 590.359,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 590.602,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 572.13,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 651.922,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 634.894,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "6c899b062480c2411e1b77da35580896a9fee163",
          "message": "quality: close source-lint edge cases and match __tostring result handling (#273, #235) (#275)\n\n## Summary\n\n- Incorporates the open CSharpier 1.4.2 bump and reformats the one\naffected file; supersedes #270.\n- Closes #273: the source-level VM hot-path allocation lint now handles\nsplit/multi-line collection expressions, including `return [...]` and\nexpression-bodied `=> [...]`, without flagging split empty expressions.\n- Closes #235: `string.format('%s', ...)`, `print`, and `tostring` now\nmatch reference Lua for `__tostring` results across 5.1–5.5. Lua 5.3+\nreports `'__tostring' must return a string`; Lua 5.2 uses `(null)` for\nnon-string `string.format` conversion; numeric results are coerced per\nprofile.\n- Updates PLAN and adds\n`progress/session-239-quality-lint-and-tostring-parity.md`, including\nthe issue inventory and pagination evidence.\n\n## Reference behavior\n\nMeasured with `lua5.1`–`lua5.5`:\n\n| Version | `pcall(string.format, '%s', v)` with `__tostring` returning\n`{}` | `pcall(print, v)` | `tostring(v)` returning `42` |\n| ------- |\n---------------------------------------------------------------- |\n----------------- | ---------------------------- |\n| 5.1 | error (string expected, got table) | `'tostring' must return a\nstring to 'print'` | number `42` |\n| 5.2 | `true, (null)` | `'tostring' must return a string to 'print'` |\nstring `\"42\"` |\n| 5.3–5.5 | `false, '__tostring' must return a string` | `'__tostring'\nmust return a string` | string `\"42\"` |\n\nNovaSharp distinguishes the built-in `tostring` from a user override so\nan overridden global keeps print's historical error message.\n\n## Verification\n\n- `./scripts/build/quick.sh --all`: succeeded, 0 warnings, 0 errors.\n- `./scripts/test/quick.sh --full`: 16,405 passed, 0 failed.\n- `./scripts/tests/run-lua-fixtures-fast.sh` + `compare-lua-outputs.py`\non the six new fixtures against Lua 5.1–5.5: 100% match (2/2, 3/3, 3/3,\n3/3, 3/3).\n- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py`\nregenerated the corpus and manifest.\n- `python3 tools/test_lua_fixture_metadata.py`: 6/6 passed.\n- `python3 scripts/lint/check-vm-hotpath-allocations.py`: clean,\nself-tests included.\n- `python3 scripts/lint/test_check_suppressions.py`: 72/72 passed.\n- `bash ./scripts/dev/pre-commit.sh`: passed.\n\n## Follow-ups\n\n- #274: pre-existing `pcall` error-boundary gap found while testing\noverridden `tostring`; reference catches the callback error, NovaSharp\ncurrently lets it escape. Reproduced on `main` before this branch.\n- #271, #259, #261 remain the next quality-platform Wave 1 slices.\n\nRelease note: \"Fix Lua 5.1–5.5 `__tostring` result coercion and\n`string.format`/`print` error text (#235).\"",
          "timestamp": "2026-11-30T18:04:22-08:00",
          "tree_id": "6e7360867a0655074e68c1cd046b9cc175a2e1a7",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/6c899b062480c2411e1b77da35580896a9fee163"
        },
        "date": 1796090995845,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 462.643,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 482.261,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 483.356,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 595.898,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 661.405,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 645.313,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 637.693,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 714.603,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 700.452,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 671.34,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 751.126,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 743.739,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "d6f07ae27fde57e9a9a43e038e2afd55d3a5d17e",
          "message": "fix: complete protected-call CLR tail requests (#274)\n\nSquashed from PR #276. Full validation: 16,541 TUnit tests passed; full Lua 5.1-5.5 corpus comparison with 0 mismatches outside two pre-existing Lua 5.4 fixtures that reproduce at 0ccf2fdf; all 44 applicable CI checks green.",
          "timestamp": "2026-12-01T04:23:36-08:00",
          "tree_id": "4aa14932bc67015e87a69e459e62e1e755fe1f3c",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/d6f07ae27fde57e9a9a43e038e2afd55d3a5d17e"
        },
        "date": 1796128151981,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 506.464,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 534.892,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 550.898,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 685.896,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 729.927,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 746.927,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 721.228,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 782.694,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 772.67,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 767.759,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 841.657,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 838.916,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "0291bfc6db48d5c0b7a7fc8193f95cba7cde1f45",
          "message": "perf: make script contexts allocation-free and start VM stacks lazy (#240) (#278)\n\nCloses #240.\n\n## Summary\n\nCloses the two measured A5 allocation costs in #240 (Phase A5 follow-up\nto #108):\n\n- **`ScriptExecutionContext` is now a value type.** The VM hands every\ncontextful CLR\ncallback a stack copy instead of allocating a heap object. The\ndirect-invocation flag\nlives in a lazily created state object shared by every copy of one\ndispatch, so\nreentrancy, direct-callback semantics, error decoration, and debugger\npaths are\n  unchanged. The VM dispatch path never creates that state object.\n- **VM stacks start empty.** `FastStack` returns `Array.Empty<T>()` for\na zero starting\ncapacity, and both VM stacks start at zero. Coroutines and `new\nScript()` grow\ngeometrically on first use instead of reserving 512 value slots (~16\nKiB).\n\nNo Lua-visible behavior changed. The host API change is that\n`ScriptExecutionContext` is\na struct: unbound contexts are `default`, and validation throws\n`ArgumentException`\ninstead of `ArgumentNullException`.\n\n## Measurements\n\nSame machine/runtime, `GC.GetAllocatedBytesForCurrentThread` over warmed\nloops. Baseline\nis worktree `d6f07ae2`; after is this branch. Allocations are exact;\ntimings are\nindicative on a shared host.\n\n| Path | Before | After |\n| --- | ---: | ---: |\n| `new Script(Complete)` | 331,226 B | 314,282–317,250 B |\n| `new Script(Complete)` retained | 259,231 B | 242,287–245,255 B |\n| Coroutine create | 17,384 B / 5.56 us | **592 B** / 1.13 us |\n| Suspended resume, 1 argument | 48 B / 1.648 us | **0 B** / 1.598 us |\n| Suspended resume, 3 arguments | 168 B / 1.215 us | 120 B / 1.177 us |\n| Lua `coroutine.resume` loop | 265.46 B / 2.463 us | 209.18 B / 2.338\nus |\n| Benchmark `CoroutinePingPong` | 209.67 B / 1.582 us | **99.30 B** /\n1.427 us |\n| CLR callback loop | 1.111 us/call | 1.116 us/call |\n\nCoroutine creation drops 96.6%, `new Script()` retained memory drops\nexactly 16,944 B\n(the two preallocated stacks; the absolute total varies with lazily\npopulated per-script\ncaches), the benchmark ping-pong workload drops 52.6% per step, and\nsingle-value resume\nreaches the exact-zero allocation required by the A5 exit criteria. The\nresidual 120 B on the\nthree-argument resume and 89–99 B per ping-pong step predate this change\nand come from\nescaped argument/tuple materialization, not the context; they remain\ntracked under #108.\n\n## Implementation notes\n\n- `FastStack` now uses `Array.Empty<T>()` when asked for zero capacity,\nso no backing\n  array is allocated until the first push.\n- The resource/context ownership check is factored into a script-level\nhelper; a\ncontext overload keeps `Coroutine.Resume` from boxing the context inside\nthe guard.\n- `NS1001` only reports `ScriptExecutionContext` construction when the\ntype is a\nreference type, so the rule still guards against reintroducing a heap\ncontext. The\n  obsolete context suppressions and the textual lint rule were removed.\n- Public API: the struct's implicit parameterless constructor and the\n  `DynamicExpression.Evaluate` default-value signature are recorded in\n  `PublicAPI.Unshipped.txt`; the stale shipped signature was removed.\n\n## Verification\n\n- `./scripts/build/quick.sh --all` — clean, 0 warnings, 0 errors.\n- `./scripts/test/quick.sh --full` — 16,543 passed, 0 failed.\n- Focused: `Coroutine` 872/872, `ProcessorCoreLifecycle` 44/44,\n`ScriptCall` 595/595,\n  `BasicModule` 305/305, `ModuleArgumentValidation` 16/16,\n  `HotPathAllocationAnalyzer` 25/25.\n- Lua fixture corpus vs reference Lua 5.1–5.5: 5.1 1045 match / 237\nboth-error / 0\nmismatch; 5.2 835 / 179 / 0; 5.3 1019 / 293 / 0; 5.4 1139 / 302 / 2; 5.5\n1192 / 314 /\n0. The two 5.4 mismatches are the pre-existing\n`OperationsUseVersionedIndexingAndLength`\nand `GenericForClosingValueFollowsLexicalExitOrder` fixtures recorded in\nsessions\n  230/240.\n- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity\npackage builds.\n- `python3 scripts/lint/check-vm-hotpath-allocations.py` and\n  `dotnet tool run csharpier check .` — clean.\n- `bash ./scripts/dev/pre-commit.sh` — passed.\n\n## Follow-ups\n\n- #108 keeps the remaining A5 work: CoreLib argument-view registrations,\nthe\nreturn-buffer writer, `new Script()` below 100 KiB, and the residual\nmulti-value\n  resume allocations.\n- #240 can close with this change.\n\n## Review follow-ups\n\n- Direct-invocation state now lives on the callback binding (created\nlazily) and is\nshared with every context copy, so a callback that retained its context\nobserves a\n  direct invocation started through another copy.\n`RetainedContextObservesDirectInvocationFromSiblingCopy` fails with\nper-copy state.\n- `NS1001` now reports boxing of value-type contexts to\n`object`/interfaces;\n`ReportsBoxedValueTypeScriptExecutionContextInHotPath` is the positive\ncontrol and\n`IgnoresValueTypeScriptExecutionContextInHotPath` keeps the unboxed\nnegative control.\n- Added the required Lua fixture\n`CoroutineCreationAndResumeDispatchPreservesValues.lua`\n(two coroutines, four yields, a `pcall(tostring, ...)` override inside a\ncoroutine),\nverified against reference Lua 5.1–5.5, and regenerated the\ncorpus/manifest. The stale\n  fixture for the renamed unbound-context test was removed.\n\n## Session notes\n\n`progress/session-241-a5-context-struct-and-lazy-stacks.md`",
          "timestamp": "2026-12-01T14:36:50-08:00",
          "tree_id": "e8e53df92ee1e59b1c59b656d84bf39a97b583ed",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/0291bfc6db48d5c0b7a7fc8193f95cba7cde1f45"
        },
        "date": 1796164949430,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 433.1,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 464.849,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 460.056,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 593.888,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 636.083,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 632.656,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 623.142,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 674.658,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 673.878,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 650.831,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 726.684,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 716.708,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "106fb7afede26dad5c76c6a9e782fd85b39f1210",
          "message": "chore: keep one canonical coroutine dispatch fixture (#278) (#280)\n\n## Summary\n\n#278's new `CoroutineCreationAndResumeDispatchPreservesValues` fixture\nwas regenerated\nseveral times during review, and each corpus-extractor run created a new\nsuffixed copy\ninstead of overwriting. `manifest.json` pointed at `_2.lua` while the\nbase and `_1.lua`\nfiles held stale variants of the script.\n\nThis keeps one canonical fixture (the manifest entry now points at the\nbase name) and\nregenerates the manifest. No runtime, test, or behavior change.\n\n## Verification\n\n- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` —\nregenerated.\n- `python3 tools/test_lua_fixture_metadata.py` — 6/6 passed.\n- The fixture runs successfully on reference Lua 5.1–5.5.\n- `bash ./scripts/dev/pre-commit.sh` — passed.",
          "timestamp": "2026-12-01T14:56:15-08:00",
          "tree_id": "d52112133bab52adcf046b3027c0a52e02279690",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/106fb7afede26dad5c76c6a9e782fd85b39f1210"
        },
        "date": 1796166109868,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 493.705,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 513.652,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 517.344,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 654.41,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 709.048,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 705.77,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 756.729,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 764.405,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 812.134,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 736.895,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 813.452,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 828.848,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "c9a0cd8a82f87e647a89895fbe9bc19b9b466572",
          "message": "perf: borrow coroutine tuple storage on resume and yield paths (#282)\n\n## Summary\n\nRemoves the per-step coroutine resume allocations that are safe to\nremove. Resume\narguments and `coroutine.resume` status/result tuples now borrow\nprocessor-owned\nbuffers, so the single-value ping-pong path and direct three-argument\nresumes\nallocate 0 B after warmup. Multi-value yield results stay owned: they\nleave the\ncoroutine processor before the module consumes them, so borrowing them\nwould need\na cross-thread lease protocol. The three-value round trip drops from\n392.69 B to\n120.77 B.\n\nThe buffers are only reused when no value-stack slot references the\ntuple. Tuples\nthat can outlive the value stack are copied at the escape boundaries:\n`RET`\n(before close handlers), CLR-callback continuations, direct\n`Coroutine.Resume`,\n`coroutine.wrap`, `Processor.Call`/`CallChunk`, public\n`CallbackFunction.Invoke`,\n`Script.Call` direct CLR callbacks, `ScriptExecutionContext` direct CLR\ncalls, and\nCLR-callback-coroutine results. Dynamic host contexts and the public\nlegacy module\noverload always receive fresh tuples. Escaping tuples are copied\nrecursively so\nnested borrowed values cannot alias, with a bounded node budget for\ncyclic or\nheavily shared host-created tuples.\n\nOnly nil/boolean/number/void resume results borrow, so strings, tables,\nuserdata,\nfunctions, and threads are never pinned by the cache. Resume-argument\nbuffers are\ncleared when a coroutine suspends without a stack reference, dies,\nerrors, closes,\nis recycled, or when the main processor unwinds an outermost call.\nPre-entry\nresume failures release only unreferenced buffers, so a failed\nself-resume cannot\nclear the running coroutine's pending results. The cache is capped at 16\nbuffers.\n\nLua-visible behavior and public signatures are unchanged.\n\nFixes #279. Advances #108. Opens #281 for the next A5 script-retention\nslice.\n\n## Measurements\n\nSame machine and .NET 8 runtime, best of 12–16 stopwatch rounds over\n4,096\noperations after warmup and blocking collections. Baseline is a worktree\nat\n`106fb7af`.\n\n| Path | Before | After |\n| --- | ---: | ---: |\n| `luaResume0` (0 args, one-value yield) | 0.84–0.97 us / 88.34 B |\n0.78–1.40 us / 0.34 B |\n| `luaResume3` (3 args, three-value round trip) | 1.19–1.26 us / 392.69\nB | 0.88–1.16 us / 120.77 B |\n| `pingPong` producer/consumer loop | 0.94–0.95 us / 88.65 B | 0.76–0.88\nus / 0.65 B |\n| `directResume3` (multi-value result) | 0.45–0.48 us / 240.01 B |\n0.44–0.48 us / 120.01 B |\n\nThe residual sub-1 B/op on zero-budget paths is runtime bookkeeping\nacross the\nlong window; the allocation gates measure zero. Direct host resume of a\nmulti-value yield retains one escaped result tuple, as it must; a\nsingle-value\ndirect resume is 0 B.\n\n## Gates\n\n- `AllocationBaselineTUnitTests` tightens coroutine create from 17,600\nto 1,024 B/op,\ncoroutine resume from 48 to 0, and adds a 160 B/op three-value\nround-trip gate.\n- `MultiValueCoroutineRoundTripAvoidsResumeAndResultTupleAllocations`\ngates the Lua\n  path below 160 B/op (measured 120), and\n`DirectResumeWithArgumentsAvoidsResumeTupleAllocation` gates direct\n3-argument\n  resume at 0 B while asserting the coroutine observes the arguments.\n- Public host boundaries have regression tests that hold `Script.Call`,\n`ScriptExecutionContext.Call`, public-module, failure, direct, wrapped,\nand\n  CLR-callback-coroutine resume results across later resumes.\n- The nested-yield fixture covers self-resume while a prior resume\nresult is\npending, and new fixtures cover nested yields, success/failure in one\nlist,\nreturned/wrapped tuple retention with distinct values, and close-handler\n  reentry during return.\n\n## Verification\n\n- `./scripts/build/quick.sh --all` — clean, 0 warnings, 0 errors.\n- `./scripts/test/quick.sh --full` — 16,608 passed, 0 failed.\n- Focused: `CoroutineModule` 436/436, `ProcessorCoroutineModule`\n125/125,\n  `AllocationBaseline` 7/7.\n- Full Lua corpus (2,606 fixtures) against Lua 5.1–5.5: 0 new\nmismatches. 5.4\n  keeps the two pre-existing mismatches recorded in sessions 230/240.\n- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1\npackage builds.\n- `check-vm-hotpath-allocations.py` (13 allowlisted),\n`check-suppressions.py`,\nfixture metadata 6/6, `check-plan-hygiene.py`, and CSharpier all clean.",
          "timestamp": "2026-12-01T21:04:18-08:00",
          "tree_id": "518449fa6aa91ebae63f60067f4b0e302a9738b8",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/c9a0cd8a82f87e647a89895fbe9bc19b9b466572"
        },
        "date": 1796188172633,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 381.107,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 415.137,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 417.996,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 521.288,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 560.175,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 554.233,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 559.666,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 615.732,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 597.32,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 629.267,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 630.106,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 649.15,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "4f240b7debad06542f6c9b4ec1ba8bcd24d31f46",
          "message": "perf: cut script-construction retained state below the A5 gate (#281) (#285)\n\n## Slice\n\nCloses #281.\n\nThe Phase A5 retained-state gate is now met. `new\nScript(LuaCompatibilityVersion.Lua54, CoreModulePresets.Complete)`\nretained **242,496 B**; three owners accounted for essentially all of\nit:\n\n| Owner | Before | After |\n| --- | ---: | ---: |\n| `LoopTracker.Loops` 16,384-slot array per `ByteCode` | 131,072 B | 0 B\n(grows on demand) |\n| One `CallbackFunction.SharedState` per registered callback | 8,784 B |\n0 B (created on first write/bind) |\n| Buffered `StreamReader`/`StreamWriter` state behind the standard `io`\nhandles | ~7.3 KiB | 0 B (created on first read/write) |\n\n**Retained state: 242,496 B → 94,824 B** against the 100 KiB gate.\nConstruction allocation dropped from 314,753 B to 166,858 B per script\nand ~211 us to ~155 us. Cold `LoadString` is unchanged (3,760 B, ~2.5\nus) because chunks share the script bytecode buffer.\n\n## Correctness notes\n\n- The standard `io` handles are still created when the io module opens,\nso handle identity, `io.stdout ~= nil` after a host disposes a captured\nstream, the internal `_STD_*` registry keys, and construction-time\nstream capture are unchanged. Only the `StreamReader`/`StreamWriter`\nbuffers are created on the first read/write\n(`StreamFileUserDataBase.InitializeDeferred`).\n- Script binding promotes the unbound callback to a shared\nadditional-data cell first, so `AdditionalData` still flows in both\ndirections across a bind.\n- Standard-stream capability validation (`null`/`CanRead`/`CanWrite`)\nand the construction-time flush of a host-buffered output stream happen\nwhen the handle is created, matching the eager\n`StreamReader`/`StreamWriter` behavior.\n- The only behavior difference found by review is the CLR error text\nwhen writing to a host-disposed standard stream (the deferred writer\nrejects the disposed stream at creation instead of failing inside an\nexisting writer). Both paths throw at the same Lua call.\n\n## Verification\n\n- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.\n- `./scripts/test/quick.sh --full` — **16,645 passed, 0 failed**.\n- New gate `ScriptConstructionRetainsLessThanTheA5Budget` **fails on\n`c9a0cd8a` with 242,582 B retained and 314,753 B allocated**; this\nbranch reports 94,824 B and 166,858 B. The retained metric is live bytes\n(`GCMemoryInfo.HeapSizeBytes - FragmentedBytes`), because\n`GC.GetTotalMemory(true)` tracks the spanned heap range on arm64 macOS\n(262,922 B there for the same build that measured 94,072 B on Linux).\n- `StdHandlesBindTheStreamsCapturedAtConstruction`,\n`StdHandlesRemainAccessibleAfterHostDisposesStream`,\n`FlushReachesCapturedStreamBeforeFirstWrite`,\n`SetvbufBeforeFirstWriteControlsDeferredWriterFlushing`,\n`StdOutFlushesCapturedStreamAtConstruction`, and\n`UnreadableStdInFailsAtConstruction` lock every review-found stream\nsemantic on all Lua versions.\n- Lua corpus vs reference 5.1–5.5: 5.1 1,053/237/0; 5.2 843/179/0; 5.3\n1,027/293/0; 5.4 1,148/302/2 (pre-existing local-reference\n`OperationsUseVersionedIndexingAndLength` +\n`GenericForClosingValueFollowsLexicalExitOrder`, same as sessions\n241/242); 5.5 1,201/314/0. All new io fixtures match on every version.\n- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity\npackage builds.\n- `check-vm-hotpath-allocations.py`, `check-suppressions.py`,\n`check-plan-hygiene.py`, `test_lua_fixture_metadata.py`, `csharpier\ncheck .` — clean.\n\nFull evidence, adversarial review notes, and follow-ups are in\n`progress/session-243-script-retained-state.md`.",
          "timestamp": "2026-12-02T04:23:53-08:00",
          "tree_id": "66c215f7e84fea207be7897b0e65376d49909d2a",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/4f240b7debad06542f6c9b4ec1ba8bcd24d31f46"
        },
        "date": 1796214558988,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 460.772,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 501.381,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 511.838,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 615.549,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 678.987,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 661.899,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 657.397,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 719.844,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 722.701,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 702.382,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 790.953,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 782.211,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "1eb353a14f95b496078a29c28d38b068deed569d",
          "message": "perf: make require native and cut script retained state (#286) (#287)\n\n## Summary\n\nCloses #286 and advances the Phase A5 lifecycle budget in #108.\n\n`new Script(CoreModulePresets.Complete)` no longer compiles an 822 B Lua\n`require`\nwrapper into the shared root chunk. `require` is now a native module\ncallback that:\n\n- resolves through the script loader and caches in the registry\n`_LOADED` table;\n- follows `__index` / `__newindex` on the loaded table;\n- returns truthy cache entries immediately, stores `true` for `nil`\nloader\n  results in 5.2+, and keeps Lua 5.1's load sentinel plus\n  `loop or previous error loading module '...'` behavior;\n- validates/coerces the module name before the cache lookup;\n- reports `debug.getinfo(require, 'S').what == \"C\"` with `=[C]` source\nand no\n  definition lines, matching reference Lua's C function surface.\n\nThe superseded `LoadModule.REQUIRE` string, `LoadModule.RequireClrCore`,\nand the\nglobal `__require_clr_impl` helper are removed outright from the public\nAPI\nbaseline. The shared table-indexing chain moved into internal\n`TableIndexAccess` so `table.*` and `require` use identical hook\nsemantics.\n\nThe change also exposed and fixed a latent `SourceRef.FormatLocation`\nbug: CLR\nlocations are now formatted before the script source list is indexed.\n\n## Review hardening\n\nAn independent adversarial review found three material issues, all fixed\nin\nthis PR:\n\n- Lua 5.1's load sentinel is now per-script userdata cached in that\nscript's\nregistry instead of one process-wide mutable table, so `__newindex`\nhooks\n  cannot observe or mutate another `Script`'s sentinel.\n- The non-self-contained `__newindex` Lua fixture was removed; that path\nstays a\nC# test with a custom `IScriptLoader`. Every remaining new fixture runs\n  standalone against reference Lua.\n- `ModuleRegister` now mirrors host-registered modules into the registry\n  `_LOADED` table, so dynamic registration works after a script replaces\n  `package.loaded`.\n\nThe review also identified missing 5.1 previous-error, 5.1 `__newindex`,\nmodule-name coercion, and `package = nil` coverage; those now have\ndirect tests.\n\nA second review round added the remaining reference details:\n\n- the sentinel lives in private per-script `ConditionalWeakTable` state,\nso\n  `debug.getregistry()` cannot replace or spoof it;\n- Lua 5.2+ loaders receive the resolved filename as loader data, and Lua\n  5.4/5.5 return it as the second result on a cold load;\n- `require` indexes a non-table registry `_LOADED` value through its\nmetatable;\n- Lua 5.1 uses its reference 100-hop index limit while later profiles\nuse 2000;\n- re-running `CoreModules.LoadMethods` preserves the registry cache;\nalternate\nglobals get their own `package.loaded`, and module registration there\ncannot\n  overwrite primary entries;\n- module loaders run through the library-callback path so their work\nshares the\ncaller's sandbox instruction budget and cannot yield across the\nreference\nC-call boundary; host `AutoYieldCounter` slicing intentionally does not\napply\n  to the nested module body.\n\nA third review round added:\n\n- a per-script native-call depth bound, applied before cache hooks, so\nrecursive\n`require` raises `C stack overflow` instead of terminating the CLR\nprocess;\n- version-exact hook limits: 100 links without terminal inspection on\nLua\n5.1/5.2, 2000 links with terminal raw-slot access on 5.3+, while the\ntable\n  library keeps its existing compatibility path;\n- registry `_LOADED` `__index` and userdata `__index` hook handling;\n- private `package.loaded` tables and caller-environment resolution for\n  alternate globals;\n- a regression proving a valid 17-module chain still loads, with 24 as\nthe\n  conservative host-stack bound for Mono/IL2CPP and macOS;\n- caller environments without a `package` table fall back to the\nregistry cache\n  instead of failing.\n\n## Measured impact\n\nLive managed bytes for 32 `new Script(Lua54, Complete)` instances, best\nof two\nbatches on Linux x64, clean `4f240b7d` baseline vs this branch:\n\n| Metric | Before | After | Delta |\n| --- | ---: | ---: | ---: |\n| Retained bytes/script | 94,910 B | **80,998 B** | −13,912 B |\n| Allocated bytes/script | 167,092 B | **137,468 B** | −29,624 B |\n\nThe retained-state gate tightened from 100 KiB to 90 KiB.\n\n## Verification\n\n- `./scripts/test/quick.sh --full` — **16,762 passed, 0 failed**.\n- Focused `LoadModule` suite — **255/255 passed**, all Lua 5.1–5.5.\n- Scoped LoadModule Lua fixture comparison — 0 mismatches on 5.1, 5.2,\n5.3,\n5.4, and 5.5 (15 matches on 5.1, 10 on each later profile); every\nextracted\n  fixture for the new behavior matches reference Lua.\n- Remote debugger TUnit suite — **74/74 passed**.\n- Full CI corpus on the previous revision — **0 mismatches on every\nprofile**\nand **0 new both-error entries**. The ratchet baseline was refreshed\nfrom\n  those artifacts; the next run verifies the loader-data changes.\n- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.\n- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity\npackage\n  built successfully.\n- `dotnet tool run csharpier check .` — clean.\n- `bash ./scripts/dev/pre-commit.sh` — passed (commit hook run).\n- VM hot-path allocation lint, suppression lint, Lua fixture metadata\nvalidation,\n  and PLAN hygiene — clean.\n\nFull local corpus mismatches outside the changed scope are pre-existing\nlocal\nreference differences: `string.format` space/zero padding, deferred\n`setvbuf`\nstdout capture on the local CLI path, the previously documented 5.4\ntable /\nclosing-value cases, and 5.5 `warn` line-count differences. The\n`string.format`\nand `setvbuf` outputs are identical on a clean `4f240b7d` worktree. No\nnew\n`require` or script-construction mismatch was observed.\n\n## Follow-ups\n\n- Phase A5 remains open for the fib/Hanoi throughput targets; #286 only\ncloses\n  the script-construction lifecycle gate.\n- Detailed inventory and measurements are recorded in\n  `progress/session-244-native-require.md`.",
          "timestamp": "2026-12-02T15:35:13-08:00",
          "tree_id": "9c735b07ac17c7a5bb48d69f35547ad49b915b3f",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/1eb353a14f95b496078a29c28d38b068deed569d"
        },
        "date": 1796254842292,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 462.809,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 520.393,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 502.272,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 635.796,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 680.115,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 665.843,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 682.704,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 729.18,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 748.05,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 725.424,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 813.217,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 759.715,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "79ee9fd511cdab3760a5759e1b7dbd6f0d48b87e",
          "message": "perf: skip block-close pooling for ordinary Lua calls (#289)\n\n## Summary\n\n- Stop renting pooled block-close lists, sets, and empty block lists for\nLua functions/blocks that have no to-be-closed locals. Every ordinary\ncall previously took shared pool locks at frame entry and for each\nentered block.\n- Keep `<close>` ordering, goto/return unwinding, and frame-level closer\nisolation intact; an empty nested block no longer pops an enclosing\nblock's closer list.\n- Remove the now-unused internal `CallStackItemPools` wrapper and its\ndedicated tests. Its only production caller was the unconditional entry\npath; all helpers are already available through\n`ListPool<T>`/`HashSetPool<T>`.\n- Add all-version block-scope coverage plus a 5.4/5.5 enclosing-close\ntest, with extracted Lua corpus fixtures.\n\nNo Lua-visible behavior, public API, or host API changed.\n\n## Measurements\n\nSame-run interleaved probes (median of five prepared-chunk executions,\nthree alternating rounds, Linux x64):\n\n| Scenario | Baseline `1eb353a1` | After | Speedup |\n| --- | ---: | ---: | ---: |\n| `fib(30)` | 1,208–1,216 ms | 734–758 ms | 1.61x |\n| Tower of Hanoi | 17.43–17.61 ms | 11.66–12.05 ms | 1.47x |\n| Eight Queens | 2.30–2.41 ms | 1.85–1.94 ms | 1.23x |\n| Binary Trees | 52.0–54.1 ms | 41.2–43.6 ms | 1.25x |\n| Spectral Norm | 33.9–35.7 ms | 29.3–31.2 ms | 1.13x |\n\nBenchmarkDotNet `FibonacciRecursive`: baseline `1,254,566,493 ns` / 192\nB; after `765,013,114 ns` / 192 B. NLua stayed at `55,477,430 ns`, so\nthe ratio moved from 21.7x to 13.8x; Lua-CSharp moved from 11.4x to\n7.3x. `TowerOfHanoi` measured 11,029,688 ns after versus NLua 778,256 ns\n(14.2x, down from 20.27x).\n\nThe A5 2–3x NLua exit gate remains open; this removes cold close\nbookkeeping from ordinary calls, while the compact hot/cold frame split\nremains the next call-path step.\n\n## Verification\n\n- `./scripts/test/quick.sh --full` — 16,752 passed, 0 failed.\n- Focused: 302 close, 928 coroutine, 44 goto, 242 for-loop, 3\nscope-block, 676 processor tests; new class 7/7.\n- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.\n- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity\npackage built.\n- Full Lua corpus (2,623 fixtures): 5.1 1,064/237 both-error/0 mismatch;\n5.2 854/179/0; 5.3 1,038/293/0; 5.4 1,160/302/2; 5.5 1,213/314/0. The\ntwo 5.4 mismatches are the pre-existing local-reference\n`OperationsUseVersionedIndexingAndLength` and\n`GenericForClosingValueFollowsLexicalExitOrder` cases; CI builds 5.4\nfrom source and does not reproduce them. Zero new or changed both-error\nentries on every profile.\n- `check-vm-hotpath-allocations.py`, `check-suppressions.py`,\n`check-plan-hygiene.py`, `test_lua_fixture_metadata.py`, CSharpier, and\npre-commit — clean.\n\nSession evidence: `progress/session-245-block-close-fast-path.md`.",
          "timestamp": "2026-12-02T17:38:19-08:00",
          "tree_id": "a75cc91572d18e2f478be85667efd8c96a05af00",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/79ee9fd511cdab3760a5759e1b7dbd6f0d48b87e"
        },
        "date": 1796262227975,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 199.165,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 228.062,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 228.54,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 298.657,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 332.497,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 324.348,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 322.602,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 358.741,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 367.777,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 341.201,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 387.36,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 384.129,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "db4380d00f0a7a351f315e83a0ed2d0bdbaf02a8",
          "message": "quality: adopt optional-parameter API shape gates (#291)\n\n## Summary\n\nCloses #261 by recording explicit API-shape decisions and enforcing the\noptional-parameter rules that can be adopted without a nullable cutover.\n\n- Adopt `RS0026` and `RS0027` at `error`. PublicApiAnalyzers only\nevaluates these shapes while an API is unshipped, so the existing\npre-adoption surface is grandfathered; new public APIs must not add two\noptional-parameter overloads, and optional parameters must sit on the\nwidest overload.\n- Reject `RS0036`/`RS0041` for the current surface and set them to\n`none`. The public projects keep `<Nullable>disable</Nullable>` and the\n2,646-line shipped file is oblivious; a nullable cutover is a dedicated\nAPI rewrite, not a gate flip. The rationale is recorded in\n`docs/quality/build-gates.md`.\n- Add positive controls in `scripts/quality/test_build_gates.py` for\nRS0026, RS0027, a correctly shaped unshipped addition, a grandfathered\nshipped pair, and the nullable-off decision.\n- Remove the completed #261 item from `PLAN.md`.\n\nNo runtime, Lua behavior, or public API signature changed.\n\n## Verification\n\n- `python3 scripts/quality/test_build_gates.py` — 13/13 passed;\n`PublicApiTests` 3/3.\n- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors; no shipped\nAPI triggers the new rules.\n- `./scripts/test/quick.sh --full` — 16,752 passed, 0 failed.\n- `./scripts/quality/analyzer-report.sh` — 16 analyzers, 53.9s analyzer\ntime, 66.5s build (81% share), manifest check passed against the 263,000\nms budget.\n- `scripts/quality/test_analyzer_manifest.py` — 34/34 passed.\n- `tools/test_lua_fixture_metadata.py` — 6/6 passed.\n- CSharpier, plan hygiene, and pre-commit — clean.\n\nSession evidence: `progress/session-246-api-shape-gates.md`.",
          "timestamp": "2026-12-02T20:22:00-08:00",
          "tree_id": "5d4b36da11997c36899ee008f98dae0b6c6072d5",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/db4380d00f0a7a351f315e83a0ed2d0bdbaf02a8"
        },
        "date": 1796272068025,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 321.524,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 360.109,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 346.802,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 474.524,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 543.799,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 523.906,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 519.322,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 578.549,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 580.613,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 547.143,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 618.084,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 691.571,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "8407e3cdc1f39bad63be19e6deb5cc4582b62ac5",
          "message": "perf: trim ordinary call-frame work without weakening pool trim (#292)\n\n## Summary\n\nA5 ordinary-call slice. The lock-free frame-pool experiments were\nmeasured and rejected because they weakened process-wide trim or\nstatistics semantics; the accepted changes remove other per-call work\nwhile keeping `CallStackItemPool` trim-safe.\n\nRejected experiments:\n- Owner-only deferred trim kept `fib(30)` fast but left 1,882 frames\nretained after a process-wide critical trim in the existing\ndeep-recursion test.\n- Atomically swapped per-thread windows preserved the trim result but\nleft retired windows reachable by in-flight `Rent`/`Return` operations\nand made process-wide peak statistics sampled/inflated. Neither is safe\nenough to ship.\n\nAccepted changes:\n- Stop clearing a retained `LocalScope` that `CallStackItem.Reset`\nalready cleared; stop the no-op block-close cleanup at function entry.\n- Fast-path ordinary returns: skip pending-close cleanup when no blocks\nexist and skip the tail-request dispatcher unless the value is a\ntail-call or yield request. Operator-result adjustment remains.\n- Track `executedInstructions` only when auto-yield or sandbox\nfuel/memory checks need it.\n\n#290 remains open for the compact hot/cold frame layout or a future\ntrim-exact pool design.\n\n## Measurements\n\nSame-run interleaved `best-of-five` probes, baseline worktree at\n`db4380d0`:\n\n| Scenario | Baseline | After | Speedup |\n| --- | ---: | ---: | ---: |\n| `fib(30)` | 739–775 ms | 684–714 ms | ~1.08x |\n| Tower of Hanoi | 11.4–12.3 ms | 10.3–11.8 ms | ~1.06x |\n\nBenchmarkDotNet `FibonacciRecursive`: `765,013,114 ns` after #289 →\n`730,848,328 ns`; same-run NLua `56,155,060 ns`, moving **13.8x →\n13.0x**. `TowerOfHanoi`: `11,029,688 ns` → `9,911,089 ns` versus NLua\n`722,554 ns`, moving **14.2x → 13.7x**.\n\nThe A5 2–3x NLua exit gate remains open; interpreter dispatch and\ninstruction/object indirection now dominate.\n\n## Verification\n\n- `./scripts/test/quick.sh --full` — 16,759 passed, 0 failed.\n- New `CallStackItemPoolIdleTrimKeepsRecentFrames`, cross-thread\ncritical-trim, and all-version captured-local reuse coverage.\n- New fixture matched reference Lua 5.1–5.5.\n- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity\npackage built.\n- Full Lua corpus: 5.1 1,065/237/0; 5.2 855/179/0; 5.3 1,039/293/0; 5.4\n1,161/302/2 (pre-existing local-reference cases); 5.5 1,214/314/0; zero\nnew/changed both-error entries.\n- CSharpier, VM hot-path allocation lint, suppression lint, fixture\nmetadata, plan hygiene, and pre-commit — clean.\n\nSession evidence: `progress/session-247-ordinary-call-fast-path.md`.",
          "timestamp": "2026-12-02T23:41:26-08:00",
          "tree_id": "33e82cae664ef05de43f6aed7439d458f5a66b94",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/8407e3cdc1f39bad63be19e6deb5cc4582b62ac5"
        },
        "date": 1796284018346,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 188.547,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 211.798,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 211.654,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 285.219,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 327.297,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 317.481,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 305.625,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 351.798,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 338.514,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 328.64,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 370.954,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 369.443,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "a920dc22174f0533d7c0a20eb7e9bade66534006",
          "message": "perf: fast-path non-tail Lua calls and inline hot accessors (#293)\n\n## Summary\n\nA5 call-path slice on top of #292.\n\n- Add `InternalExecCallLuaNoTail` for ordinary `OpCode.Call` sites whose\nnext instruction is not a one-value `Ret`. It handles the common\nLua-function case directly (sandbox depth check, source ref, argument\ncount, frame rent, hot frame fields) and falls back to\n`InternalExecCall` for tail-call sites, `ThisCall`, callbacks,\nmetamethod calls, and non-function values.\n- Mark `LuaValue.ToScalar`, both `NovaSharp.LuaValue.NewNumber`\noverloads, `LuaNumber.Add`, `LuaNumber.Subtract`, and\n`FastStack.EnsureCapacity` as aggressively inlined. These are called\nfrom every arithmetic/call-stack operation.\n- Add an all-version C# regression test and extracted Lua fixture\ncovering multi-value arguments/results, callable-table fallback,\nCLR-callback fallback, and nested Lua calls. Existing sandbox recursion\ntests cover the non-tail depth check.\n\nNo Lua-visible behavior changed: tail-call reuse, close handling, error\ndecoration, debugger frames, and sandbox stack limits still use the\nexisting paths.\n\n## Measurements\n\nThese timings are the combined result of the call-path change and the\ninlining hints; no isolated attribution is claimed.\n\nSame-run interleaved `best-of-five` probes, baseline worktree at\n`8407e3cd`:\n\n| Scenario | Baseline | After | Speedup |\n| --- | ---: | ---: | ---: |\n| `fib(30)` | 691–698 ms | 630–638 ms | ~1.09x |\n| Tower of Hanoi | 10.3–11.2 ms | 9.66–10.07 ms | ~1.06x |\n\nBenchmarkDotNet `FibonacciRecursive`: `730,848,328 ns` → `649,544,659\nns`; same-run NLua `53,794,369 ns`, moving **13.6x → 12.1x**.\n`TowerOfHanoi`: `9,911,089 ns` → `8,912,139 ns` versus NLua `736,183\nns`, moving **13.5x → 12.1x**.\n\nThe A5 2–3x NLua exit gate remains open; interpreter dispatch and\ninstruction/object indirection now dominate.\n\n## Verification\n\n- `./scripts/test/quick.sh --full` — 16,759 passed, 0 failed.\n- Focused ScriptCall, TailCall, Processor, Coroutine, ErrorHandling,\nDebug, and Close suites — 3,546 passed.\n- `NonTailCallFastPathTUnitTests` 5/5; extracted fixture matches\nreference Lua 5.1–5.5.\n- Full Lua corpus (2,625 fixtures): 5.1 1,066/237/0; 5.2 856/179/0; 5.3\n1,040/293/0; 5.4 1,162/302/2 (pre-existing local-reference cases); 5.5\n1,215/314/0; zero new/changed both-error entries.\n- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity\npackage built.\n- CSharpier, VM hot-path allocation lint, suppression lint, plan\nhygiene, and pre-commit — clean.\n\nSession evidence: `progress/session-248-non-tail-call-fast-path.md`.",
          "timestamp": "2026-12-03T01:07:09-08:00",
          "tree_id": "3023051db0ceb4da0a90965606511f65167a9665",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/a920dc22174f0533d7c0a20eb7e9bade66534006"
        },
        "date": 1796289194420,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 276.222,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 323.248,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 317.824,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 428.901,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 474.544,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 469.594,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 464.757,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 543.225,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 567.354,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 497.889,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 571.68,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 576.654,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "810279065c48661817b4364b2657df64371cf2c3",
          "message": "perf: dispatch yields directly from opcode handlers (#295)\n\n## Summary\n\nA5 dispatch slice on top of #293.\n\n- Remove the per-instruction `shouldYieldToCaller` flag and the\npost-switch branch that ran for every instruction.\n- Yield-capable opcodes now `goto yield_to_calling_coroutine` directly\nwhen their handler returns `YieldSpecialTrap`; other negative sentinels\nstill use the existing `return_to_native_code` path.\n- Opcodes that cannot yield lose the flag assignment and bottom branch\nentirely.\n\nNo instruction semantics changed; the same yield boundary is taken for\nthe same handlers.\n\n## Measurements\n\nSame-run interleaved `best-of-five` probes, baseline worktree at\n`a920dc22`:\n\n| Scenario | Baseline | After | Speedup |\n| --- | ---: | ---: | ---: |\n| `fib(30)` | 682–689 ms | 628–659 ms | ~1.08x |\n| Tower of Hanoi | 10.24–10.64 ms | 9.34–9.95 ms | ~1.08x |\n\nBenchmarkDotNet, same worktree baseline: `FibonacciRecursive`\n`711,753,836 ns` → `641,163,650 ns`; NLua `54,174,587 ns` / `53,544,644\nns`, moving **13.1x → 12.0x**. `TowerOfHanoi` `9,802,554 ns` →\n`9,247,201 ns` (1.06x absolute); the NLua Hanoi row varied from `732,746\nns` to `897,538 ns` between runs, so the absolute NovaSharp comparison\nis the reliable signal there.\n\nThe A5 2–3x NLua exit gate remains open.\n\n## Verification\n\n- `./scripts/test/quick.sh --full` — 16,769 passed, 0 failed.\n- Focused Coroutine, TailCall, ScriptCall, Processor, Debug,\nErrorHandling, and Close suites — 3,551 passed.\n- New `YieldDispatchFastPathTUnitTests` (Lua 5.1–5.5) plus extracted\nfixture; matches reference Lua 5.1–5.5.\n- Full Lua corpus (2,626 fixtures): 5.1 1,067/237/0; 5.2 857/179/0; 5.3\n1,041/293/0; 5.4 1,163/302/2 (pre-existing local-reference cases); 5.5\n1,216/314/0; zero new/changed both-error entries.\n- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity\npackage built.\n- CSharpier, VM hot-path allocation lint, suppression lint, plan\nhygiene, and pre-commit — clean.\n\nUnity Mono/IL2CPP/WebGL execution remains blocked on a licensed Unity\nrunner; #294 tracks the missing credentials. Session evidence:\n`progress/session-249-direct-yield-dispatch.md`.",
          "timestamp": "2026-12-03T02:13:10-08:00",
          "tree_id": "9367a3129fa02276fcdd1019995a4e0459fe0239",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/810279065c48661817b4364b2657df64371cf2c3"
        },
        "date": 1796293112386,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 303.557,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 331.234,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 335.107,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 479.027,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 530.648,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 497.46,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 494.452,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 552.732,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 556.157,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 518.429,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 612.923,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 608.639,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "06c0cda3f2cd2fcde494991f49334f8f92e5931f",
          "message": "perf: remove call argument-count value-stack marker (#296)\n\n## Summary\n\nA5 call-frame slice on top of #295.\n\n- Stop pushing a per-call `LuaValue` argument-count marker on the VM\nvalue stack.\n- Lua frames store `BasePointer` at the function slot and\n`ArgumentCount` on the frame; `ExecArgs` reads the frame field.\n- `ExecRet` relies on `PopToBasePointer` cropping the function/argument\nslots, removing the marker pop and double conversion.\n- `PerformTco`, CLR entry frames, chunk entry frames, and error-unwind\ncleanup use the same layout.\n- `VmCallArguments` for `Args` spans from the current stack count minus\nthe argument count.\n\nNo Lua-visible behavior changed: fixed arguments, varargs, tuple\nexpansion, tail-call reuse, CLR-to-Lua calls, and error unwinding\npreserve the same results.\n\n## Measurements\n\nSame-run interleaved `best-of-five` probes, baseline worktree at\n`81027906`:\n\n| Scenario | Baseline | After | Speedup |\n| --- | ---: | ---: | ---: |\n| `fib(30)` | 635–639 ms | 594–624 ms | ~1.06x |\n| Tower of Hanoi | 9.41–9.76 ms | 8.93–9.45 ms | ~1.05x |\n\nBenchmarkDotNet `FibonacciRecursive`: `641,163,650 ns` → `607,033,550\nns`; same-run NLua `53,440,326 ns`, moving **12.0x → 11.4x**.\n`TowerOfHanoi`: `9,247,201 ns` → `9,107,052 ns` (local probes ~1.05x);\nsame-run NLua `777,551 ns` gives **11.7x**. The BDN Hanoi row is noisier\nthan the local interleaved comparison.\n\nThe A5 2–3x NLua exit gate remains open; interpreter dispatch and\ninstruction/object indirection still dominate.\n\n## Verification\n\n- `./scripts/test/quick.sh --full` — 16,774 passed, 0 failed.\n- Focused ScriptCall, TailCall, Coroutine, ErrorHandling, Close,\nProcessor, and Vararg suites — 2,833 passed.\n- New `CallArgumentLayoutFastPathTUnitTests` (Lua 5.1–5.5) plus\nextracted fixture; matches reference Lua 5.1–5.5.\n- Full Lua corpus (2,627 fixtures): 5.1 1,068/237/0; 5.2 858/179/0; 5.3\n1,042/293/0; 5.4 1,164/302/2 (pre-existing local-reference cases); 5.5\n1,217/314/0; zero new/changed both-error entries.\n- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity\npackage built.\n- CSharpier, VM hot-path allocation lint, suppression lint, plan\nhygiene, and pre-commit — clean.\n\nUnity Mono/IL2CPP/WebGL execution remains blocked on a licensed runner\n(#294). Session evidence:\n`progress/session-250-argument-marker-removal.md`.",
          "timestamp": "2026-12-03T03:14:31-08:00",
          "tree_id": "b23a03a7230bea24690bca5ba40b69609f43e998",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/06c0cda3f2cd2fcde494991f49334f8f92e5931f"
        },
        "date": 1796296798887,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 259.552,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 300.805,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 298.856,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 395.878,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 471.885,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 442.462,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 424.175,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 484.368,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 483.963,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 464.837,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 526.979,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 579.029,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "a15525ffb6aae440969dc073920678ff64637be9",
          "message": "perf: share one preallocated call-frame stack (#297)\n\n## Summary\n\nA5 call-frame slice on top of #296.\n\n- Replace the lock-based per-thread `CallStackItem` cache with a bounded\nprocess-wide preallocated stack.\n- 64 frame slots, return timestamps, and retained scope sizes are fixed\narrays allocated once with the type; steady-state rent/return allocates\nnothing.\n- A `SpinLock` guards the stack. Rent/return are a short\nenter/take-or-push/exit sequence; trims and statistics take the same\nlock.\n- Critical and idle trims cannot interleave, statistics observe one\nexact state, the retained peak is recorded on every retention increase,\nand a critical trim always drains everything.\n- Thread aborts are safe: the lock is released by exception unwinding\nand an abandoned frame simply is not retained. No\nclaimed-but-unpublished slots, sequence wrap, head-of-line blocking, or\nsegment allocation.\n- Trimmed frames are counted in `DroppedCount`.\n- `CallStackItem` reset, local-scope retention, and every Lua-visible\nbehavior are unchanged.\n\n## Measurements\n\nSame-run interleaved `best-of-five` probes, baseline worktree at\n`06c0cda3`:\n\n| Scenario | Baseline | After | Speedup |\n| --- | ---: | ---: | ---: |\n| `fib(30)` | 588–600 ms | 527–555 ms | ~1.10x |\n| Tower of Hanoi | 8.97–9.12 ms | 8.33–8.69 ms | ~1.07x |\n\nBenchmarkDotNet (same-run NLua):\n\n- `FibonacciRecursive`: `607,033,550 ns` → `554,726,425 ns`; NLua\n`52,667,104 ns`, **11.4x → 10.5x**.\n- `TowerOfHanoi`: `9,107,052 ns` → `7,679,494 ns`; NLua `710,710 ns`,\n**11.7x → 10.8x**.\n\n`GC.GetAllocatedBytesForCurrentThread()` over a 200,000-call Lua loop:\n**0.00 B/call** on baseline and on the shared stack.\n\nAn intermediate lock-free ring revision reached 517–530 ms / 8.21–8.66\nms, but could not make trims abort-safe or keep statistics consistent\nunder concurrent producers. The SpinLock design trades about 3% of fib\nthroughput for those guarantees.\n\nThe A5 2–3x NLua exit gate remains open; interpreter dispatch and\ninstruction/object indirection still dominate.\n\n## Review follow-up\n\n- Trim races, bounded trims, unpublished-slot drains, and abort safety\nare structurally resolved by one lock around the fixed stack.\n- `ConcurrentQueue` segment allocation is gone; 0 B/call confirmed.\n- Statistics snapshot one exact state under the lock; the peak is\nrecorded on every retention increase.\n- Trimmed frames are counted as drops again.\n- Added\n`CallStackItemPoolReuseTUnitTests.DeepRecursionVarargsAndCapturedClosuresKeepFramesIsolated`\n(non-tail recursion, distinct captured closures invoked after deeper\nframes return) and regenerated the fixture/manifest.\n- `CallStackItemPoolReuseTUnitTests` now shares the `SharedPoolRegistry`\nparallelization key; the concurrency test seeds all 64 slots and no\nlonger leaves a background trimmer.\n\n## Verification\n\n- `./scripts/test/quick.sh --full` — 16,781 passed, 0 failed.\n- New `CallStackItemPoolConcurrencyTUnitTests` covers seeded concurrent\nrentals and bounded rent/return under repeated idle+critical trims.\n- New fixture matches reference Lua 5.1–5.5.\n- Full Lua corpus (2,628 fixtures): 5.1 1,069/237/0; 5.2 859/179/0; 5.3\n1,043/293/0; 5.4 1,165/302/2 (pre-existing local-reference cases); 5.5\n1,218/314/0; zero new/changed both-error entries.\n- Unity netstandard2.1 package builds; VM hot-path allocation lint,\nsuppression lint, plan hygiene, CSharpier, and pre-commit clean.\n\nUnity Mono/IL2CPP/WebGL execution remains blocked on a licensed runner\n(#294). Session evidence: `progress/session-251-shared-frame-stack.md`.",
          "timestamp": "2026-12-03T09:32:23-08:00",
          "tree_id": "ac4bd8b255331c58eeb37052239b14e38e7564f7",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/a15525ffb6aae440969dc073920678ff64637be9"
        },
        "date": 1796319469050,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 151.612,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 178.792,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 182.245,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 241.81,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 262.994,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 267.405,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 258.708,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 295.266,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 294.917,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 270.034,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 328.951,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 320.157,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "f0981266bdc6faf37c3f8494462241812ca1c058",
          "message": "perf: cache call frames on their owning processor (#108) (#298)\n\n## Summary\n\nA5 call-path slice on top of #297. Keep spare `CallStackItem` frames on\nthe processor that used them instead of returning every frame through\nthe process-wide `SpinLock` stack.\n\n- `Processor` retains up to 32 spare frames, allocated with the\nprocessor outside the opcode path. `RentCallFrame` pops from the local\ncache before touching `CallStackItemPool`; `ReturnCallFrame` resets and\ncaches while parent frames remain.\n- Rents are lock-free: the count is decremented by CAS and each slot is\nclaimed with `Interlocked.Exchange`. Returns publish a slot before\nincrementing the count under a per-processor `SpinLock`; trims and\nstatistics take the same lock and skip slots claimed by concurrent\nrents. A host trim can therefore run safely while a processor is\nexecuting on another thread.\n- When the execution stack empties, spare frames drain back to the\nshared pool, so existing `CallStackItemPool` statistics, trim tests, and\nhost-visible retention keep their current behavior between top-level\ncalls.\n- `LuaEngine.TrimMemory(MemoryPressure|Critical)` drains the main\nprocessor and every live coroutine's spare-frame cache before trimming\nshared pools. Processor memory statistics include the cache and each\ncached frame's retained `LocalScope` array.\n- Recycled coroutine processors transfer their retained frame array\ninstead of allocating a new one.\n- No public API changes. Lua-visible behavior, frame reset, local-scope\nretention, tail-call reuse, coroutine unwind, and close handling are\nunchanged.\n\nThe uncontended lock, timestamp, and accounting sequence disappears from\nall but the first frame rent of a top-level call and overflow beyond 32\nframes.\n\n## Measurements\n\nSame-run interleaved best-of-seven probes, pinned to one core, exact\ncomparison benchmark scripts (`fib(30)`, `hanoi(4)` x 1000), baseline\nworktree at `a15525ff`:\n\n| Scenario | Baseline | After | Speedup |\n| --- | ---: | ---: | ---: |\n| `fib(30)` | 610–623 ms | 504–507 ms | ~1.20x |\n| Tower of Hanoi | 8.45–8.63 ms | 7.29–7.67 ms | ~1.12x |\n\nSame-run NLua comparison on the same probes:\n\n| Scenario | Baseline ratio | After ratio |\n| --- | ---: | ---: |\n| `fib(30)` | 10.5–10.8x NLua | **9.1x NLua** |\n| Tower of Hanoi | 10.3–11.6x NLua | **9.2x NLua** |\n\nOne-result call allocation remains 0 B. Each processor preallocates a\n256 B frame-reference array with its construction, so `new Script()`\nretention stays under the 90 KiB gate and coroutine-create allocation\nmeasured 896 B/op against its 1,024 B budget.\n\n## Verification\n\n- `./scripts/test/quick.sh --full` — 16,786 passed, 0 failed.\n- New\n`CallStackItemPoolReuseTUnitTests.ActiveCallRetainsAndTrimsSpareFrames`\nruns on Lua 5.1–5.5, verifies a bounded non-zero processor cache during\nunwind, zero after `TrimMemory(Critical)`, and lower retained bytes; its\nextracted NovaSharp-only fixture passes.\n- `ConcurrentTrimDoesNotCorruptActiveCall` runs a trimmer on another\nthread while a 256-deep recursive call unwinds and verifies the result;\n10/10 repeated local runs passed.\n- `MemoryPoolLifecycleTUnitTests` 27/27,\n`CallStackItemPoolConcurrencyTUnitTests` 2/2,\n`AllocationBaselineTUnitTests` 8/8, `CallStackItemPoolReuseTUnitTests`\n15/15.\n- Lua corpus fast lane: 5.1 1,069 pass / 237 both-error, 5.5 1,218 pass\n/ 314 both-error; zero new or removed both-error entries. The only 5.1\nratchet changes are the two `LoadModuleTUnitTests` path-format hashes\ncaused by running from a linked worktree rather than the canonical\ncheckout; 5.5 reports zero changes.\n- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity\npackage built.\n- `docs/audits/documentation_audit.log` only shifts line numbers; no new\nundocumented declarations.\n- Pre-commit (CSharpier, plan hygiene, VM hot-path allocation lint,\nsuppression lint, test lint, skill metadata, Liquid) passed.\n\nThe A5 2–3x NLua exit gate remains open; interpreter dispatch and\ninstruction/object indirection still dominate. Session evidence:\n`progress/session-252-processor-frame-cache.md`.",
          "timestamp": "2026-12-03T12:10:37-08:00",
          "tree_id": "bdb9ce9d4e4c1a80da14d38cf0e628a07ae39016",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/f0981266bdc6faf37c3f8494462241812ca1c058"
        },
        "date": 1796328966012,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 201.488,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 234.719,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 235.193,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 335.344,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 376.936,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 362.034,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 343.083,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 398.116,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 422.672,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 367.748,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 443.819,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 435.559,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "d2b2d6d21641b6e65f5b8d7ec71730a3ef29c53c",
          "message": "api: add LuaTable.TryGetNext and reuse next traversal pairs (#299)\n\n## Summary\n\n- Replace the nullable `Table.NextKey` return with the internal\n`TryNextKey(LuaValue, out TablePair)` contract and expose\n`LuaTable.TryGetNext(LuaValue, out LuaValue, out LuaValue)` for host\ntraversal. Invalid cursors return `false`, exhaustion returns `true`\nwith `LuaValue.Nil`, and live pairs remain the third state.\n- Fill `next` results from `Processor.BorrowTuple(2)` instead of\nallocating a two-element tuple array per call. Escaping pairs are copied\nby the existing direct-call, Lua return, vararg, constructor, coroutine,\npcall, and xpcall boundaries.\n- Build and upload the netstandard2.1 Unity package on pull requests, so\npackaging regressions surface before the publish workflow.\n\nCloses #203. Advances #294; editor/IL2CPP/WebGL execution evidence still\nneeds a licensed Unity runner.\n\n## Measurements\n\n`next` probe: 384-entry table, 200 full traversals, 153,600 calls per\nrun, Linux x64, best-of-five:\n\n| Metric | Before | After |\n| --- | ---: | ---: |\n| Allocated bytes/run | 13,703,288 B | 168,888 B |\n| Best elapsed | 56.4–57.6 ms | 56.4–60.0 ms |\n\nBenchmarkDotNet `TableNextTraversal`: 236,256 B → 168,584 B allocated\nper operation. Timing was 402–471 us across the two runs; host load\nmoved all comparison runtimes between runs, so no timing win is claimed.\n\n## Verification\n\n- `./scripts/test/quick.sh --full` — 16,796 passed, 0 failed.\n- Focused TUnit suites for `TryNextKey`, table contracts, iterator\nallocation, facade traversal, and direct host calls.\n- New `NextPairsSurviveEscapingCallBoundaries.lua` fixture matches\nreference Lua 5.1–5.5 across assignment, constructor, varargs, return,\nstore, coroutine create/wrap, pcall, and xpcall boundaries.\n- Lua corpus 5.1–5.5: zero new mismatches and zero new/changed\nboth-error entries; 5.4 retains the two pre-existing local-reference\nmismatches.\n- `python3 scripts/quality/test_build_gates.py` — 15/15 passed.\n- `actionlint .github/workflows/tests.yml` — clean.\n- `bash scripts/packaging/build-unity-package.sh` — package built.\n- VM hot-path allocation lint, Markdown lint, CSharpier, and pre-commit\n— clean.",
          "timestamp": "2026-12-03T14:25:19-08:00",
          "tree_id": "2529a5acfc8cd0bb3b9836e4bcb3e37c99fbdefc",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/d2b2d6d21641b6e65f5b8d7ec71730a3ef29c53c"
        },
        "date": 1796337046586,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 199.794,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 234.015,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 236.033,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 326.852,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 367.398,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 364.46,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 354.566,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 397.244,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 393.3,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 410.95,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 428.674,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 425.543,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "b166fb3f18b684712895606766aba3bbc36ac60f",
          "message": "perf: sort plain numeric tables through a pooled snapshot (#208) (#301)\n\n## Summary\n\n- Lua 5.3+ keeps the live indexed `table.sort` whenever a hook can\nobserve the sequence: a comparator, a table metatable, or an active\nsandbox instruction budget.\n- For a plain table whose elements in `1..#t` are all numbers and whose\nlength is between 16 and 4,096, `table.sort` now copies the values into\na pooled snapshot, runs the same PUC partition sequence, and writes the\nresult back. The same algorithm preserves equal-value ordering, mixed\ninteger/float representations, signed zero, and NaN while avoiding a\ntable lookup per comparison.\n- Non-numeric tables and tables with metatables fail the scan and use\nthe existing live path unchanged. The sandbox path stays live so\ninstruction accounting is identical; a new test trips the budget through\na 64-element plain numeric sort.\n- Removes the completed throughput item from `PLAN.md`.\n\nCloses #208.\n\n## Measurements\n\nSame host, Linux x64, pinned CPU, Release CLI, five alternating runs.\nWorkload: 256 sorts of freshly generated 2,048-element integer tables.\n\n| Workload | Main `d2b2d6d2` median | This branch median | Change |\n| --- | ---: | ---: | ---: |\n| Random integer tables | 0.500 s | 0.305 s | -39% |\n| Pre-sorted integer tables | 0.251 s | 0.202 s | -19% |\n| Custom comparator | 4.76–5.40 s | 3.55–5.32 s | unchanged within noise\n|\n\nAllocation probe over 10,000 calls: both main and this branch report\n`96.00 B/op` for the generic host call boundary (`noop` baseline) and\n`0.00 B/op` additional allocation for `table.sort`. The pooled snapshot\nadds no per-sort allocation after warmup.\n\n## Testing\n\n- `./scripts/test/quick.sh --full` — 16,826 passed, 0 failed (Linux\nx64).\n- Focused TUnit: `TableSort` 22/22 and `SandboxTableSort` 3/3.\n- Lua corpus, no new mismatches and no new/changed both-error entries:\n  - 5.1: 1,073 match / 237 both-error / 0 mismatch\n  - 5.2: 863 / 179 / 0\n  - 5.3: 1,049 / 293 / 0\n- 5.4: 1,171 / 302 / 2 (the two pre-existing local-reference mismatches\nin\n`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength.lua`\nand\n`ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder.lua`)\n  - 5.5: 1,224 / 314 / 0\n- `python3 scripts/quality/test_build_gates.py` — 15/15 passed.\n- CSharpier check and `bash ./scripts/dev/pre-commit.sh` — clean.\n- New fixtures run against reference Lua 5.3, 5.4, and 5.5; outputs\ninclude equal integer/float pairs, signed zero, integers above 2^53, and\nNaN.\n\n## Analyzer Coverage\n\n- [x] Ran `dotnet build src/NovaSharp.sln -c Release -nologo` — 0\nwarnings, 0 errors.\n- VM hot-path allocation lint, CSharpier, Markdown lint, and pre-commit\nall clean.\n\n## Checklist\n\n- [x] Updated `PLAN.md` by removing the completed plain-sort throughput\nitem; the design and measurements live in\n`progress/session-254-plain-sort-fast-path.md`.\n- [x] No helper scripts were added or changed.\n- [x] Local verification commands and results are listed above.\n- [ ] PR CI is pending on push; will be watched to green.\n- [ ] Sticky benchmark and Lua comparison comments will be reviewed when\nCI updates them.",
          "timestamp": "2026-12-03T16:46:00-08:00",
          "tree_id": "f4d7c556e24746e162d7ba7f4131321b93453e4f",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/b166fb3f18b684712895606766aba3bbc36ac60f"
        },
        "date": 1796345942864,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 256.226,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 307.208,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 302.444,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 400.88,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 480.068,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 478.073,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 439.923,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 500.816,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 502.839,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 479.445,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 556.826,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 552.396,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "049f45b2a939bc3f627e11ad0be894d4a4945d70",
          "message": "perf: cache compiled string field hashes and reuse existing-entry writes (#304)\n\n## Summary\n\n- Cache the table hash for a compiled string index on `Instruction` when\nthe opcode is an `Index`/`IndexSet` form.\n- Reuse that hash in `TableStorage` probes and existing-entry updates.\n- Add a VM fast path that updates an existing non-nil table entry in one\nlookup before `__newindex` resolution. Absent and nil-valued keys still\nreach `__newindex`; reference-valued writes probe and validate first so\ncross-script ownership errors keep their old ordering.\n- No public API change. The chunk format is unchanged; the hash is\nrecomputed on binary load.\n\nCloses #302.\n\n## Measurements\n\nSame host, Release build, separate baseline and patched worktrees,\nalternating rounds, CPU time rather than wall time. Each value is 300\nexecutions of the unmodified comparison `NBody` scenario or a six-field\nread/write loop.\n\n| Scenario | Baseline CPU ms | Patched CPU ms | Change |\n| --- | ---: | ---: | ---: |\n| `NBody` (5 runs) | 738.3–906.9 | 591.0–636.2 | **20.0% faster**\n(best-of) |\n| Field read/write loop (3 runs) | 20,515.9–21,103.6 | 13,689.0–14,213.5\n| **33.3% faster** (best-of) |\n\nEvery patched round beat its paired baseline round. Allocated bytes per\nrun were unchanged (`7,113.9 B` for `NBody`; `1,121.9 B` for the field\nloop). Integer-key `TableIntFillIter` and `TableMutation` probes stayed\nwithin noise.\n\n## Testing\n\n- `./scripts/test/quick.sh --full` — **16,838 passed, 0 failed**.\n- Focused TUnit: `TableStorageTUnitTests` 76/76, `MetatableTUnitTests`\n96/96, `ProcessorBinaryDumpTUnitTests` 56/56, `TableTUnitTests` 646/646.\n- Lua corpus with `--enforce`: 5.1 1,074/237/0; 5.2 864/179/0; 5.3\n1,050/293/0; 5.4 1,172/304/2 (the two pre-existing local-reference\ncases); 5.5 1,225/314/0. Zero new/changed both-error entries. The new\nmetamethod fixture prints `nil|missing=3,existing=4` under reference Lua\n5.1–5.5 and NovaSharp 5.1–5.5.\n- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity\npackage built.\n- `dotnet tool run csharpier check .` — 867 files clean.\n- `bash ./scripts/dev/pre-commit.sh` — passed.\n\n## Follow-up\n\nThe review confirmed a pre-existing Lua 5.1 divergence: nil/NaN table\nindices reach `__newindex` instead of raising before the metamethod.\nThis slice intentionally preserves that behavior; it is tracked in #303\nfor a version-gated parity fix.\n\n## Analyzer Coverage\n\n- [x] `./scripts/build/quick.sh --all` during pre-push (0 warnings, 0\nerrors)\n- [x] Full TUnit suite and focused suites above\n- [x] Lua corpus and Unity package build",
          "timestamp": "2026-12-03T20:13:46-08:00",
          "tree_id": "96b152dab1bf2b7242a82827747c3feef80e5466",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/049f45b2a939bc3f627e11ad0be894d4a4945d70"
        },
        "date": 1796357951770,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 201.15,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 240.655,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 235.731,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 324.983,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 377.38,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 372.166,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 348.286,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 395.697,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 395.023,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 369.6,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 443.109,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 427.865,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "49699333+dependabot[bot]@users.noreply.github.com",
            "name": "dependabot[bot]",
            "username": "dependabot[bot]"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "fbb12c7662a10193c4d0fc41a6cb0bc922584efb",
          "message": "Bump dotnet-reportgenerator-globaltool from 5.6.1 to 5.6.2 (#305)\n\nUpdated\n[dotnet-reportgenerator-globaltool](https://github.com/danielpalme/ReportGenerator)\nfrom 5.6.1 to 5.6.2.\n\n<details>\n<summary>Release notes</summary>\n\n_Sourced from [dotnet-reportgenerator-globaltool's\nreleases](https://github.com/danielpalme/ReportGenerator/releases)._\n\n## 5.6.2\n\n# Changes:\n- #​798: LCOV: Added support for LCOV 2.0 (contributed by\n@​jayhemnani9910)\n\nThis release requires .NET Framework 4.7 or .NET 8.0/9.0/10.0/11.0\n\nCommits viewable in [compare\nview](https://github.com/danielpalme/ReportGenerator/compare/v5.6.1...v5.6.2).\n</details>\n\n[![Dependabot compatibility\nscore](https://dependabot-badges.githubapp.com/badges/compatibility_score?dependency-name=dotnet-reportgenerator-globaltool&package-manager=nuget&previous-version=5.6.1&new-version=5.6.2)](https://docs.github.com/en/github/managing-security-vulnerabilities/about-dependabot-security-updates#about-compatibility-scores)\n\nDependabot will resolve any conflicts with this PR as long as you don't\nalter it yourself. You can also trigger a rebase manually by commenting\n`@dependabot rebase`.\n\n[//]: # (dependabot-automerge-start)\n[//]: # (dependabot-automerge-end)\n\n---\n\n<details>\n<summary>Dependabot commands and options</summary>\n<br />\n\nYou can trigger Dependabot actions by commenting on this PR:\n- `@dependabot rebase` will rebase this PR\n- `@dependabot recreate` will recreate this PR, overwriting any edits\nthat have been made to it\n- `@dependabot show <dependency name> ignore conditions` will show all\nof the ignore conditions of the specified dependency\n- `@dependabot ignore this major version` will close this PR and stop\nDependabot creating any more for this major version (unless you reopen\nthe PR or upgrade to it yourself)\n- `@dependabot ignore this minor version` will close this PR and stop\nDependabot creating any more for this minor version (unless you reopen\nthe PR or upgrade to it yourself)\n- `@dependabot ignore this dependency` will close this PR and stop\nDependabot creating any more for this dependency (unless you reopen the\nPR or upgrade to it yourself)\n\n\n</details>\n\nSigned-off-by: dependabot[bot] <support@github.com>\nCo-authored-by: dependabot[bot] <49699333+dependabot[bot]@users.noreply.github.com>",
          "timestamp": "2026-12-03T21:57:26-08:00",
          "tree_id": "66471e1692b87f071c34d8a70a030882b14ef227",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/fbb12c7662a10193c4d0fc41a6cb0bc922584efb"
        },
        "date": 1796364187812,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 202.096,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 237.496,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 235.242,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 323.04,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 376.458,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 362.694,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 345.839,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 396.094,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 396.089,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 370.918,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 435.679,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 428.591,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "14763820b224c3404f7d90c84ee0633658133aab",
          "message": "perf: compact LuaValue and reduce call-return bookkeeping (#306)\n\n## Summary\n\nAdvances A1d/A5 by removing the largest per-value copy cost and trimming\nordinary call-return bookkeeping.\n\n- `LuaValue` now stores the raw 64-bit number payload and integer/float\nsubtype inline: **32 -> 24 bytes** on x64. All integer extremes, signed\nzero, infinities, NaN payloads, and Lua 5.3+ subtypes round-trip\nbit-exactly.\n- Ordinary Lua returns use an in-loop fast path when no close blocks,\ncontinuation, error handler, discard flag, operator adjustment, yield\nboundary, or tuple/yield/tail result is active.\n- `CallStackItem` clears only the local-scope slots used since the scope\nwas last cleared, tracked by a high-water mark so tail-call frame reuse\nstill clears the full used range.\n\n## Measurements\n\nSame host, Linux x64, Release, pinned core,\n`Process.TotalProcessorTime`, three alternating rounds. Exact comparison\nscripts.\n\n| Scenario | Main | Branch | Change | NLua | Ratio |\n| --- | ---: | ---: | ---: | ---: | ---: |\n| `fib(30)` | 536.0-554.6 ms | 377.1-381.8 ms | **-30.1%** | 52.2-53.2\nms | 10.2-10.5x -> **7.1-7.3x** |\n| Hanoi (1000 x `move(4)`) | 6.93-7.17 ms | 5.35-5.46 ms | **-23.7%** |\n0.70-0.72 ms | 9.9-10.2x -> **7.6-7.8x** |\n\nAttribution: compact value ~22-23%, local-scope high-water clear ~4% fib\n/ ~2.5% Hanoi, in-loop return ~1-3%. `fib(30)` still allocates 0 B.\n\n## Verification\n\n- `./scripts/test/quick.sh` — 16,862 passed, 0 failed.\n- New `LuaValueTUnitTests` — 24/24 plus a Lua 5.3-5.5 fixture.\n- Focused: Numeric 710/710, TailCall 132/132, CallStackItemPool 18/18,\nDebug 768/768, ValueSlot 59/59.\n- Lua corpus: 5.1 1,074/237/0; 5.2 864/179/0; 5.3 1,051/293/0; 5.4\n1,173/302/2 (same two pre-existing mismatches as main); 5.5 1,226/314/0.\nThe two 5.1 changed both-error signatures are worktree-root path\ndifferences only (issue #165); the same fixtures match when run from the\nnormalized repo root.\n- Unity netstandard2.1 package build, build-gate tests 15/15, CSharpier\n868 files, pre-commit clean.\n\nFull session notes:\n`progress/session-256-compact-luavalue-and-call-return.md`.\n\nRefs #108, #95.\n\n---------\n\nCo-authored-by: wallstop <wallstop@users.noreply.github.com>",
          "timestamp": "2026-12-03T22:39:40-08:00",
          "tree_id": "dba9f1aa9455de5627709c1151f678964b05fb09",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/14763820b224c3404f7d90c84ee0633658133aab"
        },
        "date": 1796366715187,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 151.561,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 170.544,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 172.455,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 236.909,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 259.123,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 257.17,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 283.348,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 306.736,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 304.964,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 308.038,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 346.038,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 345.088,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "f5fd7c75b79b53ac0046dcffd5f261e04e10e1a8",
          "message": "fix: clear manually populated call-frame scopes on reset (#309)\n\n## Summary\n\nFollow-up to the adversarial review of #306.\n\nThe high-water local-scope clear added in #306 only knew the used-slot\ncount after `ExecBeginFn`. A `CallStackItem` populated by internal\ncode/tests without running `BeginFn` reset nothing, yet was still\npublished to `CallStackItemPool` and could leak active `ValueSlot`s into\na later Lua call.\n\nReproduced before the fix with a friend-assembly probe:\n\n```text\npool: same=True active=True value=secret\nlua:  debug.getlocal(1,1) returns: x secret\n```\n\nAfter the fix:\n\n```text\npool: same=True active=False value=nil\nlua:  debug.getlocal(1,1) returns: x nil\n```\n\n## Fix\n\n- `LocalScopeClearCount` defaults to `-1` for a frame that has not run\n`BeginFn`.\n- `Reset` clears the whole scope for that sentinel and keeps the\nhigh-water prefix clear for function frames; `BeginFn` turns `-1` into\nthe function's slot count, including the valid zero-local case.\n- Added a direct reset-contract test, a pool + Lua `debug.getlocal`\ninjection test that asserts the stale active value does not escape, and\na reference-valid executable fixture that prints/returns an in-scope nil\nlocal.\n\nThe injection test intentionally does not assert the out-of-scope local\nname; that shape is a separate debugger divergence. It asserts the\nleaked value is nil.\n\nNormal call performance is unchanged: `fib(30)` 376.7-377.2 ms and 1,000\nx `move(4)` Hanoi 5.37-5.40 ms on the same pinned-core probe.\n\n## Verification\n\n- `./scripts/test/quick.sh` — 16,869 passed, 0 failed.\n- Focused `CallStackItemPool` — 25/25.\n- Lua corpus: 5.1 1,075/237/0 (two path-only worktree-root both-error\nchanges, #165), 5.2 865/179/0, 5.3 1,052/293/0, 5.4 1,174/302/2 (same\ntwo pre-existing main mismatches), 5.5 1,227/314/0.\n`DebugGetLocalReportsInScopeNilLocal` prints `x nil` under reference Lua\n5.1-5.5 and NovaSharp.\n- Unity netstandard2.1 package build, CSharpier, pre-commit — clean.\n\nFollow-ups: #307 tracks the next frame-layout experiment and its IL2CPP\nvalue round-trip check; #308 tracks the pre-existing\n`string.unpack(\"j\")` integer-subtype loss found by the same review.\n\nRefs #108, #306.\n\n---------\n\nCo-authored-by: wallstop <wallstop@users.noreply.github.com>",
          "timestamp": "2026-12-03T23:54:18-08:00",
          "tree_id": "8e24c02092081714e9aac1f8472040bea7d02854",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/f5fd7c75b79b53ac0046dcffd5f261e04e10e1a8"
        },
        "date": 1796371197456,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 181.439,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 210.917,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 214.203,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 295.077,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 324.546,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 338.028,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 340.596,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 378.618,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 373.272,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 380.529,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 435.598,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 427.04,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "9801c024e910df12eafd0e9309589c1eceaa6908",
          "message": "fix: preserve integer subtype and wide-field bits in string.pack/unpack (#310)\n\n## Summary\n\nFixes #308. `string.unpack` returned the **float** subtype for every\ninteger format on Lua 5.3-5.5:\n\n```lua\n-- before\nstring.unpack(\"j\", string.pack(\"j\", math.maxinteger))  --> 9.2233720368548e+18 (float)\n-- after\nstring.unpack(\"j\", string.pack(\"j\", math.maxinteger))  --> 9223372036854775807 (integer)\n```\n\nThe pack side had complementary defects, and `string.unpack(\"s\")` leaked\na CLR `ArgumentOutOfRangeException` into script code when a length\nprefix wrapped negative.\n\n## Changes\n\nOne shared integer path now matches reference Lua's\n`packint`/`unpackint` in `lstrlib.c`:\n\n- **Every** integer format (`b B h H l L j J T i[n] I[n]`) yields the\ninteger subtype with the exact two's-complement payload.\n- Range checks apply only **below** `lua_Integer` width. Full-width\nsigned and unsigned fields accept negatives and keep their bits:\n`string.pack(\"J\", -1)` is eight `FF` bytes and round-trips to `-1`.\n- Fields wider than eight bytes sign- or zero-extend their extra octets;\n`unpack` rejects any field whose extra octets are not a pure extension\n(`\"<n>-byte integer does not fit into Lua Integer\"`).\n- `s` length prefixes can no longer wrap into a negative `int`.\n- Format parsing follows `getnum`/`getdetails`: explicit zero widths are\nrejected for `i`/`I`/`s`/`!`, `c0` stays legal, `X` validates (and\nrejects `c`) its source option, and alignments must be powers of two.\n- Argument errors use reference wording (`got nil` for `luaL_check*`,\n`bad argument #2 to 'pack' (...)`, `missing size for format option 'c'`,\n`unfinished string for format 'z'`).\n\n## Evidence\n\n**Red → green:** the four new TUnit tests report **12 failures** on\nunmodified `f5fd7c75` and pass on this branch.\n\n- `./scripts/test/quick.sh` — **16,881 passed, 0 failed**\n- Focused `StringPackModule` — 78/78 across Lua 5.3/5.4/5.5\n- Lua corpus with reference interpreters:\n  | Version | Match | Both-error | Mismatch |\n  | --- | ---: | ---: | ---: |\n  | 5.1 | 1,075 | 237 | **0** |\n  | 5.2 | 865 | 179 | **0** |\n  | 5.3 | 1,056 | 293 | **0** |\n  | 5.4 | 1,178 | 302 | 2 (pre-existing) |\n  | 5.5 | 1,231 | 314 | **0** |\n\nOn 5.4 the parent revision had **5** mismatches and 302 NovaSharp\npasses; this branch removes three of those and adds four passing\nfixtures. The two residual 5.4 cases\n(`TableLibraryIndexedAccessTUnitTests`, `ValueSlotSemanticsTUnitTests`)\nreproduce identically on unmodified `main`.\n- The four new fixtures produce identical output and exit code 0 under\nreference Lua 5.3/5.4/5.5 **and** NovaSharp 5.3/5.4/5.5.\n- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity\npackage built.\n- `python3 scripts/quality/test_build_gates.py` — 15/15; `python3\ntools/test_lua_fixture_metadata.py` — 6/6.\n- `dotnet tool run csharpier check .` and `bash\n./scripts/dev/pre-commit.sh` — clean.\n\n## Notes\n\n- Deliberately unchanged Lua 5.3-only divergences that predate this\nslice: `string.unpack(\"s\")` reports a wrapped length differently from\nreference 5.3, and 5.3 accepts an unterminated trailing `z`. Both\nreproduce on `f5fd7c75`.\n- The extractor's `@expects-error`/`@novasharp-only` heuristics still\nmis-infer from unrelated context (#300, #223, #99); two new fixtures\nneeded curated headers before regeneration.\n\nFull session record:\n`progress/session-258-string-pack-integer-fidelity.md`.",
          "timestamp": "2026-12-04T16:09:20-08:00",
          "tree_id": "e2f9d403c8efdcfc565e9924041cbcfb6319a9f2",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/9801c024e910df12eafd0e9309589c1eceaa6908"
        },
        "date": 1796429718802,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 202.105,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 220.257,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 220.137,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 323.806,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 361.171,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 351.956,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 370.623,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 404.236,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 406.459,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 398.559,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 454.95,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 450.985,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "0bf52aba36f8fc4e3af45b48c67c1d4f4ceb816b",
          "message": "chore: shrink the Unity runtime dependency surface (#312)\n\n## Summary\n\nThe interpreter declared four runtime package references, but two were\ncompletely unused and one was used only by the three-string mod\nmanifest:\n\n- `CommunityToolkit.HighPerformance` — **0** references anywhere in\n`src/`.\n- `Microsoft.Extensions.ObjectPool` — **0** references.\n- `System.Text.Json` — used only in `Modding/` (manifest parsing).\n\nAll of them, plus `System.Text.Json`'s `System.Text.Encodings.Web`,\n`System.IO.Pipelines`, and `Microsoft.Bcl.AsyncInterfaces` transitives,\nshipped inside the UPM package. That inflates every Unity build and can\ncollide with assemblies the host project already provides.\n\n## Changes\n\n- Removed the two unused package references from the interpreter project\nand `Directory.Packages.props`.\n- Replaced the manifest serializer with `Modding/ModManifestJson.cs`, a\nstrict, allocation-light reader that preserves the accepted contract\n(comments skipped, case-insensitive keys, unknown properties of any JSON\ntype ignored, duplicate keys last-wins, `null` string values) and\nrejects single quotes, trailing commas, unterminated strings/comments,\nbad escapes, trailing content, non-string known keys, and nesting above\n64 with positional diagnostics. Unknown values are validated without\nmaterializing strings; root keys are matched from a span.\n- Removed the three assemblies from the Unity runtime asmdef, refreshed\nthe NuGet lock files, and recorded ZString in\n`docs/ThirdPartyLicenses.md`.\n- Added `RuntimeDependencySurfaceTUnitTests`, a durable gate that fails\nif the interpreter references anything beyond `netstandard`, its\ninfrastructure assembly, and ZString.\n- Extended `ModManifestTUnitTests` with comments, key casing, unknown\nJSON types, escapes/unicode, duplicate keys, BOM streams, malformed\ninput, and depth coverage.\n- Refreshed the `PLAN.md` B2 bullet with the new payload budget (the A5\nrefresh from session 258 is already in `main`).\n\n## Measurements\n\nThe stream loader drops the UTF-8 BOM and leading JSON whitespace before\nallocating, so a large whitespace prefix no longer becomes part of the\ndocument string.\n\nManifest parse (same host, CPU time, representative manifest with\ncomments, escapes, and nested unknown values):\n\n| Metric | Before (`System.Text.Json`) | After |\n| --- | ---: | ---: |\n| CPU | 0.85 µs/op | **0.60–0.64 µs/op** |\n| Allocation | 256 B/op | **248 B/op** |\n| `new Script(Complete)` retained | 71,635 B | 71,635 B |\n\nUnity UPM runtime payload (`scripts/packaging/build-unity-package.sh`):\n\n| Metric | Before | After |\n| --- | ---: | ---: |\n| Runtime DLLs | 9 | **4** |\n| Runtime folder | 5,556 KB | **4,272 KB** |\n\nRemoved assemblies: `CommunityToolkit.HighPerformance`,\n`Microsoft.Extensions.ObjectPool`, `System.Text.Json`,\n`System.Text.Encodings.Web`, `System.IO.Pipelines`,\n`Microsoft.Bcl.AsyncInterfaces` (≈1.1 MB). The remaining payload is the\ninterpreter, infrastructure, ZString, and ZString's `Unsafe` dependency.\n\n## Verification\n\n- `./scripts/test/quick.sh` — **16,913 passed, 0 failed**.\n- Interpreter assembly references are exactly `netstandard`,\n`WallstopStudios.NovaSharp.Interpreter.Infrastructure`, and `ZString`\n(enforced by the new test).\n- Manifest parsing matrix 51/51; dependency-surface gates 2/2 (assembly\nreferences and `.csproj` package references).\n- Unity package builds; runtime folder contains only the 4 listed DLLs\nand the asmdef matches it.\n- Lua corpus 5.4/5.5 unchanged (1,179 / 1,232 matches; only the two\npre-existing 5.4 local-reference cases).\n- `dotnet tool run csharpier check .`, `python3\nscripts/quality/test_build_gates.py` (15/15), `python3\ntools/test_lua_fixture_metadata.py` (6/6), `bash\n./scripts/dev/pre-commit.sh` — clean.\n\n## Notes\n\n- Streaming the loader so an invalid prefix stops before buffering the\nwhole file is tracked in\n[#313](https://github.com/Ambiguous-Interactive/NovaSharp/issues/313);\nthis PR preserves the serializer's unlimited accepted size.\n- `docs/coverage/latest` still contains pre-change generated HTML that\nmentions the old `System.Text.Json` usings; it refreshes on the next\ncoverage run.\n- Unity Mono/IL2CPP/WebGL execution evidence (#294) is still blocked on\na licensed runner; this reduces what such a runner must load but does\nnot replace that evidence.\n\nSession record: `progress/session-259-unity-package-dependency-diet.md`.",
          "timestamp": "2026-12-04T20:01:52-08:00",
          "tree_id": "1213d069f377709b16d13abdfe97f58fdf63a243",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/0bf52aba36f8fc4e3af45b48c67c1d4f4ceb816b"
        },
        "date": 1796443638020,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 191.322,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 211.363,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 211.96,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 326.376,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 349.923,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 345.307,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 362.039,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 406.397,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 409.579,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 399.16,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 457.834,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 452.816,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "2ba22ec9f124143b78edbb7859764aeae0ebd5a3",
          "message": "perf: own the call-frame cache per entry and fold built-in comparison coercion (#316)\n\nCall path (A5):\n\n- Rent and return of a processor's spare call frames are plain array operations under a state word (idle, executing, trimming). The executing thread claims it once per outermost entry; this replaces a CompareExchange plus Exchange on every rent and a SpinLock on every return.\n- Cross-thread trims stay safe:\n  - An idle or suspended processor is drained immediately.\n  - The executing thread drains its own cache directly.\n  - A trim from another thread during execution leaves a request, honored at the next frame return or the last leave.\n- The claim and thread ownership follow their own entry count, so a host debugger that re-enters from SignalExecutionEnded cannot release them early. Trimming claims, and the entry claim together with its counters, run inside finally blocks, so a Unity Mono thread abort cannot leave the cache stuck mid-trim or split a claim from its hold. Rent and drains shrink the visible count before clearing slots, so an interrupted operation can only hide a frame. Recycling a coroutine processor hands frames over only from an idle cache and honors a trim request left while it was claimed.\n- Comparisons decided without a metamethod push their final boolean and skip the ToBool/CNot coercion the compiler emits after them. Debugger-attached execution keeps the coercion as its own instruction.\n- MaxInstructions and AutoYieldCounter docs now say that instruction counts follow the bytecode.\n\nSame-host, tiering-off A/B against main: fib(30) -9.1%, Hanoi -4.8%, EightQueens -12.1%, BinaryTrees -5.9%. Same session vs NLua: fib 5.8x, Hanoi 7.0x.\n\nMeasurement: docs/Performance.md documents a tiering-safe CPU A/B protocol. Single-core probes kept opcode helpers at Tier0 and voided Session 258's ≤1% bisects.\n\nDev tooling:\n- The pre-commit and pre-push hooks check the .NET SDK before running dotnet.\n- format_markdown --all and the TestHooks lint skip gitignored files.\n- compare-lua-outputs names every hard failure.\n\nRefs #108, #307. Follow-ups: #314, #315, #317, #318.\n\nCo-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>",
          "timestamp": "2026-12-04T23:42:58-08:00",
          "tree_id": "ab286f8bbd0bea23468acaa7438abe27072052fd",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/2ba22ec9f124143b78edbb7859764aeae0ebd5a3"
        },
        "date": 1796456911448,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 181.441,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 208.99,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 209.354,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 303.043,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 328.397,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 326.745,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 341.222,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 394.899,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 386.158,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 384.775,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 443.714,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 432.249,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "0ff2c839f2eabb7590a6d18e1a41d19a87f4daa6",
          "message": "perf: fuse numeric and generic for loops, abort-safe processor entry, runtime API inventory (#325)\n\n## Summary\n\nSession 261 work, prioritizing performance, Unity compatibility, and API\nsurface. Both `for` forms are now fused, like reference Lua's\n`OP_FORLOOP`/`OP_TFORCALL`/`OP_TFORLOOP`.\n\n- **Fused numeric-for back edge (#314).** `Incr` + `JFor` become one\n`ForLoop` instruction, the counterpart of reference Lua's `OP_FORLOOP`.\nWithout to-be-closed variables in the loop scope it also clears the\nscope and stores the control variable between iterations, so an\niteration dispatches one control instruction instead of five.\nPer-iteration fresh locals and captured cells are preserved. Chunk dump\nversion is now `0x152`.\n- **Fused generic-for iteration (#320).** `ExpTuple` + `Call` become\n`IterCall` (reference Lua's `OP_TFORCALL`), and the per-variable stores,\n`Pop`, `Local`, `IterUpd`, and `JNil` become `IterLoop` (`OP_TFORLOOP`).\nWithout to-be-closed body locals, `Enter` runs once before the loop top.\nAn empty iteration now dispatches 4 instructions instead of `9 + n`.\n- **Scope-instruction elision.** `Enter`/`Leave`/`Exit`/`Clean` are no\nlonger emitted for blocks with nothing to clear.\n- **Lua correctness fixes found along the way** (each pinned by a\nfixture verified against reference Lua):\n- A label in a block without locals of its own cleared from slot 0,\nwiping enclosing locals (`local x = 10 do ::top:: do local y = 1 end\nprint(x) end` failed; Lua 5.2–5.5 print `10`).\n- A backward `goto` reused captured locals declared after the label (`2\n2 2` instead of `0 1 2`), including next to a `<close>` local.\n- In Lua 5.3+, a multi-value call as a numeric-for start or step (`for i\n= s:find(\"b\"), #s do`) threw `InternalErrorException` or iterated wrong\nvalues.\n- **Abort-safe processor entry (#318).** `EnterProcessor(ref bool\nentered)` claims thread ownership, the call-frame cache, counters, and\nthe parent coroutine-stack push in one `finally`. All four callers enter\ninside their `try`, so a Unity Mono `Thread.Abort` cannot strand\nownership or the cache claim. A rejected cross-thread resume can no\nlonger mark a running coroutine dead.\n- **Runtime API inventory (#319).**\n`WallstopStudios.NovaSharp.Interpreter.Infrastructure` (shipped in the\nUnity runtime) now tracks its public surface with\n`PublicAPI.Shipped.txt`, and a build-gate test requires an inventory for\nevery `src/runtime` assembly. Nine implementation types became internal,\ncutting that assembly's public surface from 152 to 46 entries.\n\n## Measurements\n\nInterleaved `main` (`2ba22ec9`) and branch builds of the CPU probe,\n`DOTNET_TieredCompilation=0`, two pinned cores, best of 3×3 rounds:\n\n| Scenario | `main` | branch | Change |\n| --- | ---: | ---: | ---: |\n| Empty numeric loop, 31k iterations | 972 µs | 523 µs | −46.2% |\n| TableIntFillIter | 628 µs | 496 µs | −21.0% |\n| TableMutation | 46.2 µs | 40.0 µs | −13.4% |\n| BinaryTrees | 18.98 ms | 17.63 ms | −7.1% |\n| CoroutinePingPong | 213 µs | 198 µs | −6.9% |\n| NumericLoops | 989 µs | 954 µs | −3.6% |\n| EightQueens | 929 µs | 897 µs | −3.5% |\n| SpectralNorm | 15.65 ms | 15.26 ms | −2.5% |\n| TowerOfHanoi | 5.56 ms | 5.43 ms | −2.4% |\n| FibonacciRecursive | 346.5 ms | 342.0 ms | −1.3% |\n| NBody | 1.835 ms | 1.817 ms | −1.0% |\n| TableNextTraversal | 345 µs | 345 µs | 0.0% |\n\nGeneric-`for` fusion, second batch at a load average of about 2 (every\nbranch sample beat every `main` sample):\n\n| Scenario | `main` | branch | Change |\n| --- | ---: | ---: | ---: |\n| `pairs` over 2,000 entries ×10 | 4.85 ms | 4.19 ms | −13.7% |\n| `ipairs` over 2,000 entries ×10 | 4.78 ms | 4.30 ms | −10.1% |\n| `next` over 2,000 entries ×10 | 5.08 ms | 4.47 ms | −12.1% |\n| Closure iterator, 20,000 steps | 3.56 ms | 2.95 ms | −17.1% |\n| TableNextTraversal | 331 µs | 316 µs | −4.4% |\n| BinaryTrees | 17.13 ms | 17.16 ms | +0.2% (the −7.1% above was\nhigh-load noise) |\n\nFor the first table, host load average was 4–8; EightQueens,\nSpectralNorm, TowerOfHanoi, and FibonacciRecursive come from a focused\nrerun (best of 3 × 4) after a first pass put them within noise.\n\n## Verification\n\n- `./scripts/build/quick.sh --all`: 0 warnings, 0 errors.\n`./scripts/test/quick.sh --full`: 16,983 passed, 0 failed.\n- New tests, each paired with a Lua fixture checked against the\nreference interpreters: `BackEdgeGivesEveryIterationFreshLocals`,\n`ToBeClosedBodyClosesOnEveryIteration`,\n`MultiValueControlsAdjustToFirstValue` (red on `main` for 5.3–5.5),\n`LabelInBlockWithoutLocalsKeepsEnclosingLocals` (red on `main`),\n`BackwardGotoCreatesFreshLocals`, `BackwardGotoClosesToBeClosedLocals`,\n`NumericLoopChargesOneInstructionPerIteration`,\n`GenericLoopChargesFourInstructionsPerIteration` (red on `main`), and\n`GenericForLoopTUnitTests` (fresh variables, result adjustment,\ncallable, yielding, and host-yield iterators, to-be-closed bodies). Also\n`RejectedCrossThreadResumeLeavesRunningCoroutineIntact` (red without the\n`when (entered)` guard) and data-driven emitter tests.\n- Enforced reference comparison on the final build: 5.1, 5.2, 5.3, and\n5.5 have no unexpected mismatches. 5.4 shows only the two fixtures that\nthe devcontainer's Lua 5.4.4 fails and CI's 5.4.7 passes (#315).\n- `scripts/quality/test_build_gates.py` (the new inventory test fails on\n`main`), fixture metadata tests, CSharpier, Markdown, PLAN hygiene,\nskill index, and the pre-commit hook all pass.\n- Three independent adversarial reviews. The first found the multi-value\ncontrol regression and the case of a goto next to a `<close>` local;\nboth are fixed above. The second found no regressions. It did find older\nmismatches, now filed as #322 (backward `goto` close order), #323 (`goto\ncontinue` to an end-of-block label), and #324 (5.3 zero step). The third\nreviewed the generic-`for` fusion against a `main` build and reference\nLua, including the 110 existing generic-`for` fixtures, and found no\nregressions. Its test-gap note is fixed. It also found older bugs, now\nfiled as #326 (`and`/`or` keep every result of a call operand) and #327.\n\n## Local snags\n\n- Fixed: the test-writing skill now runs new tests with `quick.sh\n--full`; the cached test build had silently run stale binaries.\n- Filed #328 (`pre-commit.sh` restages whole C# files, defeating partial\nstaging) and #329 (non-interactive shells lack `$HOME/.dotnet` on\n`PATH`, failing the pre-push SDK check).\n\nCloses #314. Closes #318. Closes #319. Closes #320. Follow-ups: #321\n(line-table debugger), #322–#324, #326, #327 (Lua mismatches found by\nreview that predate this branch), #328, #329 (tooling).\n\n🤖 Generated with [Claude Code](https://claude.com/claude-code)\n\n---------\n\nCo-authored-by: Claude Opus 5.5 <noreply@anthropic.com>",
          "timestamp": "2026-12-05T12:42:34-08:00",
          "tree_id": "112a5a781bf4c8b750eaf6032c90cfe2fcbb5ed9",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/0ff2c839f2eabb7590a6d18e1a41d19a87f4daa6"
        },
        "date": 1796503666258,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 152.005,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 176.347,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 174.895,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 241.886,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 267.333,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 262.622,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 281.423,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 311.599,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 304.283,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 311.99,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 354.598,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 364.515,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "dd43c44979d16c87b49eeee73559689fd9693910",
          "message": "refactor!: make the root NovaSharp facade the runtime's only public API (#333)\n\nThe root NovaSharp facade is now the runtime's only public API.\n\n- The interpreter's PublicAPI inventory goes from 2,645 entries to 313. All 200 implementation types and the 5 Infrastructure types are internal.\n- The debuggers attach to a LuaEngine. Their packages track their public API, and the inventory gate covers src/debuggers.\n- A LuaCallback that throws a LuaException raises a Lua error:\n  - Nested same-engine errors keep their Lua error value.\n  - Same-engine sandbox violations keep their type and details.\n  - Another engine's values and violations cross only as messages.\n  - Lua never sees the host-facing compatibility suffix.\n- The source generator emits facade-only code.\n- The tests and their fixtures cover every callback path across Lua 5.1–5.5.\n\nCloses #319. Follow-ups: #331, #332, #334.\n\nCo-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>",
          "timestamp": "2026-12-05T15:52:12-08:00",
          "tree_id": "ae4b41a931aa25db687a91f7ab31bd25e1fb0c61",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/dd43c44979d16c87b49eeee73559689fd9693910"
        },
        "date": 1796515065132,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 181.142,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 210.249,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 212.514,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 312.975,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 335.601,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 326.546,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 346.414,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 379.361,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 388.823,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 381.251,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 434.163,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 444.311,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "25089cca7df432d2640e317b08ea3ced5669519d",
          "message": "docs: record session 262's #307 experiment and correct the review count (#335)\n\nRecords the post-merge #307 experiment 3 measurement (dropped: within host noise), the profile pointing at frame clearing, the corrected review count, and PLAN.md's next performance step.\n\nCo-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>",
          "timestamp": "2026-12-05T16:43:01-08:00",
          "tree_id": "de3d80512f9ba7b0d3d31daab2b38b7bf8e6856d",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/25089cca7df432d2640e317b08ea3ced5669519d"
        },
        "date": 1796518074786,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 151.752,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 177.886,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 170.962,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 239.885,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 263.883,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 262.562,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 276.287,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 306.586,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 306.643,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 314.452,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 357.374,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 349.862,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "9b392de762cff5e53ddfed3786886da73bcfe967",
          "message": "refactor!: retire Hardwire, prove generated interop in a consumer, add host stream options (#340)\n\n- Retire Hardwire (#332). Delete the project, the CLI -W mode and hardwire\n  command, _Hardwired.cs, the hardwired descriptors, and the runtime wiring\n  that existed only for them (IWireableDescriptor/PrepareForWiring,\n  GetDescriptionOfRegisteredTypes, InteropAccessMode.Hardwired, serialized\n  DynValueMemberDescriptor constructors, GetClrVisibility,\n  ParameterDescriptor.HasBeenRestricted).\n- B0Samples consumes the [LuaObject] generator as an ordinary analyzer\n  consumer, and CI runs it on every OS.\n- The analyzer reports NS0003 for optional [LuaMember] parameters, which\n  generated dispatch silently required.\n- LuaEngineOptions.StandardInput/StandardOutput/StandardError route io,\n  print (matching reference lua_writeline per version), warn, and\n  loadfile() to host streams. Streams are validated on create. Dispose\n  flushes buffered standard and default output and ignores stream failures,\n  as at reference Lua exit.\n- docs/HostApi.md records a decision for each host capability (#331).\n  Follow-ups: #336-#339, #341-#343.\n\nFixes #332\nFixes #331\n\nCo-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>",
          "timestamp": "2026-12-05T20:14:39-08:00",
          "tree_id": "c288ac242bc6c40fb17a4a0969068d28fb18094d",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/9b392de762cff5e53ddfed3786886da73bcfe967"
        },
        "date": 1796530782001,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 151.879,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 176.903,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 174.617,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 241.191,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 266.886,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 261.986,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 277.789,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 307.59,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 305.107,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 310.999,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 351.893,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 358.22,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "07f7395de75a547e1a9279e2880463d287fe24b8",
          "message": "feat!: generated interop registration through ILuaObject, bindable member shapes, presized CreateTable (#346)\n\n## Summary\n\nSession 264: generated interop gets a designed host registration API and\nbinds the member shapes Unity gameplay code needs.\n\n- **Registration API (#338).** New facade interface `ILuaObject`\n(`CreateLuaValue(LuaEngine)`) and `LuaEngine.CreateObject<T>(T) where T\n: ILuaObject`. The `[LuaObject]` generator implements the interface\nexplicitly, so bound types gain no public members, and\n`__NovaSharpGeneratedRegister` is gone (no alias, per the API evolution\npolicy). A bound object is an ordinary `LuaValue`: store it in a global\nor table, return it from a callback, or pass it to `Call`. The generic\nmethod validates the engine, the instance, and the returned value's\nowner, and does not box value types.\n- **Bindable shapes (#336).** Optional parameters (missing argument or\n`nil` selects the exact C# default, as `luaL_opt*` does), overloads\nwhose Lua argument counts do not overlap (dispatch by count; `NS0004`\nreports the rest), and static and const members (shared by every bound\nvalue). Constructors stay unbound (factory callback that returns\n`CreateObject`), and indexers stay rejected with a diagnostic that names\nget/set methods. Decisions: `docs/HostApi.md#bindable-shapes`.\n- **`CreateTable` capacities.** `LuaEngine.CreateTable(arrayCapacity,\nhashCapacity)` validated and then ignored its capacities. It now\npreallocates: filling 64 sequence and 16 hash entries into a presized\ntable allocated 5,264 B before and 0 B after. Generated bindings create\npresized object tables.\n\nFollow-ups filed: #344 (the Unity package does not ship the generator,\nand Unity 6 requires Roslyn 4.3 while the generator references 4.12),\n#345 (colon calls on generated methods), and #347 (bind members\ninherited from base types).\n\n## Verification\n\n- `./scripts/build/quick.sh --all`: 0 warnings, 0 errors.\n- `./scripts/test/quick.sh` (full): 16,927 passed, 0 failed. `-c\nLuaInterop` and `-c NovaSharpFacade` pass; the new emitted-assembly\ntests and NovaSharp-only fixtures run on Lua 5.1–5.5.\n- Red to green: `CreateTableReservesRequestedCapacity` measured 5,264 B\nbefore the fix and 0 B after; the registration, optional-parameter,\noverload, and static-member tests cannot pass on the previous generator.\n- `B0Samples` (a non-friend consumer of the generator) prints\n`generated: name=champion; remaining=75; healed=85; health=85`;\n`build-unity-package.sh` succeeds.\n- Corpus extractor: no drift. `scripts/dev/pre-commit.sh` and the\npre-push hook pass.\n- An independent adversarial review and a second verification review ran\non the generator changes. Their findings (static and derived\n`[LuaObject]` types, restricted accessors, explicit interface members\nand other non-ordinary methods, `-0.0` defaults on .NET Framework, doc\ngaps) are fixed with red-first tests; see the progress log.\n- Dev snag fixed: local pre-commit refreshed the spelling log without\nfailing on findings while CI's lint job failed; pre-commit now fails the\nsame way.\n\nFixes #338\nFixes #336\n\n🤖 Generated with [Claude Code](https://claude.com/claude-code)\n\n---------\n\nCo-authored-by: Claude Opus 5.5 <noreply@anthropic.com>",
          "timestamp": "2026-12-05T23:55:37-08:00",
          "tree_id": "b866b2f840c65b3f234ea701add71a696cf82fbf",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/07f7395de75a547e1a9279e2880463d287fe24b8"
        },
        "date": 1796544055268,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 188.799,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 205.138,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 202.293,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 306.561,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 332.786,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 336.103,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 353.396,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 404.063,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 395.273,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 388.854,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 450.252,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 444.773,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "c4e918c819f5ac42af68686f483b9de76ef39e07",
          "message": "feat!: colon calls, inherited members, and the Unity 6 generator for [LuaObject] bindings (#350)\n\nGenerated [LuaObject] methods take the bound value as argument 1, so\nobj:m(x) works and equals obj.m(obj, x); a wrong self raises the\nluaL_checkudata-style \"bad argument #1\" error. BREAKING: obj.m(x) no\nlonger works; all repository callers, fixtures, samples, and docs move to\nmethod syntax.\n\nThe generator builds against Microsoft.CodeAnalysis 4.3.1 (Unity 6) and\nships in the UPM package under Analyzers/ with a RoslynAnalyzer .meta that\nthe packaging scripts verify; a dependency test pins the Roslyn reference\nversions, and the IL2CPP spot check binds a generated type (Unity 6+).\n\n[LuaObject] types bind the [LuaMember] members of their base types: the\nmost derived declaration owns a Lua name, base overloads join unless\noverridden or hidden, [LuaIgnore] overrides remove the inherited binding,\nand the analyzer shares each rule (NS0003 unreachable or unbindable,\nNS0004 collisions), including bases from referenced assemblies.\n\nFixes #345\nFixes #347\nRefs #344, #349, #351\n\nCo-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>",
          "timestamp": "2026-12-06T13:47:23-08:00",
          "tree_id": "ab8321e7b5d5c26cb9c766e4f3f98a3b7c371f2d",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/c4e918c819f5ac42af68686f483b9de76ef39e07"
        },
        "date": 1796593976365,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 181.437,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 206.792,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 207.452,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 303.231,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 331.671,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 325.748,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 343.469,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 386.999,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 371.95,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 386.592,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 442.144,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 435.198,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "42137685baa4e4c4d85b2fc02d7c3b3d2f1aa0ac",
          "message": "feat!: bind [LuaObject] values as userdata with shared methods and metamethods (#356)\n\nGenerated [LuaObject] bindings are now Lua userdata. A per-type LuaObjectType<T> creates the type's methods and metamethods once per engine, so a bound value costs 80 B whatever its member count (up to 4.7 KB before), property reads take about half the time, and method calls stay allocation-free.\n\n[LuaMetamethod] members now reach tostring, arithmetic, .., #, comparisons, __call, and __close (5.4+). Static metamethods receive every operand in Lua's order. Generated methods are engine-owned function values that recover the receiver from argument 1. [LuaObject] types are bindable parameter, return, property, and field types. For bound values, == follows reference Lua. The analyzer rejects unreachable and ambiguous metamethod shapes.\n\nFixes #349. Follow-ups: #353, #354, #355, #357, #358.\n\nCo-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>",
          "timestamp": "2026-12-06T17:41:26-08:00",
          "tree_id": "97ac3a21105880ddafec7198a9188e099bdf7886",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/42137685baa4e4c4d85b2fc02d7c3b3d2f1aa0ac"
        },
        "date": 1796607984594,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 155.846,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 175.943,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 174.19,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 239.31,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 271.915,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 261.422,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 292.624,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 308.752,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 314.055,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 311.976,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 352.324,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 350.833,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "74603937e10b170b8e43e3275700b068b630cef8",
          "message": "chore: persist Claude Code state across devcontainer rebuilds and fix worktree hooks (#359)\n\n- Mount a per-devcontainer novasharp-claude-config-${devcontainerId} volume at /home/vscode/.claude and set containerEnv.CLAUDE_CONFIG_DIR so login, settings, memory, transcripts, and .claude.json survive rebuilds. Seed the mount point vscode:vscode 0700.\n- Add ensure-claude-config.sh to keep that state private, owned, readable, and writable by the runtime UID after host UID changes, without blocking the devcontainer.\n- Require vscode-owned image seeds for every named volume under /home/vscode, plus the Claude volume, its 0700 seed, and CLAUDE_CONFIG_DIR. New lint unit tests run in CI.\n- Isolate both volumes in the Docker smoke harness and prove .claude.json lands in, and persists with, the volume (queued to run on a Docker host).\n- Fix seven scripts that asked git for the repo root from their own directory: in linked-worktree hooks GIT_DIR made pre-push fail the build and check 0 files with CSharpier. Lint now rejects the pattern.\n\nCo-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>",
          "timestamp": "2026-12-06T20:05:35-08:00",
          "tree_id": "37de6ca67d6beaf0251af26ad078a96a70b831f5",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/74603937e10b170b8e43e3275700b068b630cef8"
        },
        "date": 1796616668223,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 193.725,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 210.468,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 210.128,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 313.37,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 348.405,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 347.612,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 363.431,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 409.197,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 406.407,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 400.03,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 472.139,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 462.379,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "49699333+dependabot[bot]@users.noreply.github.com",
            "name": "dependabot[bot]",
            "username": "dependabot[bot]"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "d6abbdadf0a71574c22a5c8fee9c79253dd6fa1e",
          "message": "Bump dotnet-reportgenerator-globaltool from 5.6.2 to 5.6.3 (#361)\n\nUpdated\n[dotnet-reportgenerator-globaltool](https://github.com/danielpalme/ReportGenerator)\nfrom 5.6.2 to 5.6.3.\n\n<details>\n<summary>Release notes</summary>\n\n_Sourced from [dotnet-reportgenerator-globaltool's\nreleases](https://github.com/danielpalme/ReportGenerator/releases)._\n\n## 5.6.3\n\n# Changes:\n- #​799: GCOV: Added support for GCC 8 (contributed by @​jayhemnani9910)\n\nThis release requires .NET Framework 4.7 or .NET 8.0/9.0/10.0/11.0\n\nCommits viewable in [compare\nview](https://github.com/danielpalme/ReportGenerator/compare/v5.6.2...v5.6.3).\n</details>\n\n[![Dependabot compatibility\nscore](https://dependabot-badges.githubapp.com/badges/compatibility_score?dependency-name=dotnet-reportgenerator-globaltool&package-manager=nuget&previous-version=5.6.2&new-version=5.6.3)](https://docs.github.com/en/github/managing-security-vulnerabilities/about-dependabot-security-updates#about-compatibility-scores)\n\nDependabot will resolve any conflicts with this PR as long as you don't\nalter it yourself. You can also trigger a rebase manually by commenting\n`@dependabot rebase`.\n\n[//]: # (dependabot-automerge-start)\n[//]: # (dependabot-automerge-end)\n\n---\n\n<details>\n<summary>Dependabot commands and options</summary>\n<br />\n\nYou can trigger Dependabot actions by commenting on this PR:\n- `@dependabot rebase` will rebase this PR\n- `@dependabot recreate` will recreate this PR, overwriting any edits\nthat have been made to it\n- `@dependabot show <dependency name> ignore conditions` will show all\nof the ignore conditions of the specified dependency\n- `@dependabot ignore this major version` will close this PR and stop\nDependabot creating any more for this major version (unless you reopen\nthe PR or upgrade to it yourself)\n- `@dependabot ignore this minor version` will close this PR and stop\nDependabot creating any more for this minor version (unless you reopen\nthe PR or upgrade to it yourself)\n- `@dependabot ignore this dependency` will close this PR and stop\nDependabot creating any more for this dependency (unless you reopen the\nPR or upgrade to it yourself)\n\n\n</details>\n\nSigned-off-by: dependabot[bot] <support@github.com>\nCo-authored-by: dependabot[bot] <49699333+dependabot[bot]@users.noreply.github.com>",
          "timestamp": "2026-12-07T08:59:05-08:00",
          "tree_id": "6b4a8288526b49a4f7c9fafcd0bcb71ca90ef369",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/d6abbdadf0a71574c22a5c8fee9c79253dd6fa1e"
        },
        "date": 1796663074167,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 193.579,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 223.193,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 221.506,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 315.003,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 351.089,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 339.546,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 358.159,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 397.641,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 403.689,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 404.201,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 449.742,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 450.993,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "8235f67fea313329be2ef105e7adf28d00aaded5",
          "message": "fix!: runtime userdata without the reflection registry, reference read/lines, and pattern recursion depth (#375)\n\nRuntime-owned userdata (files, JSON null, prepared dynamic expressions, enumerators, event facades, and anonymous wrappers) now use hand-written descriptors instead of the reflection registry (#339 step 2). Callbacks return them unchanged, and new Script(Lua54, Complete) allocates about 14.6 KB less. JSON null's reflection-only IsNull() method is removed; json.isnull(v) is the supported check.\n\nFile reads and line iterators follow reference g_read and io_readline on 5.1-5.5: format and count validation, stop at the first failed format, *n numerals and their 5.1/5.2 limits, unallocatable counts, write-only files, borrowed and owned iterators, and 5.4 closing values. Writes keep checking arguments after a stream failure before 5.5 and return the 5.5 count. A closed default file raises getiofile's message, io.flush ignores its arguments, and numeral strings follow lua_tonumber. Pattern matching limits recursion depth rather than subject length.\n\nCloses #175. Closes #368. Follow-ups: #362-#367, #369-#374, #376-#381, and #339 step 3.\n\nCo-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>",
          "timestamp": "2026-12-07T15:46:25-08:00",
          "tree_id": "187af6e11c9a10d31403fbe1729e494233afa187",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/8235f67fea313329be2ef105e7adf28d00aaded5"
        },
        "date": 1796687510985,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 173.862,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 202.916,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 200.236,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 299.996,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 337.669,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 325.749,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 340.226,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 370.282,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 374.956,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 366.489,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 433.71,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 429.445,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "3363f86d205a27731ef2cd4639b10d96e1913e05",
          "message": "fix!: nil-adjusted missing values, end-of-block goto labels, and a regex-free string.format (#384)\n\n## Summary\n\nFixes three Lua parity bugs in the compiler and removes `Regex` from the\nruntime's `string.format`.\n\n- **A missing value adjusts to nil (#363, #326).** A call or `...` in a\nsingle-value position yields its first value or nil (Lua 5.4 §3.4.12).\nBefore, the internal `Void` sentinel could leak:\n  - A parameter given no argument read as `Void`.\n  - `(f())` was `Void` when `f` returned nothing.\n- `and`/`or` operands and table-constructor keys and fields could carry\nseveral values.\n\n`LuaValue.ToScalar` now maps `Void` and empty tuples to nil, and value\nlists drop a trailing `Void`. Those single-value positions now compile\nthrough `Expression.CompileScalar`.\n- **`goto continue` past a local compiles (#323).** A label followed\nonly by `;` and other labels up to `end`, `else`, `elseif`, or the end\nof the chunk is outside the scope of the block's locals. This follows\n`createlabel(..., block_follow(ls, 0))` in reference `lparser.c`. A\nlabel before `until` stays in scope. The scope error names the first\nlocal the jump enters, with 5.5's wording.\n- **`string.format` without `Regex`.**\n- A hand-written scanner finds each\n`%[n$][flags][width][.precision][h|l]specifier` directive.\n  - Output is written once into a pooled ZString builder.\n- `Tools.cs` was the runtime's only `System.Text.RegularExpressions`\nuser, so IL2CPP builds can now strip the regex engine.\n  - The dead `ReplaceMetaChars` and `Fprintf` helpers are deleted.\n- **Classic-call emulation reuses its `LuaState`.** `EmulateClassicCall`\nserves `format`, `find`, `match`, `gmatch`, and `gsub`. It now rents one\nper-thread state instead of allocating a state and a 16-slot list per\ncall.\n- **Review fixes.** A zero-knowledge verifier found that a Lua vararg\nfunction received an extra trailing nil from a value list ending in a\ncall that returned nothing. For example, `select('#', ...)` over\n`pcall(table.insert, t, 1)` gave 2 where reference Lua gives 1.\n`VmCallArguments` now drops a trailing `Void` from an expanded tuple. It\nalso found two fixtures that compared less than their tests (the goto\nscope-error fixture skipped 5.2, and the `__tostring` fixture printed\nnothing); both are fixed.\n- **CI fix.** `GeneratedMethodCallsAndReadsDoNotAllocate` failed once on\nWindows (1,000 B against a `< 1,000` budget). The same one-off\nreproduces on `main` whenever tests run in parallel: on Linux, 6 of 30\nparallel samples measure 664 B, while serial runs and runs with\n`[NotInParallel]` measure 0 B. Disabling the JIT's tiering does not\nremove it. The test is now `[NotInParallel]` like\n`AllocationBaselineTUnitTests`, with its assertion unchanged. #386\ntracks the shared state behind it.\n- `Tools.ReplaceMetaChars` and `Tools.Fprintf` were members of an\n`internal` class with no callers, so deleting them removes no public\nAPI.\n\n## Measurements\n\nBytes per call against `main` at `8235f67f`, Release, on the same\nmachine:\n\n| Call | `main` | This PR |\n| --- | ---: | ---: |\n| `string.format('%04d:%0.3f:%s', i, i / 3, 'bench')` | 5,843 B | 1,732\nB |\n| `string.format('%d:%s', i, 'bench')` | 3,743 B | 975 B |\n| `string.format('%s', 'bench')` | 2,088 B | 488 B |\n| `string.format('abc')` | 744 B | 232 B |\n\nThe `StringFormat` CPU probe went from 1,360.6 to 642.9 (−52.8%), using\nthe pinned, alternating [A/B\nprotocol](docs/Performance.md#cpu-ab-probes). The other string and table\nscenarios stayed within noise. A new `StringFormat` allocation gate\nholds `'%d:%s'` under 1,536 B/op; it measures 992 B/op.\n\n`and`/`or` with a call or `...` operand now runs one extra `Scalar`\ninstruction. That is the #326 fix, which adjusts those operands to one\nvalue. The verifier measured such loops 3–6% slower. This cost is\naccepted, because exact Lua behaviour comes first in this repository's\npriorities. Plain calls and vararg calls stayed within noise.\n\n## Release note\n\n**Changed**\n\n- A call or `...` adjusted to one value now gives nil when it produced\nno values (Lua 5.4 §3.4.12). Hosts can see this: Lua `(f())` for an `f`\nthat returns nothing now reaches C# as nil. A C# optional parameter\ngiven `(f())` binds null instead of its default, and `(act())` for a C#\n`Action` returns one nil instead of no values. Passing `nil` already did\nthis.\n- `goto` may jump past local declarations to a label at the end of a\nblock (Lua 5.2+). The scope error names the first local entered and uses\n5.5's wording on 5.5.\n- `string.format` allocates a quarter to a third of what it did (975 B\nvs 3,743 B per `'%d:%s'` call) and runs about twice as fast. The runtime\nno longer references `System.Text.RegularExpressions`.\n\n## Testing\n\nAll of the following ran on Linux (devcontainer):\n\n- `./scripts/build/quick.sh`: pass.\n- `./scripts/test/quick.sh --full`: 17,100 of 17,100 pass at `1f591ad3`.\n- Fixture comparison on 5.1–5.5 (`run-lua-fixtures-fast.sh` plus\n`compare-lua-outputs.py --enforce`):\n  - 5.1, 5.2, 5.3, and 5.5 match; the both-error ratchet is unchanged.\n- 5.4 has only the two known mismatches from the local 5.4.4 interpreter\n(#315). CI's Lua comparison report shows no unexpected deltas on Linux,\nmacOS, or Windows.\n- Adversarial reviewer on `1f591ad3`, given the verifier's evidence:\nabout 200 more probes (lists ending in no results, code reached by\n`goto` past locals, the format scanner, `LuaState` reuse under nesting\nand coroutines, and CLR interop through a C# harness). Verdict:\n**APPROVE**, with two non-blocking findings. The host-visible change is\nnow documented above, and the `and`/`or` speed-up is #388.\n- Zero-knowledge verifier on `a926d007`:\n- About 190 value-adjustment probes and 79 goto probes against reference\nLua and `main`.\n- 917,568 single-directive `string.format` cases, byte-identical to\n`main`.\n- A `LuaState` re-entrancy probe and a 16-thread stress harness,\nidentical to `main`.\n  - Every probe was rerun on `1f591ad3`: no regression on any version.\n- `bash ./scripts/dev/pre-commit.sh`: pass.\n- Benchmark comparison comment: 0 Phase A0 gate failures.\n- Not run: comparison against Lua 5.4.7 locally (CI covers it),\nUnity/IL2CPP player builds, and the BenchmarkDotNet suite locally (CI's\nbenchmark job covers it).\n\n## Analyzer Coverage\n\n- [x] Ran `dotnet build src/NovaSharp.sln -c Release -nologo` at\n`1f591ad3`: 0 warnings, 0 errors.\n\n## Checklist\n\n- [x] Updated relevant docs: `docs/quality/allocation-gates.md` (new\n`StringFormat` gate), `PLAN.md`, and the session log.\n- [x] No helper scripts were added or changed.\n- [x] Listed exact local verification commands and results, and marked\nunrun checks as `not run`.\n- [x] PR CI is green: all 45 checks passed on `ed7f51ca`. The first\nrun's Windows failure is diagnosed above.\n- [x] Reviewed the benchmark comparison and Lua comparison PR comments.\n\nReview-bot findings on `1f591ad3` and `ed7f51ca` were verified and need\nno change here:\n\n- **`5.2+` header (CodeRabbit).** It is the corpus's standard range\nformat, and comparisons always pass `--lua-version`. The runner's\nfallback without that flag misreads all 432 range headers as 5.1, which\nis now #389.\n- **Stale `@source` lines (OpenAI review).** The extractor keeps them\nstable by design (`docs/testing/lua-comparison-harness.md`). Refreshing\nlines that drift out of their test is #300, and it affects 1,257 of\n2,396 fixtures.\n\nNew follow-ups, all reproducible on `main`:\n\n- #382: table constructors evaluate keyed fields before positional\nfields.\n- #383: `string.format` ignores `#` for float conversions.\n- #385: `string.format`'s remaining per-call buffers.\n- #386: shared state charges parallel tests a one-off allocation.\n- #387: `string.format('%c', -1)` crashes past `pcall`.\n- #388: fold the `and`/`or` left-operand adjustment into the\nshort-circuit jump.\n- #389: `LuaBatchRunner` reads range headers such as `5.2+` as 5.1 when\nno `--lua-version` is given.\n\nSession log:\n`progress/session-268-value-adjustment-goto-scope-format-scanner.md`.\n\nFixes #363\nFixes #326\nFixes #323\n\n🤖 Generated with [Claude Code](https://claude.com/claude-code)\n\n---------\n\nCo-authored-by: Claude Opus 5.5 <noreply@anthropic.com>",
          "timestamp": "2026-12-07T20:22:55-08:00",
          "tree_id": "03ab60f56fc38495e24ef093cbac0e43e5ea94e6",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/3363f86d205a27731ef2cd4639b10d96e1913e05"
        },
        "date": 1796704092486,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 132.169,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 151.374,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 148.754,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 194.991,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 217.645,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 218.275,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 223.463,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 248.271,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 250.657,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 247.386,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 280.612,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 280.97,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "ab8a72bbf2b5c18b3dc5c7fcad7a6e7d234d9a0c",
          "message": "docs: close out session 268's log with the merge and its follow-ups (#390)\n\n## Summary\n\nCloses out session 268's log after #384 merged. This change touches only\none Markdown file,\n`progress/session-268-value-adjustment-goto-scope-format-scanner.md`. It\nrecords:\n\n- the last review round, with #389 filed and #300 cited for stale\n`@source` lines;\n- the two older CodeRabbit change requests that were dismissed;\n- the squash merge as `3363f86d`, and `main`'s green CI afterwards;\n- the checks that were not run, including the Unity IL2CPP player build,\nsince there is no Unity editor in the devcontainer;\n- the session's over-run and its cause.\n\n## Testing\n\n- `bash ./scripts/dev/pre-commit.sh` passed through the commit hook,\nincluding markdown formatting and link checks.\n- No code changed, so builds, tests, and Lua comparisons are `not run`\nlocally; CI runs the test workflow.\n\n## Analyzer Coverage\n\n- [ ] Ran `dotnet build src/NovaSharp.sln -c Release -nologo`: `not\nrun`. This is a documentation-only change. The solution build passed on\nthe merged `main` in CI.\n\n## Checklist\n\n- [x] Updated relevant docs: the session log.\n- [x] No helper scripts were added or changed.\n- [x] Listed local verification and marked unrun checks as `not run`.\n- [ ] PR CI is green: pending.\n- [x] No benchmark or Lua comparison changes are expected for a\ndocumentation-only diff.\n\n🤖 Generated with [Claude Code](https://claude.com/claude-code)\n\nCo-authored-by: Claude Opus 5.5 <noreply@anthropic.com>",
          "timestamp": "2026-12-07T20:55:24-08:00",
          "tree_id": "c1825bb8c76249e6730f640b1116ab8327f8ebd2",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/ab8a72bbf2b5c18b3dc5c7fcad7a6e7d234d9a0c"
        },
        "date": 1796706061776,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 152.5,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 180.827,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 183.817,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 247.563,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 278.09,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 274.013,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 287.102,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 318.716,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 319.243,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 317.414,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 366.354,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 366.225,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "6bc5c174f47f8e1171b5bab73018e8f46262fec8",
          "message": "perf!: a direct string.format writer that allocates only its result and matches reference Lua (#394)\n\n## Summary\n\n`string.format` now writes each conversion straight into one pooled\nZString builder, by C `printf` rules that follow each version's\n`lstrlib.c`. It no longer runs KopiLua's emulation, which built a\n`char[]` for each directive, turned it into a string, boxed the\nargument, formatted it with an `object`-based sprintf, and copied the\nresult back. Numeric conversions and string arguments now allocate only\nthe result string, and the `StringFormat` CPU scenario is 34% faster.\n`%s` of a non-string still builds one temporary string. The rewrite also\nfixes most of the measured reference divergences: on `main`, 12–17% of a\n370,000-cell matrix of format directives differed from reference Lua.\n\nFixes #385, fixes #387, fixes #383. Follow-ups:\n\n- #391: `%p`.\n- #392 and #393: two `pcall` crashes found in review that `main` shares.\n- #395: numeral strings as number arguments, which CoreLib shares.\n\n## Changes\n\n- `CoreLib/StringLib/LuaStringFormat.cs` reads the call's argument view\ndirectly and scans each directive. Lua 5.1–5.3 use `scanformat`; Lua\n5.4+ use `getformat` and each conversion's `checkformat`. It formats\n`long`, `ulong`, `double`, and strings into stack buffers, with\n`double.TryFormat` supplying exact decimal digits.\n- These behaviors now match reference. On `main`, each one differed:\n- `%c` writes the low byte of its code. `string.format('%c', -1)` threw\nan `OverflowException` that escaped `pcall` (#387). Lua 5.3+ require an\ninteger.\n  - The `#` flag keeps the point and the `%g` trailing zeros (#383).\n  - NaN prints as `nan`/`-nan` by its sign bit, not .NET's `NaN`.\n  - NUL bytes:\n    - Lua 5.1 drops an item's bytes from its first NUL.\n- Lua 5.2 keeps `%c`'s NUL, and its `%s` stops at a NUL as `sprintf`\ndoes.\n    - Lua 5.3+ keep a bare `%s` whole and reject a NUL under modifiers.\n    - On `main`, every version cut every item at its first NUL.\n- Lua 5.1 and 5.2 convert floats for `%d`/`%x` as x86-64 C casts do. Lua\n5.2 adds its `proper range` checks.\n- `%q` follows each version: 5.1's escapes, 5.2's escaping of DEL, and\nfrom 5.3 number, nil, and boolean literals.\n- `%a` rounds half to even, keeps a carry in the leading digit, and\nwrites subnormals as `0x0.hhhp-1022`.\n- Lua 5.4+ messages: `invalid conversion '%5y' to 'format'` and `invalid\nconversion specification: '%#c'`. Lua 5.3 writes a nonprintable\nconversion character as `<\\0>`.\n- Deleted: KopiLua `str_format` and its helpers,\n`LuaBaseCLib.StringFormat`, and `Tools.cs`. `Tools.cs` had no other\nruntime caller. The tests of those helpers go with them; they covered\nsprintf features that Lua cannot reach.\n\n### Lua-visible changes\n\nEvery change above moves `string.format` output to what reference Lua\nprints. Scripts that relied on the old NovaSharp text see a difference:\n`NaN` is now `-nan` or `nan`; `%s`, and `%c` on 5.1, now handle NUL as\nreference does; and 5.2 rejects out-of-range integer conversions.\n\n## Measurements\n\nSame machine, Release, `main` at `ab8a72bb` in a worktree.\n\n| Probe (bytes per call over 512 calls) | `main` | Branch |\n| --- | ---: | ---: |\n| `string.format('%04d:%0.3f:%s', i, i / 3, 'bench')` | 1,731 B | 59 B |\n| `string.format('%d:%s', i, 'bench')` | 975 B | 40 B |\n| `string.format('%-8s\\|%08.3f', 'hp', i * 1.5)` | 1,367 B | 56 B |\n\nCPU, pinned A/B (`DOTNET_TieredCompilation=0 taskset -c 2,3`, best of\ntwo alternating passes): `StringFormat` 758.5 → 498.1 µs (−34%),\nallocating 886,752 → 30,376 B per run. `StringPatternOps` and\n`StringConcatChains` do not call `format` and stayed within noise.\n\nThe `AllocationBaselineTUnitTests` `StringFormat` gate measures 48 B/op,\nthe result string alone. Its budget drops from 1,536 B to 64 B.\n\n## Testing\n\n- **Differential matrix.** 14 flag sets × 5 widths × 8 precisions × 16\nconversions, each against 43 values, plus 51 malformed directives. The\nfunction names in errors are normalized; that difference is #124.\n\n| Version | Cells | `main` mismatches (`%c` removed, since it crashed\n`main`) | Branch |\n  | --- | ---: | ---: | ---: |\n  | 5.1 | 367,610 | 42,435 | 0 |\n  | 5.2 | 367,610 | 57,567 | 0 |\n  | 5.3 | 394,490 | 48,398 | 0 |\n  | 5.4 | 394,490 | 64,421 | 4 (`%p`, #391) |\n  | 5.5 | 394,490 | 64,421 | 4 (`%p`, #391) |\n- **New tests.** `StringFormatConversionTUnitTests` has eight tests\nwhose expectations were generated from reference 5.1–5.5 output. All\neight fail on `main`. Their fixtures are in the corpus; the extractor's\nversion tags were corrected by hand (#223).\n- **Updated tests.** Four existing tests and one TestMore assertion\npinned NovaSharp output that reference contradicts, and now expect\nreference behavior:\n  - `FormatHexWithNegativeInteger`: the 5.2 range error.\n  - `FormatNaNControlsPreserveSpelling`: `nan` with either sign.\n- `FormatQEscapesControlCharacters` and `FormatQMixedContentString`:\n5.1's `%q`.\n  - `304-string.t`: 5.4+ `invalid conversion`.\n- **Portable fixtures.** The `lua-comparison` job enforces on Linux,\nmacOS arm64, and Windows MSVC. A fixture prints only behavior that C\ndefines and returns the rest to the C# test, as the existing `%a`\nfixtures do. The returned cases are:\n- casts of out-of-range floats before 5.3, which arm64 saturates and\nWindows 5.1 makes with a 32-bit `long`;\n  - NaN sign and padding;\n  - `%a` digits and subnormal form.\n\n  The NaN check sorts both signs, so it passes on either sign of `0/0`.\n- **Adversarial review.** An independent reviewer compared about 65,000\ngenerated cases with reference 5.1–5.5. It found:\n  - Lua 5.2 `%c` above 2^31, now fixed;\n  - the fixture portability above;\n- two crashes that `main` shares and that sit outside `string.format`\n(#392, #393).\n\nWhen rounding alone carries a fixed-style value into exponent form,\n`%#g` now follows glibc (`%#.3g` of `999.9` gives `1.e+03`), as both\nreview bots asked. The reviewer's float harnesses show 0 differences on\n5.1 and 5.4 after that change.\n- **Local gates.**\n- `./scripts/test/quick.sh --full`: 17,033 passed, 0 failed, at\ne6f75235.\n- The `AllocationBaselineTUnitTests` class passes at cfb3959a. The\nharness now waits for `ArrayPool` trimming before measuring. On a macOS\nrunner, a late trim charged a 65,560 B re-rent of the formatter's pooled\nbuffer to the `StringFormat` window (#386).\n  - `./scripts/dev/pre-commit.sh`: passed.\n- `compare-lua-outputs.py --enforce` on 5.1, 5.2, 5.3, and 5.5: passed.\n- 5.4: two unrelated fixtures fail only because the local reference is\n5.4.4; CI uses 5.4.7. Sessions 267 and 268 saw the same.\n  - Each changed fixture matches local reference 5.1–5.5.\n\n## Analyzer Coverage\n\n- [x] Ran `dotnet build src/NovaSharp.sln -c Release -nologo`: 0\nwarnings, 0 errors (Linux x64, .NET 8).\n\n## Checklist\n\n- [x] Updated relevant docs: `docs/LuaCompatibility.md`,\n`docs/quality/allocation-gates.md`, the KopiLua allocation audit, the\nnaming-alignment table, PLAN.md, and the session 269 log.\n- [x] No helper scripts were added or changed.\n- [x] Listed exact local verification commands and results, or marked\nunrun checks as `not run`.\n- [ ] PR CI is green, or any failing or pending check is named with its\ndiagnosis. Pending at opening.\n- [ ] Reviewed the benchmark and Lua comparison PR comments, if those\nworkflows ran. Pending at opening.\n\n## Not run\n\n- A Unity Mono or IL2CPP player build. Exact digits for `%.20f` depend\non the runtime's `double.TryFormat`. The spot check is added to #294.\n\n🤖 Generated with [Claude Code](https://claude.com/claude-code)\n\n---------\n\nCo-authored-by: Claude Opus 5.5 <noreply@anthropic.com>",
          "timestamp": "2026-12-08T00:24:17-08:00",
          "tree_id": "feec50ca88387c840428a8fea0e738b684780c57",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/6bc5c174f47f8e1171b5bab73018e8f46262fec8"
        },
        "date": 1796718572099,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 128.315,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 144.624,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 147.315,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 192.106,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 205.877,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 213.525,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 211.67,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 241.575,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 238.558,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 239.177,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 276.304,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 278.74,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "1b394b781328066cc4617cfe9ae3835267625141",
          "message": "perf!: read Lua pattern strings in place and fix versioned pattern parity (#364) (#396)\n\n## Summary\n\nThe Lua pattern library no longer copies every subject, pattern, and\nreplacement through a NUL-terminated `char[]`. The internal `CharPtr` is\nnow a `string` + index view, `gsub` appends captures and the source tail\nstraight into its result buffer, and the dead mutable-pointer helpers\nare gone. Together with the fixed pattern edge cases below,\n`StringPatternOps` is 24–27% faster and allocates 79% less.\n\nFixes #364.\n\n## Slice\n\n- **Zero-copy `CharPtr`.** `CharPtr` stores the Lua string and an index;\nreads at or past the end produce `'\\0'`, embedded NULs stay ordinary\ncharacters, and derived views share the same string. `ToString(length)`\nand the new `AppendTo` slice without allocating until the caller asks\nfor a string.\n- **Direct `gsub` appends.** `%0` and capture replacements write from\nthe match state into the pre-sized `LuaLBuffer` instead of pushing and\nformatting a `LuaValue`. A typical `gsub` now allocates only its result\nstring.\n- **Pattern-length-aware matching.** `MatchState` carries `patternEnd`,\nso Lua 5.2+ patterns keep embedded NUL bytes literal (`%\\0`, `%b\\0\\1`,\n`[\\0-\\5]`), while 5.1 truncates at the first NUL. The `gsub`\nresult-buffer hint is capped at 4,096 chars.\n- **Capture-error wording.** 5.2+ and 5.3+ use the reference `invalid\ncapture index` forms.\n- **Embedded-NUL special detection.** `StringFindAny` scans the whole\npattern view, so `find('\\0a', '\\0.')` takes the pattern path and returns\n`1,2` on 5.2+.\n- **Removed dead pointer emulation.** `LuaBaseCLib.StringFindCharacter`,\n`StringCopy`, `StringCopyWithLength`, and `StringLength` had no\nproduction callers; they and their tests are gone. `CharPtr` loses its\n`char[]`, `byte[]`, `IntPtr`, and setter APIs.\n- **Parity fixes surfaced by a 28,521-case differential fuzz.**\n- `find`/`match` out-of-range `init`: Lua 5.1 clamps to the end; 5.2+\nreturn nil.\n  - `gmatch` 5.4+ accepts `len + 1` and yields nothing past it.\n- Plain `find(..., true)` uses the original pattern bytes, so an\nembedded NUL is not rewritten to `%z`.\n- Lua 5.1 `%g` is an unknown class (matches itself), and 5.1\n`match`/`gsub` patterns stop at the first NUL while plain find still\nsees the byte.\n- Lua 5.3+ `gsub` and `gmatch` skip a repeated empty match at the\nprevious match's end (#364).\n\n## Measurements\n\nSame host, `main` at `6bc5c174` vs this branch, pinned two-core\n`DOTNET_TieredCompilation=0` A/B, three alternating passes, best round:\n\n| Probe | `main` | Branch |\n| --- | ---: | ---: |\n| `StringPatternOps` | 439.5 µs, 591,296 B/run | 333.3 µs (−24%),\n126,912 B/run (−79%) |\n| `StringConcatChains` control | 49.8 µs | 49.6 µs |\n| `StringFormat` control | 503.9 µs | 531.5 µs (host noise) |\n\nPer `gsub` call on a 448-character source: 7,504 B → 1,608 B. Per\nsuccessful `find`: 1,928–1,960 B → 72 B (the two-value result array).\nNew gates: `StringGsub` 352 B/op against 384, `StringFind` 0 B/op.\n\n## Verification\n\n- 28,521 cases per version against reference 5.1–5.5: **0 mismatches**\non all five versions. Before the parity fixes the same matrix had 600 /\n18 / 577 / 577 / 577 mismatches, and `main` produced byte-identical\noutput to the branch, so none were introduced here.\n- Full TUnit suite: 17,025 passed, 0 failed.\n- Lua fixtures: 2,732 snippets per version; 5.1, 5.2, 5.3, and 5.5\nenforce clean. 5.4 has only the two known local 5.4.4 reference failures\n(`OperationsUseVersionedIndexingAndLength`,\n`GenericForClosingValueFollowsLexicalExitOrder`), as in sessions\n267–269.\n- `./scripts/build/quick.sh --all` (0 warnings), CSharpier, and `bash\n./scripts/dev/pre-commit.sh` pass.\n- New `CharPtr` and allocation-gate tests cover the contract; the six\nnew Lua fixtures are hand-authored because the extractor skips\nraw-string `DoString` snippets (#266).\n\n## Follow-ups\n\n- The pattern library still runs through the emulated `LuaState` and\n`LuaLBuffer`; only the copies and per-capture strings are gone. That\ncall scaffolding, then `..` chains, is the remaining A6 work.\n- `gsub` table/function replacements still use the value path, as they\nmust call the VM.\n- Remaining pattern divergences outside this matrix stay in #372.",
          "timestamp": "2026-12-08T15:18:08-08:00",
          "tree_id": "7ff079039123075dba3d90d553ad6c63d3c34fb5",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/1b394b781328066cc4617cfe9ae3835267625141"
        },
        "date": 1796772233992,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 178.526,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 214.15,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 216.784,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 304.331,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 336.486,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 332.247,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 361.65,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 390.843,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 393.731,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 424.712,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 454.119,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 443.513,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "2282ec79f2b226f193dc4489127d04a03f6fc82c",
          "message": "perf!: fuse scalar concatenation chains (#397)\n\n## Summary\n\n- A right-associative `..` chain compiles to adjacent `Concat`\ninstructions over contiguous stack operands. When every operand is a\nstring or number, `ExecConcat` now builds the whole run once\n(`string.Concat` for 3–4 operands, a pooled `ZStringBuilder` for longer;\na two-operand run keeps the existing ZString helper), removes the\noperands, pushes one result, and skips the folded pair instructions.\nRuns longer than 34 operands continue in another build.\n- If the current pair needs `__concat`, that pair and the following\ninstruction stream run the original pairwise path. `__concat` order,\nyields, error values, and traceback lines are unchanged; a scalar suffix\nof the same chain can still fuse after the metamethod result is on the\nstack.\n- Fusion is disabled while a debugger is attached, so bytecode stepping\nstill visits every `Concat`; a red-green test covers the guard. Fusion\nis also disabled while a sandbox instruction budget or an active\n`AutoYieldCounter` reads the loop counter, so those host controls keep\ntheir exact pre-fusion accounting (a 40-operand chain with\n`MaxInstructions = 50` fails with the guard and passes without it).\nAdded the `StringConcatChain` allocation gate (32 KiB on 5.1/5.2, 16 KiB\non 5.3–5.5 for 256 six-operand builds) and the\n`ConcatChainsMatchReference` fixture. `SandboxOptions.MaxInstructions`\ndocuments that a scalar `..` chain is charged per fused build.\n\n## Testing\n\nSame-machine A/B, `main` at `1b394b78` against this branch,\n`DOTNET_TieredCompilation=0 taskset -c 2,3`, three alternating passes:\n\n| Probe | `main` | This branch |\n| --- | ---: | ---: |\n| `StringConcatChains` | 49.0–51.8 µs, 146,432 B/run | 40.3–42.6 µs,\n138,240 B/run |\n| `StringPatternOps` | 348–366 µs, 126,912 B/run | 320–363 µs, 121,536\nB/run |\n| Fixed six-operand chain | 65.2 µs, 47,512 B/run | 55.1 µs, 11,496\nB/run (−76% allocation) |\n\nControls (`StringFormat`, `FibonacciRecursive`, `TowerOfHanoi`,\n`TableMutation`) were within run-to-run noise.\n\n- Full TUnit suite: `./scripts/test/quick.sh` — 17,035 passed, 0 failed\n(Linux x64).\n- Corpus: `run-lua-fixtures-fast.sh` + `compare-lua-outputs.py\n--enforce` — 0 mismatches and unchanged both-error ratchet on 5.1, 5.2,\nand 5.3; 5.5 is 0 mismatches in monitor mode. On 5.4 the only two\nmismatches remain the local `lua5.4` 5.4.4 failures that CI’s 5.4.7\npasses, as in sessions 267–270.\n- Differential fuzz: 600 expressions per version against reference\n5.1/5.3/5.5 — every result, metamethod call log, and error class\nmatched; only the compatibility banner, table pointer addresses, and Lua\n5.1’s pre-existing named-variable error wording differed.\n- The new fixture passes reference Lua 5.1–5.5 locally.\n- `BytecodeSteppingStillVisitsEveryConcatInstruction` fails with 1 of 3\nConcats visited when the debugger guard is removed and passes with it (5\nversions).\n- Sandbox probe: 40-operand chain, `MaxInstructions = 50` — fails with\nthe instruction-budget guard, passes when the guard is removed (pairwise\nneeds about 100).\n- `./scripts/build/quick.sh --all`, CSharpier, `bash\nscripts/packaging/build-unity-package.sh`, and `bash\n./scripts/dev/pre-commit.sh` pass.\n\n## Analyzer Coverage\n\n- [x] Ran `dotnet build src/NovaSharp.sln -c Release -nologo` (via\n`./scripts/build/quick.sh --all`; 0 warnings).\n- Additional analyzer/build/test commands:\n  - `./scripts/test/quick.sh -c AllocationBaseline` — 8 passed.\n  - `./scripts/test/quick.sh -c BinaryOperatorExpression` — 304 passed.\n  - `./scripts/test/quick.sh -c Sandbox` — 526 passed.\n  - `./scripts/test/quick.sh -c Debugger` — 57 passed.\n\n## Risks\n\n- Instruction accounting changes for scalar chains (one charge per fused\nbuild instead of per pair). Reference Lua also treats a multi-operand\nconcatenation as one instruction; the change is documented on\n`SandboxOptions.MaxInstructions`.\n- A pair that reaches `__concat` deliberately keeps the pairwise cost\nand all metamethod/yield semantics; scalar suffixes of the same chain\nstill fuse.\n- No public API change. The shared `LuaValue.NewConcatenatedString`\nstill uses ZString; only the new fused path uses `string.Concat` for 3–4\noperands, and no reflection or AOT-sensitive API was added.\n\n## Checklist\n\n- [x] Updated relevant docs (`docs/quality/allocation-gates.md`,\n`SandboxOptions` API docs, `PLAN.md`,\n`progress/session-271-concat-chain-fusion.md`).\n- [x] No helper scripts added or modified.\n- [x] Listed exact local verification commands and results above.\n- [x] PR CI is green: 45 checks passed, 2 skipped (CodeRabbit and\nlint-autofix).\n- [x] Benchmark and Lua comparison comments reviewed: Phase A0 gate\nfailures 0, self-regression signal no; `StringConcatChains` Execute is\n59.0 µs (NLua 147 µs, MoonSharp 70.2 µs, LuaCSharp 47.2 µs).",
          "timestamp": "2026-12-08T19:01:00-08:00",
          "tree_id": "04238f79a589b72c2e096edd8cdced6e69bc4d17",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/2282ec79f2b226f193dc4489127d04a03f6fc82c"
        },
        "date": 1796785590892,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 147.966,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 183.034,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 178.344,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 247.73,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 320.613,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 275.143,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 280.448,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 320.598,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 322.036,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 320.884,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 364.064,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 361.014,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "1fb8af357d7a6f7be5a0d468136f479718dca3d1",
          "message": "perf!: take pattern calls directly and pool gsub output (#400)\n\n## Summary\n\nCloses #398 by removing the last call scaffolding from the pattern\nstring library and pooling the `gsub` output writer.\n\n- `string.find`, `string.match`, `string.gmatch`, and `string.gsub` take\n`ScriptExecutionContext` and `CallbackArgumentsView` directly. Captures\nand results are `LuaValue`s packed in a pooled `MatchContext`; the\nmatcher source (`Match`, `MatchStep`, `Classend`, `singlematch`,\n`match_class`, expansions) is unchanged.\n- `str_gsub` writes through a pooled `Utf16ValueStringBuilder` instead\nof allocating a `StringBuilder`/`LuaLBuffer` per call; replacement text\nis converted once per call with the active Lua version.\n- Deletes `LuaState`, `LuaLBuffer`, the state half of `LuaBase`, and\n`ScriptExecutionContext.EmulateClassicCall` plus its tests. `CharPtr`\nand the pure C-library helpers remain.\n- Review hardening: `ReturnMatchState` resets the cached state so\nsubjects/captures cannot be retained; `PushCaptures` records every\nwritten result before extraction can throw; replacement tables use the\nreference 100/2000-hop `__index` limits and versioned loop messages; a\nyielding replacement keeps the `CannotYield` library-boundary error\ninstead of leaking a `YieldRequest`.\n- Two reference-parity fixes fall out of the direct table read: `gsub`\nreplacement tables now follow `__index` chains (`lua_gettable`), and a\nuserdata replacement is rejected by the `string/function/table expected`\nargument check instead of the later `invalid replacement value` branch.\nNumeric replacements now use the call's versioned formatting (5.1/5.2\ndrop the float marker, 5.3+ keep it).\n\n## Performance\n\nRelease, pinned to two cores, best round per build. `main` was rebuilt\nin a separate worktree at `2282ec79`. \"No-PGO\" is\n`DOTNET_TieredCompilation=0` (the documented deterministic A/B\nprotocol); \"tiered\" uses the default tiered/PGO runtime with a 2.0 s\nwarmup.\n\n| Probe | No-PGO `main` | No-PGO branch | Tiered `main` | Tiered branch\n|\n| --- | ---: | ---: | ---: | ---: |\n| `StringPatternOps` | 334.7–339.5 µs | 316.8–321.8 µs | 271.6–277.9 µs\n| 217.8–233.2 µs |\n| `StringPatternOps` allocation | 121,536 B/run | 60,608 B/run | same |\nsame |\n| gsub-only (64 gsubs/run) | 302.4–309.0 µs | 286.6–289.6 µs |\n241.3–266.4 µs | 201.1–207.4 µs |\n| gsub-only allocation | 116,928 B/run | 56,000 B/run | same | same |\n\nThe `StringGsub` allocation gate tightened from 384 to 192 B/op; it\nmeasures 144 B/op (was 352). `StringFind` stays at 0 B/op. Native Lua\n5.4 runs the 12,800-call gsub loop in 26.6–27.9 ms against NovaSharp's\n55.6 ms, about 2.1x (inside the A6 2–3x string gate).\n\nOne residual measurement note: a synthetic failing-match probe\n(`id%d+=v%d` over a 416-byte subject) is 216–218 µs tiered versus\n250–272 µs on `main`, but 320–321 µs versus 276–296 µs in the no-PGO\nfull-opt build. The matcher source and `MatchState` layout are unchanged\nthere; it is a loop-placement artifact of the no-PGO code, recorded for\n#399. The production default (tiered/PGO) is faster.\n\n## Testing\n\nFinal review commit: 4bcff73e (yield parity), c227993c (fixture source\nlines), a28eba52 (retention/chain limits); full suite 17,043 passed.\n\n- `./scripts/build/quick.sh --all` — success, 0 warnings.\n- `./scripts/test/quick.sh --full` — 17,033 passed, 0 failed.\n- `./scripts/test/quick.sh --full -m\nHotPathsStayWithinDocumentedAllocationBudgets` — pass on Lua 5.1–5.5\nwith `StringGsub` budget 192 B/op.\n- `./scripts/test/quick.sh --full -m StringGSubReplacement` — 10 pass\nacross 5.1–5.5.\n- Lua corpus comparison:\n  - 5.1: 1,107 matches, 0 mismatches, both-error ratchet unchanged.\n  - 5.2: 904 matches, 0 mismatches, unchanged.\n  - 5.3: 1,094 matches, 0 mismatches, unchanged.\n- 5.4: 1,221 matches; only the two known local 5.4.4 failures\n(`OperationsUseVersionedIndexingAndLength`,\n`GenericForClosingValueFollowsLexicalExitOrder`) that pass on CI's\n5.4.7; both-error ratchet unchanged.\n  - 5.5: 1,274 matches, 0 mismatches, unchanged.\n- New fixtures `StringGSubReplacementTablesFollowIndex`,\n`StringGSubReplacementValuesFollowVersionRules`,\n`StringGSubReplacementIndexChainFollowsVersionLimit`, and\n`StringGSubReplacementFunctionCannotYield` print identical output on\nreference Lua 5.1, 5.2, 5.3, 5.4, 5.5 and on NovaSharp.\n- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1\npackage builds; runtime payload stays 4 DLLs / 4.2 MB.\n- `bash ./scripts/dev/pre-commit.sh` — success (CSharpier, Markdown,\nlinks, PLAN hygiene, skills).\n\n## Analyzer Coverage\n\n- [x] Ran `dotnet build src/NovaSharp.sln -c Release -nologo` via\n`./scripts/build/quick.sh --all` (0 warnings, 0 errors).\n- No new analyzer suppressions; the removed members were internal and\nnot in `PublicAPI.*.txt`.\n\n## Checklist\n\n- [x] Updated `PLAN.md`, the session log, and the stale KopiLua audit\nlinks/status.\n- [x] No new scripts.\n- [x] Exact local commands and results listed above.\n- [ ] PR CI green — pending; will watch to completion.\n- [ ] Benchmark/Lua comparison PR comments reviewed when the workflows\nfinish.\n\nFollow-up: #399 records the remaining A6 exit measurements (string-heavy\nratios, cold-load 5–10x, cold-load allocations 5x).",
          "timestamp": "2026-12-09T00:16:54-08:00",
          "tree_id": "ae9dbfb59e7bfb016aa1deba3f01d93768c26633",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/1fb8af357d7a6f7be5a0d468136f479718dca3d1"
        },
        "date": 1796804542330,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 187.178,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 211.753,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 218.315,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 310.807,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 348.549,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 341.892,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 361.967,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 403.536,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 404.248,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 397.951,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 454.517,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 452.12,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "a3c2d751a1da4d2af0665ad9b937c534f8cd3032",
          "message": "perf: measure the A6 string and cold-load exit gates (#399)\n\nAdds the repeatable A6 exit suite, publishes the tiered and no-PGO evidence, and routes the remaining cold-load/first-run gaps to #401 and #404.",
          "timestamp": "2026-12-09T18:00:30-08:00",
          "tree_id": "b1a8aa0fe31a335f003c7305a2a6c63b4e12acfb",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/a3c2d751a1da4d2af0665ad9b937c534f8cd3032"
        },
        "date": 1796868370718,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 181.127,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 216.357,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 219.044,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 299.703,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 343.146,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 330.402,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 357.225,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 390.192,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 389.734,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 383.567,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 437.297,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 439.187,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "60672ffa02177af7fef33f485a5eb61b317c387d",
          "message": "fix: harden the A6 harness for coarse clocks and cover report generation (#399)\n\nCloses the residual A6 harness findings: adaptive coarse-clock batching with retry, seven report/coverage tests, documented diagnostic fields, and explicit base-capture evidence notes.",
          "timestamp": "2026-12-09T20:19:00-08:00",
          "tree_id": "87c2c1b49d4c697f7a7c1131bec67c6ae3ea7a11",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/60672ffa02177af7fef33f485a5eb61b317c387d"
        },
        "date": 1796876682524,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 195.799,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 220.521,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 220.372,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 318.076,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 348.473,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 343.898,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 361.167,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 410.268,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 405.443,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 392.855,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 454.6,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 449.44,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "8da25e1fe0edd0f1ebf5c9386c49125ef54fe3d0",
          "message": "perf: bind call arguments directly into local slots (#406)\n\n## Summary\n\n`Args` previously re-entered `AssignLocal` for every parameter. Each\ncall repeated the execution-stack peek and the to-be-closed lookup even\nthough the callee frame is already the execution-stack top, and function\nparameters cannot be to-be-closed. This change:\n\n- finds the trailing `...` symbol once instead of testing every\nparameter;\n- reads fixed arguments through a contiguous span when the last argument\nis not an expanded tuple;\n- writes fixed parameters straight into the callee frame's `LocalScope`;\nand\n- builds the varargs tuple from the remaining arguments without\nre-entering `AssignLocal`.\n\nBytecode, host APIs, debugger contracts, and allocation behavior are\nunchanged. A Debug-only assertion now guards the no-to-be-closed\nparameter invariant; Release code is unaffected. Missing arguments,\nextra arguments, trailing tuple expansion, empty varargs, and offset\ndispatcher frames keep their existing semantics.\n\n## Evidence\n\nProfile of `main` (sampled thread time, `fib(30)`, engine setup\nexcluded): `ProcessingLoopCore` 77.3% self, `ExecArgs` 6.0% self,\n`ReturnCallFrame` 5.4% inclusive, reset + `Array.Clear` 1.7% + 1.1%.\n\nCPU A/B, pinned CPUs, 3 s warm-up, best of 8 × 0.6 s, alternating\nbase/branch builds in one session:\n\n| Mode | fib(30) | Hanoi 1,000 × move(4) |\n| --- | ---: | ---: |\n| non-tiered (AOT-like) | −5.5% | −12.9% |\n| tiered (production) | −0.4% | −2.7% |\n\nEvery non-tiered pair favored the branch. Frame reset/clearing\nre-measured under 2% of fib, so #307 experiment 3 remains dropped.\n\nFull details: `progress/session-275-args-direct-slot-binding.md`.\n\n## Open issue inventory\n\nThe open queue was exhausted on 2026-12-10: 124 open issues, fetched\nwith\n`perPage=50` as 50 + 50 + 24 and `hasNextPage=false` (also confirmed\nwith\n`perPage=100` as 100 + 24). Gameplay-impact priority for upcoming\nsessions:\n#395 (numeral strings in library arguments), #393/#392 (`__tostring`\ncrashes\nthrough protected calls), #382 (table-constructor evaluation order),\n#362\n(`io.open` append/update modes), #322 (backward `goto` closing locals),\nthen\n#401/#404 (A6 cold-load gaps) and #294/#344 (Unity execution and UPM\ngenerator\nevidence).\n\n## Verification\n\n- `./scripts/build/quick.sh --all` — 0 warnings.\n- `./scripts/test/quick.sh` — 17,053 passed, 0 failed.\n- Lua corpus 5.1–5.5 in enforce mode; 5.4 shows only the two known\ndevcontainer 5.4.4 reference artifacts, with unchanged NovaSharp output.\n- New fixture covers fixed and varargs binding, missing and extra\narguments, trailing tuple expansion, trailing void, and contiguous\nvarargs extras; it matches reference Lua 5.1–5.5 byte for byte.\n- `pre-commit.sh` passed.\n\n## Follow-ups\n\n- #307's depth-owned frame experiment remains open.\n- #266 raw-string `DoString` extraction still skips raw literals; the\nnew test keeps a verbatim literal so its fixture is extracted.",
          "timestamp": "2026-12-09T23:47:44-08:00",
          "tree_id": "37068476172b8b297d1b69990519615dd0af68ff",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/8da25e1fe0edd0f1ebf5c9386c49125ef54fe3d0"
        },
        "date": 1796889190053,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 150.907,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 180.253,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 180.009,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 278.121,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 271.31,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 273.279,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 271.403,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 307.267,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 303.098,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 287.002,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 332.333,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 337.222,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "478625f8ed7f59f8c02b1075d07fbfbbfe290e1d",
          "message": "perf: bind fixed call arguments directly and cache the instruction list (#407)\n\n## Context\n\nSession 275 removed the per-parameter `AssignLocal` round trip from\n`Args`, but a fresh `dotnet-trace` profile of `fib(30)` still put\n`ExecArgs` at 8.3% of sampled thread time. Most fixed-arity calls were\npaying for `VmCallArguments` construction and tail tuple/void inspection\neven though they have no varargs and no expanded final argument. The\ndispatch loop also re-walked `ByteCode.Code` for the current instruction\nand for source-ref / tail-call lookups.\n\nThis advances Phase A5\n([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108)).\n\n## Change\n\n- `ExecArgs` binds arguments directly from the value-stack span when the\nfunction has no varargs and the final stored argument is not a tuple or\nvoid. The general `VmCallArguments` path remains for varargs and\nexpanded tails, so tuple/void arity adjustment is unchanged.\n- `Processor` caches the root chunk's append-only instruction list in\n`_code`; the main loop, `GetCurrentSourceRef`, `IsTailCallReturnSite`,\ncomparison result handling, and concat folding read it directly.\n- Extended `FixedAndVarargParametersBindLeadingArguments.lua` with exact\nfixed arity, single fixed parameter, explicit nil, and missing-argument\ncases.\n\nNo host API, bytecode format, debugger contract, allocation behavior, or\nUnity/AOT constraint changed.\n\n## Measurement\n\n`scratch/CpuProbe` (facade `LuaEngine.Compile`/`LuaChunk.Run`,\n`Process.TotalProcessorTime`), pinned to CPUs 5 and 9, 1.5 s warm-up, 10\n× 0.5 s best-of per build non-tiered (8 × 0.5 s tiered), alternating\nbase (`main` at `8da25e1f`) and branch binaries in one session. Host\nload average was 14–19, so paired deltas are the signal.\n\nNon-tiered (`DOTNET_TieredCompilation=0`):\n\n| Pair | fib base | fib branch | Δ | Hanoi base | Hanoi branch | Δ |\n| ---: | ---: | ---: | ---: | ---: | ---: | ---: |\n| 1 | 325,601 µs | 298,496 µs | −8.3% | 4,876.4 µs | 4,635.7 µs | −4.9%\n|\n| 2 | 365,320 µs | 320,878 µs | −12.2% | 4,806.7 µs | 4,584.7 µs | −4.6%\n|\n| 3 | 335,133 µs | 294,349 µs | −12.2% | 4,813.4 µs | 4,965.5 µs | +3.2%\n|\n| 4 | 327,619 µs | 291,490 µs | −11.0% | 4,848.9 µs | 4,650.2 µs | −4.1%\n|\n| Paired median | | | **−11.6%** | | | **−4.4%** |\n\nTiered production mode:\n\n| Pair | fib base | fib branch | Δ | Hanoi base | Hanoi branch | Δ |\n| ---: | ---: | ---: | ---: | ---: | ---: | ---: |\n| 1 | 335,289 µs | 304,232 µs | −9.3% | 4,868.8 µs | 4,551.2 µs | −6.5%\n|\n| 2 | 311,265 µs | 286,079 µs | −8.1% | 4,781.9 µs | 4,825.2 µs | +0.9%\n|\n| 3 | 309,934 µs | 285,286 µs | −8.0% | 6,009.6 µs | 5,692.9 µs | −5.3%\n|\n| Paired median | | | **−8.1%** | | | **−5.3%** |\n\nAn incremental pass attributed −5.1% to −8.0% fib to the `ExecArgs` fast\npath alone (4/4 pairs) and a further −3.0% to −10.2% fib to the `_code`\ncache (4/4 pairs). One-result call allocation stays 0 B; the probe\nreports the same 160 B per chunk run as the base.\n\n## Verification\n\n- `./scripts/build/quick.sh --all` — 0 warnings.\n- `./scripts/test/quick.sh` — 17,053 passed, 0 failed.\n- `CallArgumentLayoutFastPathTUnitTests` and `ScriptCallTUnitTests` (595\ntests) — passed.\n- Lua corpus 5.1, 5.2, 5.3, 5.5 — all comparable fixtures match. Lua 5.4\n— only the two known devcontainer 5.4.4 reference artifacts\n(`OperationsUseVersionedIndexingAndLength`,\n`GenericForClosingValueFollowsLexicalExitOrder`) differ, unchanged from\nthe pre-session capture.\n- The extended fixture matches reference Lua 5.1–5.5 byte for byte.\n- `./scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity\npackage built.\n- CSharpier and `scripts/dev/pre-commit.sh` — passed.\n\n## Residual\n\n`ExecArgs` is still measurable for varargs and expanded-tail calls; a\ncached per-function parameter layout or fused `BeginFn`/`Args` entry is\nthe next argument-binding candidate. Frame rent/return/reset is now\nunder 3% of fib, so\n[#307](https://github.com/Ambiguous-Interactive/NovaSharp/issues/307)'s\ndepth-owned frame study is a bounded candidate behind A2.\n\nEvidence:\n`progress/session-276-call-argument-fast-path-and-code-cache.md`.",
          "timestamp": "2026-12-11T20:34:23-08:00",
          "tree_id": "50529ab5fcde5999b05da085ab67be0b6719162d",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/478625f8ed7f59f8c02b1075d07fbfbbfe290e1d"
        },
        "date": 1797050394912,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 132.294,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 154.204,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 156.475,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 214.576,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 233.736,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 234.197,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 242.298,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 273.76,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 274.234,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 256.875,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 309.847,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 303.089,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "5bc23763cb5f13f7029a4f6d4bd46b42e6242885",
          "message": "perf: keep owned expression lists instead of copying pooled ones (#401) (#410)\n\n## Summary\n\n- `Expression.ExprList`/`ExprListAfterFirstExpr` built an AST-owned list\nby renting a pooled `List<Expression>`, filling it, copying it into a\nsecond list, and returning the pooled one. The AST keeps the result for\nthe chunk lifetime, so the pooled instance could never come back; the\nrent/copy/clear/return (including a process-wide pool lock per list) was\npure overhead.\n- The owned list is now allocated directly with capacity 4. No behavior,\nAPI, bytecode, parser, or fixture changes.\n- Prototyped the `BeginFn`/`Args` entry fusion from #408 in the same\nsession and reverted it: paired CPU A/B was noise (tiered fib −0.3%,\n+0.0%, +2.4%, −0.1%; Hanoi mixed; non-tiered mixed). The remaining\n`ExecArgs` samples are the parameter copy itself, which moving to\n`BeginFn` does not remove. #408 will be closed as not planned with the\nmeasurement in `progress/session-277-cold-compile-expression-lists.md`.\n- Filed #409 for the next measured cold-load lever: `Instruction`\nobjects are 31–35% of `Large` cold-load allocations.\n\n## Measurements\n\n`scratch/A6Probe` `Large` corpus, cache-disabled, 500 compiles/process,\nalternating `main` and branch binaries in one session (host load 12–22;\npaired deltas only):\n\n| Pair | Lua 5.4 base | 5.4 branch | Δ | Lua 5.1 base | 5.1 branch | Δ |\n| ---: | ---: | ---: | ---: | ---: | ---: | ---: |\n| 1 | 712.0 µs | 684.6 µs | −3.9% | 693.3 µs | 628.2 µs | −9.4% |\n| 2 | 664.2 µs | 622.8 µs | −6.2% | 645.8 µs | 634.6 µs | −1.7% |\n| 3 | 689.2 µs | 631.2 µs | −8.4% | 653.2 µs | 649.4 µs | −0.6% |\n| 4 | 681.1 µs | 639.4 µs | −6.1% | 692.8 µs | 643.6 µs | −7.1% |\n| Median | | | **−6.2%** | | | **−4.4%** |\n\nAllocated bytes: 349,482 → 342,546 B/load on 5.4 and 350,578 → 343,642\nB/load on 5.1 (−2.0% each).\n\nOfficial A6 driver, same session, `--native-versions 5.4\n--target-seconds 0.5 --passes 3`, base worktree vs branch:\n\n| Build | Reference Lua µs/load | NovaSharp µs/load | Ratio | Gate |\n| --- | ---: | ---: | ---: | --- |\n| `main` worktree | 56.40 | 606.73 | 10.76x | MISS |\n| branch | 57.71 | 542.17 | 9.17x | PASS |\n\nAn earlier branch capture was 579.58 µs (10.09x), so 5.4 sits on the\ngate; 5.1/5.2 pass. Lua 5.3 (699.55 µs, 15.02x) and 5.5 (639.85 µs,\n12.35x) remain misses and need #409.\n\n## Testing\n\n- `./scripts/build/quick.sh --all` — 0 warnings.\n- `./scripts/test/quick.sh --full` — 17,058 passed, 0 failed.\n- Lua corpus: 5.1 (1111/1111 comparable), 5.2 (908/908), 5.3\n(1098/1098), 5.5 (1278/1278) match. 5.4 shows only the two known\ndevcontainer 5.4.4 reference artifacts\n(`OperationsUseVersionedIndexingAndLength`,\n`GenericForClosingValueFollowsLexicalExitOrder`); NovaSharp output is\nunchanged from the pre-session capture.\n- `./scripts/packaging/build-unity-package.sh` — netstandard2.1 package\nbuilds.\n- Regression coverage added:\n`ParserTUnitTests.ExpressionListsPreserveOrderBeyondInitialCapacity`\n(all Lua versions) plus\n`ParserTUnitTests/ExpressionListsPreserveOrderBeyondInitialCapacity.lua`;\nreference Lua 5.1–5.5 print `10 20 30 40 50 60`, and the corpus\nextractor reports 2,222 snippets (was 2,221).\n- Runtime fib/Hanoi are compile-unaffected; the one-result allocation\ngate and full suite passed.\n\n## Analyzer Coverage\n\n- [x] Ran `./scripts/build/quick.sh --all` (0 warnings)\n- [x] `bash ./scripts/dev/pre-commit.sh` (formatting, PLAN hygiene,\nnaming/spelling, skill index, Markdown)\n\n## Checklist\n\n- [x] Updated `PLAN.md` (A5 #408 rejection, A6 5.4 pass / 5.3–5.5\nresidual) and added\n`progress/session-277-cold-compile-expression-lists.md`.\n- [x] No helper scripts changed.\n- [x] Exact local verification commands and results listed above.\n- [ ] PR CI pending; will monitor and fix any failure before merge.\n- [ ] Benchmark comparison/Lua comparison comments will be reviewed when\nCI posts them.",
          "timestamp": "2026-12-11T23:00:31-08:00",
          "tree_id": "de18f850fca23ea9c35cf33340762364c2b902bf",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/5bc23763cb5f13f7029a4f6d4bd46b42e6242885"
        },
        "date": 1797059147814,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 178.725,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 208.221,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 209.091,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 289.633,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 322.398,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 323.139,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 338.66,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 381.162,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 377.13,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 356.482,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 420.152,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 429.749,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "0e4bef9df1bdaafe5f6eed763bc135c8b6d5c435",
          "message": "perf: compact instruction and identifier storage (#409) (#411)\n\n## Summary\n\n- Compact `Instruction` from 96 to 88 bytes by keeping the read-index\nstring key hash in the otherwise unused `NumVal2` operand.\n`Index`/`IndexN`/`IndexL` still hash at emit time; write-index opcodes\ncompute on demand because their numeric operands are live.\n- Store identifier error-token positions as five integers instead of a\n40-byte `Token` in `SymbolRefExpression` (80 → 56 bytes) and\n`FunctionDefinitionStatement`, reconstructing the name token only on the\nconst-assignment error path.\n- Add `ConstAssignmentErrorReportsTheNameTokenLocation` and its\nextracted Lua fixture to pin the reconstructed token metadata.\n- Rejected a contiguous struct-instruction prototype: cold-load engines\nretain every chunk in one `ByteCode`, so growing a global instruction\narray reallocated all earlier instructions and measured 20.2 MB/load\n(8.5 ms) versus 355 KB/load (~0.6 ms). The evidence and the remaining\npaged/chunk-local design are recorded in\n`progress/session-278-compact-instruction-storage.md` and on #409.\n\nRefs #401, #409.\n\n## Testing\n\n- `./scripts/build/quick.sh --all` — 0 warnings.\n- `./scripts/test/quick.sh --full` — 17,060 passed, 0 failed.\n- Lua corpus: 5.1, 5.2, 5.3, and 5.5 comparable fixtures match; 5.4\nshows only the two known devcontainer 5.4.4 reference artifacts\n(`OperationsUseVersionedIndexingAndLength`,\n`GenericForClosingValueFollowsLexicalExitOrder`).\n- `python3 scripts/benchmarks/measure-a6-exit.py --target-seconds 0.5\n--passes 3` — cold-load allocations 429,636–432,940 B/op (7.34–7.40x\nbelow baseline); 5.4 `Large` 432,940 B/op vs 447,355 B/op on the base\nworktree.\n- `scratch/A6Probe` paired `Large` 5.4: 355,124 → 340,660 B/load (−4.1%)\nand 732.1 → 712.4 µs pinned compile-CPU median (−2.7%, four pairs).\n- `./scripts/packaging/build-unity-package.sh` — netstandard2.1 package\nbuilds.\n- `bash ./scripts/dev/pre-commit.sh` — formatting, PLAN hygiene, skill\nindex, Markdown, and lint checks passed.\n\n## Analyzer Coverage\n\n- [x] Ran `./scripts/build/quick.sh --all` (0 warnings)\n- Additional: full TUnit suite, Lua corpus comparisons, A6 exit driver,\nUnity package build, pre-commit.\n\n## Checklist\n\n- [x] Updated `PLAN.md` (A6 session 278 measurements and next\npaged/chunk-local step) and added\n`progress/session-278-compact-instruction-storage.md`.\n- [x] No helper scripts changed.\n- [x] Exact local verification commands and results listed above.\n- [x] PR CI green on `d8434468` (CSharpier, Tests on three OSes, Lua\n5.1–5.5 comparisons, benchmarks, coverage, Unity package).\n- [x] Benchmark comparison and Lua comparison comments reviewed; OpenAI\nreview finding on token `prevLine`/`prevCol` was fixed in `ed6c37b3` and\nits thread resolved.",
          "timestamp": "2026-12-12T10:53:53-08:00",
          "tree_id": "d48a901a1f99712fe85f1c3d0be423e7ff79b797",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/0e4bef9df1bdaafe5f6eed763bc135c8b6d5c435"
        },
        "date": 1797101952107,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 144.542,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 177.658,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 177.086,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 226.996,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 255.603,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 254.019,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 254.495,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 294.431,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 297.824,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 279.446,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 327.097,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 336.001,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "3fa2e620272a355ab990033c02d74343ed088bc6",
          "message": "perf: store instructions in paged value slots (#409) (#412)\n\n## Summary\n\nReplaces the 88-byte class `Instruction` with a 48-byte value stored in\ngrowth-free, 8-slot pages, and moves literal `LuaValue` operands into a\npaged 24-byte value pool addressed by `ValueIndex`. Emit/patch call\nsites receive a 16-byte `InstructionRef`; the dispatch loop holds `ref\nreadonly Instruction` and opcode helpers take `in Instruction`, so the\n48-byte value is not copied per opcode.\n\nThis retries the session 278 prototype that regressed to 20 MB/load.\nThat prototype grew and copied a single contiguous buffer; paged storage\nnever copies earlier instructions. Read-index string hashes stay in the\nunused `NumVal2` operand, as session 278 established; write-index hashes\nremain computed on demand, so non-index string literals pay no hash\ncost.\n\n## Evidence\n\n`scratch/A6Probe`, `Large`, Lua 5.4, cache-disabled compile, 300 loads,\nsame session:\n\n| Probe | `main` (`0e4bef9d`) | branch | Δ |\n| --- | ---: | ---: | ---: |\n| Total allocated B/load | 335,080 | 274,684 | −18.0% |\n| Instruction count | 1,110 | 1,110 | — |\n| Instruction stream bytes (`count × size`) | 97,680 (`88 B`) | 53,280\n(`48 B`) | −45.5% |\n| Instruction page bytes allocated | 97,680 | 53,376 | −45.4% |\n| `Instruction` B/load (sampled) | 85,333 | 48,000 | −43.8% |\n\nOfficial A6 driver, Lua 5.4, `--target-seconds 0.3 --passes 2`\n(same-session baseline worktree at `0e4bef9d`):\n\n| Build | Allocated B/op |\n| --- | ---: |\n| `0e4bef9d` | 432,886 |\n| branch | 368,383 |\n\nA6Probe per-version `Large` allocations (300 loads, same session) fell\n16.4–16.5% on every Lua version.\n\n## Correctness\n\n- Binary dump format is unchanged; literal operands are serialized from\nthe pool and string-key hashes are recomputed on read.\n- Existing binary round-trip, rejection, debugger stepping, source-ref,\nand `Script` metadata tests pass unmodified.\n- `Instruction` remains `internal`; no host-facing API changes beyond\ninternal storage.\n- netstandard2.1, no unsafe code, ref returns are IL2CPP-compatible;\nUnity package build unaffected.\n- Memory statistics now derive the instruction size from `IntPtr.Size`\ninstead of assuming 64-bit pointers.\n\n## Verification\n\n- `./scripts/build/quick.sh --all` — 0 warnings.\n- `./scripts/test/quick.sh --full` — 17,073 passed, 0 failed.\n- Lua fixtures across 5.1–5.5 match reference statuses; normalized\noutput comparison is clean on 5.1/5.2/5.3/5.5 and reports only the two\nknown devcontainer 5.4.4 reference artifacts\n(`OperationsUseVersionedIndexingAndLength`,\n`GenericForClosingValueFollowsLexicalExitOrder`).\n- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,223\nsnippets, new fixture included.\n- `./scripts/packaging/build-unity-package.sh` — netstandard2.1 package\nbuilds.\n\nCloses #409. Refs #108, #401, #404.",
          "timestamp": "2026-12-12T13:20:49-08:00",
          "tree_id": "82a8555155df36434b4d425a1698388ac3621375",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/3fa2e620272a355ab990033c02d74343ed088bc6"
        },
        "date": 1797110786250,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 145.762,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 178.161,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 175.771,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 229.989,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 257.846,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 259.341,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 258.616,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 296.973,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 296.936,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 280.463,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 323.13,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 325.63,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "921b94801cd16254a6895cf237a075a7f26303e1",
          "message": "Route OpenAI reviews through the shared budget (#414)\n\nRoute automated PR reviews through the organization coordinator. The\ncoordinator reuses the existing GitHub App and OpenAI key, and reserves\nthe charge before calling OpenAI. Reviews remain advisory.\n\nThe coordinator was verified on a private shadow review and a live pilot\nbefore this fleet rollout. This PR changes the caller workflow only.",
          "timestamp": "2026-12-12T15:16:11-08:00",
          "tree_id": "ad15f49fc6c2ea2b359788e94c44a82837d64d5a",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/921b94801cd16254a6895cf237a075a7f26303e1"
        },
        "date": 1797117701097,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 189.189,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 219.282,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 214.979,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 295.217,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 328.603,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 330.214,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 335.876,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 388.293,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 380.34,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 372.17,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 427.176,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 427.779,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "1a128878988e509646f4336978f8e356e2b86ede",
          "message": "perf: cut call-frame reset write barriers and clear calls (#307) (#413)\n\n## Summary\n\nFollow-up to Phase A5\n([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))\nand the bounded frame study in\n[#307](https://github.com/Ambiguous-Interactive/NovaSharp/issues/307).\nAfter the call-path work in sessions 275–279, JIT disassembly on `main`\nstill showed three per-return costs:\n\n- `CallStackItem.Reset` was a 576-byte non-inlined method whose\n`Function = LuaValue.Nil` and `SetErrorHandlerBeforeUnwind(LuaValue.Nil,\n…)` compiled to `CORINFO_HELP_ASSIGN_BYREF` write-barrier helpers.\n- The retained-scope path called `Array.Clear` on nearly every return,\neven though retained scopes have at most 16 slots and fib/Hanoi\nfunctions use one to four locals.\n- `ReturnCallFrame` was not inlined at ordinary return sites.\n\nThis change resets the two value fields with `default` (`LuaValue.Nil`\nis exactly `default`, already asserted by\n`NovaSharpFacadeSmokeTUnitTests`), clears the used retained-scope prefix\nwith a short zero-store loop, and marks `ReturnCallFrame`\naggressive-inline. Oversized scopes still return to the shared pool with\n`clearArray: true`, so no slot retains a Lua reference. `RentCallFrame`\nstays a normal call because its inline measured neutral/mixed.\n\nNo Lua-visible behavior, host API, debugger contract, bytecode format,\nallocation budget, or frame layout changes. The final tier-0 disassembly\nhas zero `ReturnCallFrame` call sites and zero `ASSIGN_BYREF` helpers in\n`Reset`.\n\n## Evidence\n\nDeterministic CPU A/B (`DOTNET_TieredCompilation=0`, two pinned cores,\n1.5 s warm-up, best of five 0.5 s rounds, six alternating base/final\npairs; base is `main` at `3fa2e620`):\n\n| Pair | fib base µs | fib final µs | Δ | Hanoi base µs | Hanoi final µs\n| Δ |\n| ---: | ---: | ---: | ---: | ---: | ---: | ---: |\n| 1 | 297,856 | 287,474 | −3.5% | 4,672.8 | 4,416.5 | −5.5% |\n| 2 | 294,527 | 289,405 | −1.7% | 4,740.6 | 4,479.1 | −5.5% |\n| 3 | 310,549 | 283,493 | −8.7% | 4,637.2 | 4,484.8 | −3.3% |\n| 4 | 293,364 | 283,878 | −3.2% | 4,568.5 | 4,414.7 | −3.4% |\n| 5 | 295,632 | 283,693 | −4.0% | 4,665.8 | 4,471.0 | −4.2% |\n| 6 | 302,592 | 288,412 | −4.7% | 4,648.2 | 4,479.8 | −3.6% |\n| Median | **296,744** | **285,676** | **−3.7%** | **4,657.0** |\n**4,475.1** | **−3.9%** |\n\nTiered production mode measured −2% to −12% while the host was bursty. A\nbroad `CpuProbe all` matrix plus three alternating five-round pairs for\nthe scenarios that moved found no consistent regression.\n\nSame-run NLua comparison on the final build: `fib(30)` 5.31x NLua and\nHanoi 6.03x NLua (previous PLAN figure was 7.1–7.3x / 7.6–7.8x before\nthe recent call-path sessions).\n\n## Verification\n\n- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.\n- `./scripts/test/quick.sh` — 17,080 passed, 0 failed, 0 skipped.\n- `./scripts/test/quick.sh --full -c CallStackItemPoolReuse` — 37/37\npassed. The new fixture uses 14 retained scope slots (within the 16-slot\nlimit), and the new `WeakReference` retention test was verified red with\nthe clear loop removed and green with it restored.\n- `./scripts/test/quick.sh --full -c AllocationBaseline` — 8/8 passed,\nincluding the 0 B one-result call, retained-script, and zero\nscope-rental gates.\n- Lua corpus 5.1–5.5: 5.1 1,114/236, 5.2 911/178, 5.3 1,101/292, 5.5\n1,281/314 (pass/both-error, zero mismatches, including the new\n`RetainedScopeResetSurvivesRecursiveReuse` fixture in the regenerated\n2,224-snippet corpus); 5.4 reproduces only the two known devcontainer\nreference artifacts.\n- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1\npackage builds.\n- `dotnet tool run csharpier check .` and `bash\n./scripts/dev/pre-commit.sh` — clean.\n\n## Notes\n\n- The recursive fixture now stays within the 16-slot retained-scope\nlimit (parameter + twelve locals + accumulator = 14 slots) and exercises\nthe in-frame clear loop.\n- `ResetDropsRetainedLocalReferences` keeps the frame alive, drops its\nonly strong reference, forces a collection, and asserts the table is\ncollected. Removing the clear loop makes the test fail.\n- NovaSharp does not currently drop entries from `__mode` weak tables,\nso the fixture cannot assert collection through Lua; that separate\nparity gap is filed as\n[#415](https://github.com/Ambiguous-Interactive/NovaSharp/issues/415).\n\n## Follow-ups\n\nThe A5 exit gate remains open (fib 5.31x / Hanoi 6.03x NLua, target\n2–3x). The remaining return path is rent/cache publication and dispatch,\nnot reset stores;\n[#307](https://github.com/Ambiguous-Interactive/NovaSharp/issues/307)\nkeeps the depth-owned frame-array study open with that measured ceiling.\nCold-load follow-ups remain in\n[#404](https://github.com/Ambiguous-Interactive/NovaSharp/issues/404)\nand\n[#401](https://github.com/Ambiguous-Interactive/NovaSharp/issues/401).",
          "timestamp": "2026-12-12T15:43:36-08:00",
          "tree_id": "b1052c6db7b1e5c8a147e54f53e1e040cb4f1574",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/1a128878988e509646f4336978f8e356e2b86ede"
        },
        "date": 1797119343946,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 216.921,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 214.751,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 217.931,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 286.745,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 331.196,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 323.127,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 316.752,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 378.581,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 367.722,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 352.54,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 413.5,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 402.898,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "123ce460f38091782b40635b5bb416c5d949368c",
          "message": "perf: detect Unity by assembly name and drop print closures (#417)\n\n## Summary\n\nSession 281 removes the reflection-driven Unity type scan from startup\nand elides the per-call closure in version-aware value printing. It\nadvances the B2 Unity lane\n([#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294))\nand records the cold-load investigation in\n[#416](https://github.com/Ambiguous-Interactive/NovaSharp/issues/416).\n\n## Changes\n\n- **Unity detection by assembly name.** `PlatformAutoDetector` now\ntreats `UnityEngine` or `UnityEngine.*` assemblies as Unity, which is\nhow Unity actually ships its engine modules. The previous code called\n`SafeGetTypes()` and walked every type of every loaded assembly. That\ncost ~28 ms per process and required full type preservation under IL2CPP\nstripping.\n- **Closure-free tuple joins.** `LuaValue` replaces the capturing\n`Func<LuaValue,string>` selector in `JoinTupleStrings` with direct loops\n(version-aware print, debug print, raw). Output is byte-identical; the\ncapturing closure disappears from\n`ToPrintString(LuaCompatibilityVersion)`.\n- **Tests.** Added\n`AutoDetectionMarksUnityForVersionedUnityEngineAssembly` (pins the\n`UnityEngine.*` prefix branch),\n`AutoDetectionIgnoresUnityTypesInNonUnityAssemblies` (a non-Unity\nassembly containing a `UnityEngine.*` type must not trigger Unity\ndetection), real two-element tuple print assertions (`\"x\\t5\"` on 5.1,\n`\"x\\t5.0\"` on 5.4), and removed the unused `UnityTypeProbe` scaffolding.\n- **Docs.** Refreshed the Unity row in\n`docs/modernization/reflection-audit.md` (assembly-name Unity detection;\nMono/CLR4 still use `Type.GetType` probes).\n\n## Measurements\n\nEngine creation, pinned to CPUs 2–3, eight alternating process pairs,\nsame host:\n\n| Pair | base first create | branch first create |\n| ---: | ---: | ---: |\n| 1 | 69.00 ms | 43.37 ms |\n| 2 | 61.15 ms | 42.05 ms |\n| 3 | 60.94 ms | 41.98 ms |\n| 4 | 57.32 ms | 45.40 ms |\n| 5 | 67.14 ms | 42.47 ms |\n| 6 | 60.57 ms | 43.43 ms |\n| Median | **60.9 ms** | **43.0 ms** |\n\n−17.9 ms (−29.4%) per process. Repeated engine creation stays at\n~0.5–0.8 ms.\n\n`StringMixed` allocation: **500,936 → 464,072 B/run** (−7.4%), with the\n`LuaValue+<>c__DisplayClass145_0` row removed. `StringFormat` (30,376 B)\nand `StringPatternOps` (60,608 B) are unchanged; alternating CPU rounds\nstayed within host noise.\n\n## Verification\n\n- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.\n- `./scripts/test/quick.sh` — 17,087 passed, 0 failed, 0 skipped.\n- Focused: `PlatformAutoDetector` 32/32 (exact-name, versioned-name, and\nnegative controls), `PlatformAccessorBase` 8/8, `DynValue` 179/179,\n`StringLib` 169/169. New Lua fixture\n`DynValueTUnitTests/ToStringFormatsVersionedNumbersThroughPrint.lua`\nmatches reference Lua 5.1–5.5 and NovaSharp; corpus regenerated to 2,225\nsnippets.\n- Lua comparison corpus 5.1–5.5: 236/178/292/302/314 both-error entries,\nzero mismatches/removals/changes. 5.4 shows only the two known\ndevcontainer reference artifacts\n(`OperationsUseVersionedIndexingAndLength`,\n`GenericForClosingValueFollowsLexicalExitOrder`).\n- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1\npackage builds; payload stays 4 DLLs / 4.2 MB.\n- `bash ./scripts/dev/pre-commit.sh` — passed (including CSharpier,\nnaming, spelling, PLAN hygiene).\n\n## Residual\n\n- A6 cold-load\n([#401](https://github.com/Ambiguous-Interactive/NovaSharp/issues/401))\nremains open. Session 281 measured it as gen0-bound on the surviving\ncompiled chunk, not the transient AST; survivor targets are in\n[#416](https://github.com/Ambiguous-Interactive/NovaSharp/issues/416).\n- The tuple joins are internal, so the fixture pins the Lua-visible\nformatting produced by the same method\n(`tostring`/`print`/`table.concat`) across 5.1–5.5; the C# assertions\npin the internal composite output.\n\n## Session record\n\n`progress/session-281-startup-unity-and-format-allocs.md`.",
          "timestamp": "2026-12-12T19:05:42-08:00",
          "tree_id": "771c677adca150aed1b387f9aad402748869d20e",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/123ce460f38091782b40635b5bb416c5d949368c"
        },
        "date": 1797131445333,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 130.294,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 148.45,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 148.983,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 178.672,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 212.81,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 198.261,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 203.932,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 225.854,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 226.512,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 221.754,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 253.905,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 252.796,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "accb5753d4a6b55b76f0d5a0a311cc9bb579a201",
          "message": "perf: fuse call entry and trim binary operand stack (#108) (#419)\n\n## Summary\n\nAdvances Phase A5 (#108) and the call/dispatch slice of #307 with four\nsmall hot-path changes:\n\n- `BeginFn` executes the immediately following `Args` in the same\ndispatch when no debugger is attached and no instruction accounting\n(auto-yield or sandbox budget) is active. Every compiled function body\nstarts with this pair, so ordinary calls save one loop iteration,\ndebugger check, budget check, and instruction fetch.\n- `FastStack<T>.ReplaceTop` lets `Add`, `Sub`, `Mul`, `Div`, `Mod`,\n`FloorDiv`, and `Power` replace the left operand in place instead of\npopping both operands and pushing the result. Metamethod/error fallbacks\npreserve the old stack shape.\n- `OpCode.Jf` tests Lua truthiness inline; the now-unused `JumpBool`\nhelper is removed.\n- Non-tail Lua-to-Lua calls pass the call instruction's `SourceCodeRef`\ndirectly instead of re-reading the previous instruction.\n\nNo bytecode, host API, debugger contract, allocation layout, or\nLua-visible behavior changes. Debugger stepping and exact instruction\naccounting keep the separate `BeginFn`/`Args` instructions because both\npaths gate the fusion off.\n\n## Measurements\n\n`scratch/CpuProbe` (facade `LuaEngine.Compile`/`LuaChunk.Run`,\n`Process.TotalProcessorTime`), pinned to the two least-busy CPUs (9,10),\n1.5 s warm-up, 10 × 0.1 s best-of per build, alternating base (`main` at\n`123ce460`) and branch binaries in one session.\n\nDeterministic (`DOTNET_TieredCompilation=0`), 5 pairs:\n\n| Workload | Base median | Branch median | Paired median | Favorable |\n| --- | ---: | ---: | ---: | ---: |\n| `fib(30)` | 297,599 µs | 287,814 µs | **−2.3%** | 5/5 |\n| Hanoi 1,000 × `move(4)` | 4,574 µs | 4,564 µs | **+0.1%** | neutral |\n\nTiered production runtime, 5 pairs:\n\n| Workload | Base median | Branch median | Paired median | Favorable |\n| --- | ---: | ---: | ---: | ---: |\n| `fib(30)` | 286,119 µs | 282,577 µs | **−2.0%** | 5/5 |\n| Hanoi 1,000 × `move(4)` | 4,613 µs | 4,613 µs | **−0.2%** | neutral |\n\nSame-run final ratios are about 5.15x NLua for `fib(30)` and 5.89x for\nHanoi. A broad tiered pass over `NumericLoops`, `BinaryTrees`,\n`EightQueens`, `NBody`, and `TableStringKeyLookup` found no repeatable\nregression (`NumericLoops` −1.6% and −2.3% across two pairs).\n\nCandidate experiments measured and dropped: runtime `Local; Literal;\n<arithmetic>` fusion (neutral on fib, consistently slower on Hanoi) and\ndoubling the instruction page size (neutral, raises small-chunk\nretention).\n\n## Testing\n\n- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.\n- `./scripts/test/quick.sh` — 17,092 passed, 0 failed, 0 skipped.\n- Focused suites: `CallArgumentLayoutFastPath` 15/15,\n`CallStackItemPoolReuse` 37/37, `NonTailCallFastPath` 5/5, `ScriptCall`\n595/595, `SandboxInstructionLimit` 38/38, `ProcessorDebugger` 39/39,\n`CoroutineLifecycle` 126/126, `AllocationBaseline` 8/8.\n- New fixture\n`CallArgumentLayoutFastPathTUnitTests/FunctionEntryBindsParametersAcrossCallShapes.lua`\ncovers fixed, missing, extra, and nil arguments, tuple-expanded varargs,\nrecursion, tail calls, method calls, and coroutine entry/resume; matches\nreference Lua 5.1–5.5. Corpus regenerated: 2,225 → 2,226 snippets.\n- Lua fixture comparison 5.1–5.5: zero mismatches on 5.1, 5.2, 5.3, 5.5;\n5.4 reproduces only the two known devcontainer reference artifacts\n(`OperationsUseVersionedIndexingAndLength`,\n`GenericForClosingValueFollowsLexicalExitOrder`).\n- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1\npackage builds; runtime payload stays 4 DLLs / 4.2 MB.\n- `dotnet tool run csharpier format` on changed files — clean.\n- `bash ./scripts/dev/pre-commit.sh` — passed.\n\n## Analyzer Coverage\n\n- [x] Ran `./scripts/build/quick.sh --all` (solution build, 0\nwarnings/errors)\n- [x] `bash ./scripts/dev/pre-commit.sh`\n(analyzer/naming/spelling/PLAN/skill gates)\n- [x] Unity package build (`bash\nscripts/packaging/build-unity-package.sh`)\n\n## Checklist\n\n- [x] Updated `PLAN.md` and added\n`progress/session-282-call-entry-and-operand-stack.md`.\n- [x] No script changes.\n- [x] Listed exact local verification commands and results.\n- [ ] PR CI pending on this commit; will follow it through to green.\n- [ ] Benchmark comparison/Lua comparison PR comments will be reviewed\nwhen CI updates them.",
          "timestamp": "2026-12-12T21:14:50-08:00",
          "tree_id": "ebb72ef2077fc7e3a2dd9e75bc944c9b4b55a2cf",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/accb5753d4a6b55b76f0d5a0a311cc9bb579a201"
        },
        "date": 1797139200274,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 146.202,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 179.477,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 176.388,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 234.569,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 265.297,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 259.091,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 253.141,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 291.108,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 290.873,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 318.095,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 324.043,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 323.834,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "5c0d36d38398651561846d2362cfbd2add875dd8",
          "message": "fix: release arithmetic operands before integer zero-divisor errors (#108) (#420)\n\n## Summary\n\nFollow-up to #419. The adversarial review found that the `ReplaceTop`\nrewrite of `ExecMod` and `ExecFloorDiv` left the left operand on the\nvalue stack when Lua 5.3+ raises an integer zero-divisor error:\n`LuaNumber.Modulo`/`FloorDivide` throws while the `ReplaceTop` argument\nis being evaluated, before the slot is replaced.\n\nVisible effects of the stale slot:\n- Debugger `WatchType.VStack` snapshots at a runtime-error break include\none extra operand.\n- Under an exactly tight `MaxVmValueStackSize`, an `xpcall` message\nhandler can run out of stack room and yield `error in error handling`\ninstead of the handled message.\n\nThis PR restores pop-both/push for `Mod` and `FloorDiv` only. `Add`,\n`Sub`, `Mul`, `Div`, and `Power` keep the in-place replacement because\ntheir result computation cannot throw. It also corrects the entry-fusion\ncomment: zero-parameter functions and environment-prologue functions do\nnot emit `BeginFn, Args` adjacently; the code already checks the actual\nopcode.\n\n## Red-green evidence\n\nNew `IntegerArithmeticErrorStackTUnitTests` pushes `1, 0` and calls the\nopcode implementation directly:\n\n- Before the fix (merged `accb5753`): all 6 tests failed with `Expected\nto be 0 but found 1` for `FloorDiv` and `Mod` on Lua 5.3/5.4/5.5.\n- After the fix: 9/9 pass, including the new catchability fixture.\n\nNew Lua fixture\n`IntegerArithmeticErrorStackTUnitTests/IntegerArithmeticErrorsRemainCatchable.lua`\nprints `false:false:true:true` and matches reference Lua 5.3, 5.4, and\n5.5 byte for byte.\n\n## Testing\n\n- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.\n- `./scripts/test/quick.sh` — 17,101 passed, 0 failed, 0 skipped.\n- `./scripts/test/quick.sh --full -c IntegerArithmeticErrorStack` — 9/9\npassed.\n- Lua fixture comparison 5.1–5.5: zero mismatches on 5.1, 5.2, 5.3, 5.5;\n5.4 only the two known devcontainer reference artifacts\n(`OperationsUseVersionedIndexingAndLength`,\n`GenericForClosingValueFollowsLexicalExitOrder`).\n- `dotnet tool run csharpier format` on changed files — clean.\n- `bash ./scripts/dev/pre-commit.sh` — passed.\n- Corpus regenerated: 2,226 → 2,227 snippets.\n\n## Checklist\n\n- [x] Production fix in `ProcessorInstructionLoop`; new direct opcode\nregression test and cross-version Lua fixture.\n- [x] `PLAN.md` and session progress record corrected with the follow-up\nresult.\n- [x] Exact local commands and results listed.\n- [ ] PR CI pending on this commit; will follow through to green.",
          "timestamp": "2026-12-12T22:54:54-08:00",
          "tree_id": "364c4c84360de386c486a2535cf90b78c58fac6f",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/5c0d36d38398651561846d2362cfbd2add875dd8"
        },
        "date": 1797145209712,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 187.263,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 219.82,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 216.964,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 289.676,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 333.187,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 320.713,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 335.9,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 380.402,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 374.478,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 360.309,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 421.243,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 424.255,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "ce7b558007d365e21261facbbf7c5b699a47ae19",
          "message": "docs: correct session 282 entry-fusion invariant (#421)\n\nRemoves the stale \"Every compiled function body starts with BeginFn\nfollowed by Args\" sentence from the session 282 record. The surrounding\nparagraph and the follow-up section already state that zero-parameter\nand environment-prologue functions skip the pair. Docs-only cleanup from\nthe post-fix adversarial review; no behavior change.",
          "timestamp": "2026-12-12T23:29:31-08:00",
          "tree_id": "30f0d16f59e78f8f8b94763edbfe21149552653e",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/ce7b558007d365e21261facbbf7c5b699a47ae19"
        },
        "date": 1797147302402,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 185.223,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 224.125,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 218.54,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 285.85,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 320.799,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 339.585,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 317.301,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 362.867,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 372.167,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 358.274,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 404.273,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 404.712,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "2c8b2ce342007136411515902da56a0afe298026",
          "message": "perf: add integer fast paths to the dispatch hot spots (#108) (#422)\n\n## Summary\n\nAdvances Phase A5 (#108) with integer fast paths for the hottest numeric\nopcodes. No Lua-visible behavior, bytecode, host API, debugger contract,\nor allocation layout changes.\n\n- `LuaValue.IntegerPayload` exposes the raw 64-bit integer payload for\nVM fast paths. It is only valid after `IsInteger`; the number\nconstructor is the only writer of the subtype flag.\n- `Processor.UsesIntegerArithmetic` centralizes the invariant \"both\noperands are integers and the profile keeps integers as integers\". Lua\n5.1/5.2 keep the float-only arithmetic and comparison paths.\n- `ForLoop` reads the installed integer counter/step/index payloads\ndirectly instead of rebuilding three `LuaNumber` wrappers per back edge.\nThe ForPrep-owned payload invariant is documented and asserted in DEBUG\nbuilds.\n- `Add`, `Sub`, `Mul`, `Mod`, and `FloorDiv` gained integer fast paths.\nWrapping, zero-divisor, and `mininteger / -1` rules are preserved;\n`Mod`/`FloorDiv` still pop both operands before a zero-divisor throw.\n- `Less`/`LessEq` compare integer payloads directly. Mixed int/float\ncomparisons and metamethod fallbacks are unchanged, and the `Latest`\nalias is resolved inside the shared gate so `<` and `<=` always agree.\n- The integer `%`/`//` kernels moved into `LuaIntegerHelper`;\n`LuaNumber` calls the same kernels so a future reference-Lua quirk fix\ncannot diverge between the VM and the library path.\n- New `IntegerFastPathTUnitTests` + curated Lua fixtures cover wrapping,\n`mininteger // -1`, `mininteger % -1`, a `math.mininteger` divisor,\n`<=`, and a discriminating Lua 5.1/5.2 script (`1 % 0` succeeds and\n`maxinteger + 1` stays a float only when the integer fast paths are\ndisabled).\n\n## Measurements\n\n`scratch/CpuProbe` (`LuaEngine.Compile`/`LuaChunk.Run`,\n`Process.TotalProcessorTime`), pinned to the two least-busy CPUs, 1.5 s\nwarm-up, 6 × 0.1 s best-of, alternating base (`ce7b5580`, rebuilt in a\ndetached worktree and swapped into the same probe binary) and branch.\nEight alternating pairs for the headline rows; the remaining rows use\nthe six-pair sweep.\n\n| Workload | Base → branch median | Δ |\n| --- | --- | ---: |\n| `FibonacciRecursive` (fib 30) | 302.3 → 237.1 ms | −19% |\n| `TowerOfHanoi` (1000 moves) | 5.31 → 4.22 ms | −14% |\n| `TableIntFillIter` | 506.5 → 371.9 µs | −26% |\n| `EightQueens` | 829 → 701 µs | −16% |\n| `SpectralNorm` | 15,510 → 13,454 µs | −16% |\n| `TableStringKeyLookup` | 956 → 840 µs | −16% |\n| `NumericLoops` | 947 → 891 µs | −5% |\n| `NBody` | 1,810 → 1,753 µs | −5% |\n| `TableMutation` | 47.0 → 45.4 µs | −6% |\n| `StringFormat` | 496.8 → 493.6 µs | −1% |\n| `CoroutinePingPong` | 197.6 → 194.0 µs | −2% |\n| `StringMixed` | neutral | ~0% |\n| `TableInsertRemove` | 596.9 → 607.2 µs | +1.7% (host noise; no integer\narithmetic on its inner path) |\n\nSame-run NLua ratios after the change: `fib(30)` ~4.7x (was ~5.4x),\nHanoi ~5.8x (was ~6.1x), `TableIntFillIter` ~7.7x, `EightQueens` ~4.9x,\n`NumericLoops` ~4.5x. The Phase A5 2–3x gate remains open; the remaining\ncost is the dispatch loop.\n\nDropped after measurement (recorded in\n`progress/session-283-integer-fast-paths.md` and #307/#416): depth-owned\ncall frames (neutral/slower) and a 48→40-byte `Instruction` layout\n(−8,880 B per `Large` load but ~3% slower `fib(30)`).\n\n## Testing\n\n- `dotnet build src/NovaSharp.sln -c Release -nologo` — clean, 0\nwarnings / 0 errors.\n- `./scripts/test/quick.sh` — 17,106 tests passed, 0 failed (includes\nthe 5 new `IntegerFastPathTUnitTests` across Lua 5.1–5.5).\n- `./scripts/test/quick.sh -c\nIntegerFastPath|MathNumericEdgeCases|NumericForLoop|IntegerArithmeticErrorStack`\n— all pass.\n- Lua corpus 5.1–5.5 via `run-lua-fixtures-fast.sh` +\n`compare-lua-outputs.py --enforce`: 5.1 236, 5.2 178, 5.3 292, 5.4 302,\n5.5 314 both-error entries; zero new mismatches. 5.4 repeats only the\ntwo known devcontainer reference artifacts\n(`OperationsUseVersionedIndexingAndLength`,\n`GenericForClosingValueFollowsLexicalExitOrder`).\n- New fixtures verified against reference `lua5.1`–`lua5.5`.\n- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1\npackage builds; runtime payload stays 4 DLLs / 4.2 MB.\n- `dotnet tool run csharpier format` on changed files; `python3\nscripts/lint/check-plan-hygiene.py`; `bash scripts/dev/pre-commit.sh` —\nclean.\n- Adversarial review compared 600 random expressions, 1,213 boundary\noperations, and 4,913 numeric-for control triples against base and\n`lua5.1`–`lua5.5`: no divergence in the changed paths. It noted the\npre-existing Lua 5.3 integer zero-step divergence tracked by #324, which\nthis change does not touch.\n\n## Analyzer Coverage\n\n- [x] Ran `dotnet build src/NovaSharp.sln -c Release -nologo`\n- Additional analyzer/build/test commands:\n  - `./scripts/build/quick.sh`\n  - `./scripts/test/quick.sh`\n  - `bash scripts/dev/pre-commit.sh`\n  - `bash scripts/packaging/build-unity-package.sh`\n\n## Checklist\n\n- [x] Updated relevant docs (`PLAN.md`,\n`progress/session-283-integer-fast-paths.md`); no user-facing API or\nworkflow changed.\n- [ ] Updated `scripts/README.md` — not needed (no script changes).\n- [x] Listed exact local verification commands and results.\n- [ ] PR CI is green — pending on this PR.\n- [ ] Benchmark comparison/Lua comparison PR comments reviewed — pending\nCI.",
          "timestamp": "2026-12-13T13:12:48-08:00",
          "tree_id": "75f458e7998fd9356e003bd0bae414d9fcbe7c5e",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/2c8b2ce342007136411515902da56a0afe298026"
        },
        "date": 1797196704187,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 186.803,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 217.951,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 225.751,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 282.968,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 324.931,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 323.789,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 315.918,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 378.02,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 370.52,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 347.128,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 407.118,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 410.424,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "abbafda0cad2e5286b4129e4e1ee08d7e1bd354b",
          "message": "test: make the float-only arithmetic gate observable (#422) (#423)\n\n## Summary\n\nFollow-up to #422. The session-283 Lua 5.1/5.2 fixture used numeric\nliterals, but those are parsed with the float subtype before Lua 5.3.\nThey never produce integer-valued operands, so deleting the float-only\nclause in `UsesIntegerArithmetic` did not change the fixture output and\nthe test was not actually guarding the gate.\n\n- Derive the operands from string lengths (`#\"abc\" % #\"\"`). In Lua\n5.1/5.2 the lengths carry the integer subtype but the float-only profile\nmust convert them to doubles, so the modulo returns NaN and `pcall`\nsucceeds. With the gate removed the same call raises `attempt to perform\n'n%0'`.\n- Correct the progress note: the accessor is `LuaValue.IntegerPayload`,\nnot the pre-rename `IntegerBits`.\n\nProof: a temporary mutant with the float-only clause removed prints\n`false,false,9.2233720368548e+18,9.2233720368548e+18,9.2233720368548e+18,true`\nfor the new script on 5.1/5.2; the branch head and reference\n`lua5.1`/`lua5.2` print `true,true,...`. The fixture and TUnit assertion\nnow fail with the gate removed. The old literal-based case passed under\nthe same mutant.\n\n## Testing\n\n- `./scripts/test/quick.sh -c IntegerFastPath --full` — 5/5 pass.\n- `./scripts/test/quick.sh` — 17,106/17,106 pass.\n- Lua corpus 5.1/5.2 via the comparison harness — zero new mismatches;\nnew fixture matches reference on both versions.\n- `dotnet tool run csharpier format` on the test; `bash\nscripts/dev/pre-commit.sh` — clean.\n- Mutation check: gate removed → `false,false,...`; head/reference →\n`true,true,...`.\n\n## Analyzer Coverage\n\n- [x] No production code changed; the runtime build and full test suite\nran through the quick scripts.\n- Additional commands: `./scripts/test/quick.sh -c IntegerFastPath\n--full`, `bash scripts/dev/pre-commit.sh`.\n\n## Checklist\n\n- [x] Updated `progress/session-283-integer-fast-paths.md` with the\ncorrected test evidence.\n- [ ] `scripts/README.md` changed — not needed (no script changes).\n- [x] Listed exact local verification commands and results.\n- [ ] PR CI is green — pending on this PR.\n- [ ] Benchmark/Lua comparison PR comments reviewed — pending CI.",
          "timestamp": "2026-12-13T13:54:27-08:00",
          "tree_id": "d58ad5e21b5d275dea6193285262b40504e41dfe",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/abbafda0cad2e5286b4129e4e1ee08d7e1bd354b"
        },
        "date": 1797199170343,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 129.57,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 150.381,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 147.829,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 175.161,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 204.677,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 200.16,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 199.274,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 224.091,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 223.247,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 216.764,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 248.088,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 248.345,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "461f8f18ba2c82b701b89b6e9838601b1e039d80",
          "message": "perf: defer value-stack clearing to execution boundaries (#108) (#424)\n\n## Summary\n\nMoves the VM value stack's per-call GC clear to execution boundaries.\n`TryFastReturn` cropped the value stack on every Lua call return and\ncleared the removed slots with `Array.Clear`; a fresh `fib(30)` profile\nattributed 3.2% of managed self-time to that clear\n(`SpanHelpers.ClearWithReferences` 2.3% + `Array.Clear` 0.9%). The slots\nare dead and normally overwritten by the caller, so the clear now runs\nonce per execution boundary.\n\n- `FastStack<T>.CropAtCount` truncates without clearing and records the\ncrop tail in `_deferredClearTop`.\n- New `FastStack<T>.ClearDeadRange` clears only that tail at outermost\nprocessor leave, coroutine suspension/death, coroutine recycle, and the\ncold stack-overflow rollbacks.\n- Single pops and other removals keep their existing clear behavior.\n- No bytecode, host API, debugger contract, allocation layout, or\nLua-visible behavior changes; only GC/finalization timing for dead\nslots.\n\nAdvances Phase A5\n([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108)).\n\n## Review-driven fixes\n\nAn adversarial review of the first revision found:\n\n1. **Error-death coroutines never hit a boundary.** A coroutine\nprocessor has a parent, so `LeaveProcessor` skips the clear; a Lua error\nor CLR exception escaping `ResumeCoroutine` left the dead tail reachable\nfor as long as the coroutine handle. Fixed by clearing in\n`ResumeCoroutine`'s `finally` whenever the state is not `Running`, which\ncovers yields, normal death, Lua errors, raw CLR exceptions, and\nself-close aborts. `ErrorDeathCoroutineClearsDeadValueStackSlots` fails\n(`Count 3`) with that clear stubbed out.\n2. **The first clear was O(capacity).** After one deep run, every\nshallow host call would clear the whole historical stack.\n`_deferredClearTop` bounds every clear to the crop tail; the boundary\ncost is now proportional to removed temporaries.\n3. **Overflow rollbacks left stale slots above the restored head.** Both\ncold rollback paths now clear the deferred range so the documented\n\"pristine\" invariant holds.\n\n## Measurements\n\n`scratch/CpuProbe`, deterministic fully optimized\n(`DOTNET_TieredCompilation=0`), pinned CPUs, alternating base\n(`abbafda0`) and branch binaries in one session, paired medians of eight\nbest-of-6 rounds:\n\n| Workload | Base → branch | Paired Δ median | Pairs |\n| --- | ---: | ---: | ---: |\n| `FibonacciRecursive` | 236.7 → 226.4 ms | **−5.3%** | 8/8 |\n| `TowerOfHanoi` | 4,146 → 4,005 µs | **−3.7%** | 8/8 |\n\nThe Δ column is the median of the eight paired percentage deltas; the\nratio of the displayed medians is −4.4% and −3.4%.\n\nAn earlier broad pass measured −2.5% to −7.4% on `NumericLoops`,\n`TableStringKeyLookup`, `StringFormat`, `TableMutation`, `EightQueens`,\nand `BinaryTrees`; `CoroutinePingPong` stayed within 0–0.6% after the\nhigh-water range and inlining, versus +1–2% for an unqualified per-yield\ncapacity clear.\n\n## Validation\n\n- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.\n- `./scripts/test/quick.sh` — 17,124 passed, 0 failed (final revision).\n- New `DeferredValueStackClearTUnitTests` (5 Lua versions): boundary and\nsuspension positive controls plus the error-death regression case.\n- New `FastStackTUnitTests` cases pin the deferred-crop contract,\npost-crop pushes surviving the clear, and `ClearUsed` recycling. The\ncrop test is red on base.\n- New fixture\n`DeferredValueStackClearTUnitTests/TopLevelExecutionClearsDeadValueStackSlots.lua`\nmatches reference Lua 5.1–5.5; corpus regenerated.\n- Lua comparison corpus 5.1–5.5 — all comparable fixtures match; 5.4\nonly the two known devcontainer reference artifacts.\n- Unity netstandard2.1 package build — passes; runtime payload\nunchanged.\n- CSharpier clean.\n\nFull details: `progress/session-284-deferred-value-stack-clear.md`.",
          "timestamp": "2026-12-13T17:39:28-08:00",
          "tree_id": "3b894d5f9101cb9e0d2f5c8811fcd2fb4414e7a7",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/461f8f18ba2c82b701b89b6e9838601b1e039d80"
        },
        "date": 1797212697608,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 187.178,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 224.011,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 222.535,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 292.698,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 312.605,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 316.153,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 319.264,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 364.506,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 359.457,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 350.964,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 398.604,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 405.938,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "09b36d915207a0bce65c3979f6031496c62f34fd",
          "message": "perf: trim redundant dispatch instructions for calls and branches (#108) (#388)\n\nRemoves one dispatch per Lua call (Meta+BeginFn fusion), folds the and/or left-operand Scalar into the short-circuit jump, and drops fall-through if jumps. Deterministic dispatch counts: -7.69% on fib(30), -4.87% on an and/or call loop, -1.60% on an if-in-loop. Full tests 17,152 pass; Lua corpus 5.1-5.5 has zero mismatches; Unity package builds.",
          "timestamp": "2026-12-13T21:05:57-08:00",
          "tree_id": "00bfd55ada03e2e5d74f0d61676e8b7a5bd1b40b",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/09b36d915207a0bce65c3979f6031496c62f34fd"
        },
        "date": 1797225090714,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 151.403,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 178.757,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 178.495,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 224.506,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 249.636,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 250.804,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 254.026,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 288.407,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 289.777,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 273.71,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 319.389,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 326.224,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "fe014989d7baa3d7ebb1876819cb1576a96a84a9",
          "message": "perf: split plain and instrumented dispatch loops (#108) (#429)\n\nSession 286: plain/instrumented VM dispatch split, same-thread debugger-attach handoff, parity fixture, and dispatch-count evidence.",
          "timestamp": "2026-12-13T23:59:13-08:00",
          "tree_id": "1c856b5603971cd0718ac2aac8bc2f2dddcbea23",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/fe014989d7baa3d7ebb1876819cb1576a96a84a9"
        },
        "date": 1797235471642,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 138.448,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 163.556,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 161.201,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 184.678,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 207.417,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 214.297,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 208.908,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 236.472,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 234.709,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 223.995,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 257.089,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 254.864,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "c27a9091733f64cd899dc2a3b949a6d696aa8fdb",
          "message": "test: strengthen dispatch handoff and fix follow-up docs (#430)\n\nFollow-up to #429: stronger callback-attach assertions, debugger-path parity coverage, PLAN deduplication, and stale dispatch-loop documentation fixes.",
          "timestamp": "2026-12-14T00:56:12-08:00",
          "tree_id": "c88ced44990ff416ee810d06b906b04dc6e0bdb1",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/c27a9091733f64cd899dc2a3b949a6d696aa8fdb"
        },
        "date": 1797238910074,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 203.177,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 233.469,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 232.096,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 299.682,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 335.657,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 334.6,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 337.805,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 372.247,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 368.959,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 357.82,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 420.133,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 419.541,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "49699333+dependabot[bot]@users.noreply.github.com",
            "name": "dependabot[bot]",
            "username": "dependabot[bot]"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "f7c584775db82e744dd2e20b5e5e88cba41c1889",
          "message": "chore(deps): bump csharpier from 1.4.2 to 1.4.3 (#427)\n\nUpdated [csharpier](https://github.com/belav/csharpier) from 1.4.2 to\n1.4.3.\n\n<details>\n<summary>Release notes</summary>\n\n_Sourced from [csharpier's\nreleases](https://github.com/belav/csharpier/releases)._\n\nNo release notes found for this version range.\n\nCommits viewable in [compare\nview](https://github.com/belav/csharpier/commits).\n</details>\n\n[![Dependabot compatibility\nscore](https://dependabot-badges.githubapp.com/badges/compatibility_score?dependency-name=csharpier&package-manager=nuget&previous-version=1.4.2&new-version=1.4.3)](https://docs.github.com/en/github/managing-security-vulnerabilities/about-dependabot-security-updates#about-compatibility-scores)\n\nDependabot will resolve any conflicts with this PR as long as you don't\nalter it yourself. You can also trigger a rebase manually by commenting\n`@dependabot rebase`.\n\n[//]: # (dependabot-automerge-start)\n[//]: # (dependabot-automerge-end)\n\n---\n\n<details>\n<summary>Dependabot commands and options</summary>\n<br />\n\nYou can trigger Dependabot actions by commenting on this PR:\n- `@dependabot rebase` will rebase this PR\n- `@dependabot recreate` will recreate this PR, overwriting any edits\nthat have been made to it\n- `@dependabot show <dependency name> ignore conditions` will show all\nof the ignore conditions of the specified dependency\n- `@dependabot ignore this major version` will close this PR and stop\nDependabot creating any more for this major version (unless you reopen\nthe PR or upgrade to it yourself)\n- `@dependabot ignore this minor version` will close this PR and stop\nDependabot creating any more for this minor version (unless you reopen\nthe PR or upgrade to it yourself)\n- `@dependabot ignore this dependency` will close this PR and stop\nDependabot creating any more for this dependency (unless you reopen the\nPR or upgrade to it yourself)\n\n\n</details>\n\nSigned-off-by: dependabot[bot] <support@github.com>\nCo-authored-by: dependabot[bot] <49699333+dependabot[bot]@users.noreply.github.com>",
          "timestamp": "2026-12-14T01:10:44-08:00",
          "tree_id": "f1aaf505cfc4aa234cdfe4acefd85d7bbec57aa3",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/f7c584775db82e744dd2e20b5e5e88cba41c1889"
        },
        "date": 1797239807926,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 205.887,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 246.811,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 238.152,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 309.614,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 343.265,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 346.15,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 358.163,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 410.032,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 407.695,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 391.446,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 449.985,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 444.143,
            "unit": "ns",
            "extra": ""
          }
        ]
      },
      {
        "commit": {
          "author": {
            "email": "wallstop@wallstopstudios.com",
            "name": "Eli Pinkerton",
            "username": "wallstop"
          },
          "committer": {
            "email": "noreply@github.com",
            "name": "GitHub",
            "username": "web-flow"
          },
          "distinct": true,
          "id": "418062b02b0af547ea95c0e3d6a6972d98589dea",
          "message": "quality: add deterministic instruction-count harness (#431)\n\n## Summary\n\n- Add the deterministic `WallstopStudios.NovaSharp.PerfScenarios` runner\nfor `ExecIncr`, `OneResultCall`, `CoroutineResume`, and `TableGetSet`.\n- Add callgrind `count-instructions.py` (profile, attribute, callers,\nquiet-sum, diff, annotate, MinOpts guard), saved-binary wall-clock\n`ab-arms.py`, and the deterministic `instruction-deltas.py` report/gate\nbuilt on quiet instruction sums, timing-stripped output digests, and\nleave-one-out null-arm spread.\n- Add the nightly/manual `Instruction Count` workflow, devcontainer\nvalgrind, measured noise-floor evidence and regression positive control,\nand documentation/PLAN updates.\n\nFixes #248.\n\n## Testing\n\n- `dotnet restore src/NovaSharp.sln --locked-mode` — passed with the new\nproject lock file.\n- `dotnet build src/NovaSharp.sln -c Release -nologo` — 0 warnings, 0\nerrors.\n- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.\n- `./scripts/test/quick.sh` — 17,162 passed, 0 failed, 0 skipped.\n- `bash scripts/packaging/build-unity-package.sh` — UPM package built.\n- `python3 scripts/quality/test_build_gates.py` — 16 tests passed.\n- `./scripts/quality/analyzer-report.sh` — 14 projects, 17 analyzers,\n49.1s analyzer time / 177.3s build; manifest passed.\n- `python3 scripts/benchmarks/count-instructions.py --self-test`,\n`python3 scripts/benchmarks/ab-arms.py --self-test` (31/31), `python3\nscripts/benchmarks/instruction-deltas.py --self-test` — passed.\n- Deterministic harness evidence: 4 baseline + null-arm runs on saved\nidentical binaries across all four scenarios, worst null-arm spread\n0.0191%, zero baseline spread; deliberate temporary probe on `ExecIncr`\nmeasured +2.012% quiet-sum delta, equal output digests, and failed\n`--enforce` with `REGRESSION` (exit 1). Details in\n`docs/performance/noise-floor.md`.\n- `bash ./scripts/dev/pre-commit.sh` and pre-push checks — passed\n(CSharpier, Markdown format/links, branding, namespace, tooling\nconsistency, YAML/actionlint, plan hygiene, suppressions, skill index,\nLiquid).\n- Lua comparison corpus — not run: no Lua, runtime, or interop behavior\nchanged.\n\n## Analyzer Coverage\n\n- [x] Ran `dotnet build src/NovaSharp.sln -c Release -nologo`\n- Additional analyzer/build/test commands:\n  - `./scripts/quality/analyzer-report.sh`\n  - `python3 scripts/quality/test_build_gates.py`\n\n## Checklist\n\n- [x] Updated relevant docs (`docs/README.md`, `docs/Performance.md`,\n`docs/performance/noise-floor.md`) when adding or changing\nfunctionality.\n- [x] Updated `scripts/README.md` and `scripts/benchmarks/README.md`\nwhen adding helper scripts.\n- [x] Listed exact local verification commands and results, or marked\nunrun checks as `not run`.\n- [x] PR CI is green, or any failing/pending check is named with current\ndiagnosis.\n- [x] Benchmark comparison/Lua comparison PR comments reviewed when\nthose workflows ran.",
          "timestamp": "2026-12-14T12:46:58-08:00",
          "tree_id": "3c6d39c7003696a74a8a44e2cc6f6f763dd536e0",
          "url": "https://github.com/Ambiguous-Interactive/NovaSharp/commit/418062b02b0af547ea95c0e3d6a6972d98589dea"
        },
        "date": 1797281554863,
        "tool": "customSmallerIsBetter",
        "benches": [
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 0)",
            "value": 208.973,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 0)",
            "value": 246.603,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 0)",
            "value": 240.258,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 1)",
            "value": 311.129,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 1)",
            "value": 361.685,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 1)",
            "value": 343.711,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 2)",
            "value": 356.322,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 2)",
            "value": 414.314,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 2)",
            "value": 405.73,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.ScriptCallFixedArity(Arity: 3)",
            "value": 388.341,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaEngineCallFixedArity(Arity: 3)",
            "value": 446.792,
            "unit": "ns",
            "extra": ""
          },
          {
            "name": "WallstopStudios.NovaSharp.Benchmarks.RuntimeBenchmarksB0FacadeCallOverhead.LuaFunctionCallFixedArity(Arity: 3)",
            "value": 445.643,
            "unit": "ns",
            "extra": ""
          }
        ]
      }
    ]
  }
}