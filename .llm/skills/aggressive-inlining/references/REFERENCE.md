# Aggressive Inlining Reference

## 🔴 Key Patterns

**Inline fast path, outline slow path**: Keep fast path tiny and inlinable. Move complex/error handling to `[NoInlining]` methods.

```csharp
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public void ValidateIndex(int index)
{
    if ((uint)index >= (uint)_count)
        ThrowIndexOutOfRange(index);  // Cold path, not inlined
}

[MethodImpl(MethodImplOptions.NoInlining)]
private static void ThrowIndexOutOfRange(int index) => throw new IndexOutOfRangeException();
```

______________________________________________________________________

## 🔴 Related Attributes

| Attribute                | Use                                            |
| ------------------------ | ---------------------------------------------- |
| `AggressiveInlining`     | Hint to inline method                          |
| `NoInlining`             | Force separate method (error paths, profiling) |
| `AggressiveOptimization` | .NET 5+ only, not in Unity                     |

______________________________________________________________________

## 🔴 Common Mistakes

- **Out-of-line slow helper inflates inlined frames** — A cold `[NoInlining]` helper called from an `AggressiveInlining` wrapper contributes its call-site locals to every inlined copy. If it takes a large struct by value (for example `T item`), the JIT can reserve or spill space for it even when the branch is never taken: in session 310, `FastStack<LuaValue>.Push` calling `NoInlining PushSlow(LuaValue)` grew `RunPlainDispatchLoop` x64 frames from 584 to 664 bytes and synchronous re-entry cost by 128 B/level. Keeping the growth branch in the wrapper or making the helper parameterless/void restored the frames while retaining the hot check. Verify caller frame sizes with `DOTNET_JitDisasm` and `StackProbe` on Unity re-entry paths.
- **Forcing inline on large helpers inflates JIT compile work** — In session 311, `AggressiveInlining` on `TableStorage.FindStringHashed` (192-byte loop) and the span `CallbackArgumentsView` constructor (278 bytes) lowered the runtime JIT self counts but raised `libclrjit` native instructions ~4% across all four scenarios and failed the instruction-count native gate. Remove large forced-inlines while keeping the small fast-path logic; check both the quiet JIT sum and the native gate.
- **Over-inlining large methods** — Causes code bloat, makes things SLOWER
- **Inlining virtual methods** — Has no effect
- **Inlining methods with try/catch** — Won't actually inline
- **Not measuring** — JIT often makes good decisions; attribute can make things worse

______________________________________________________________________

## Checklist for Inlining

Before adding `AggressiveInlining`:

- [ ] Method is **small** (\<32 IL bytes ideally)
- [ ] Method is on a **hot path** (called frequently)
- [ ] Method has **no exception handling**
- [ ] Method is **not virtual**
- [ ] Method has **few locals** (doesn't need many registers)
- [ ] You have **measured** the impact (before/after benchmark)
- [ ] IL2CPP compatibility verified if targeting Unity

When in doubt, **don't add the attribute**. The JIT usually makes good decisions.

______________________________________________________________________

## Quick Reference

| Method Size | Hot Path? | Add AggressiveInlining?    |
| ----------- | --------- | -------------------------- |
| \<16 bytes  | Yes       | ✅ Definitely              |
| 16-32 bytes | Yes       | ✅ Probably                |
| 32-64 bytes | Yes       | ⚠️ Measure first           |
| >64 bytes   | Yes       | ❌ No (outline cold parts) |
| Any size    | No        | ❌ No                      |

______________________________________________________________________

## Resources

- [high-performance-csharp](../../high-performance-csharp/SKILL.md) — General performance patterns
- [unity-gc-patterns](../../unity-gc-patterns/SKILL.md) — Unity-specific patterns
