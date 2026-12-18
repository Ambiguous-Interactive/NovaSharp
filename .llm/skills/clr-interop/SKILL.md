---
name: clr-interop
description: "Implement and verify NovaSharp C# and Lua interoperability through source-generated [LuaObject] bindings, LuaEngine callbacks, LuaValue conversions, and calls. Use when exposing C# to Lua or calling Lua from C#."
metadata:
  category: lua
  priority: reference
  related: lua-fixture-creation, tunit-test-writing
---
# Skill: CLR Interop (C# ↔ Lua Bridge)

**Related Skills**: [lua-fixture-creation](../lua-fixture-creation/SKILL.md) (creating `@novasharp-only` fixtures for interop tests), [tunit-test-writing](../tunit-test-writing/SKILL.md) (isolation attributes)

______________________________________________________________________

## Overview

NovaSharp binds C# types to Lua through the `[LuaObject]` source generator.
Runtime reflection descriptors, `UserData.RegisterType`, custom converter
registries, and registration policies were removed in
[#339](https://github.com/Ambiguous-Interactive/NovaSharp/issues/339).
Host code uses the `NovaSharp` facade (`LuaEngine`, `LuaValue`, `LuaTable`,
`LuaFunction`, `LuaCoroutine`, `LuaCallback`).

**Key namespaces**: `NovaSharp` for the public API. The
`WallstopStudios.NovaSharp.Interpreter.*` namespaces are internal runtime
implementation reached by repository tooling and tests through
`InternalsVisibleTo`.

______________________________________________________________________

## Binding C# types

### Generated bindings

Mark a partial type with `[LuaObject]` and its members with `[LuaMember]` or
`[LuaMetamethod]`. The generator emits direct, reflection-free dispatch and
implements `ILuaObject` explicitly.

```csharp
using LuaEngine lua = LuaEngine.Create();
lua.Globals.Set("player", lua.CreateObject(new Player { Health = 100 }));
lua.Run("return player:damage(25)");

[LuaObject("player")]
internal sealed partial class Player
{
    [LuaMember("health")]
    public int Health { get; set; }

    [LuaMember("damage")]
    public int Damage(int amount) => Health -= amount;
}
```

### Callbacks

Register host callbacks with the facade:

```csharp
lua.Globals.Set(
    "log",
    lua.CreateCallback((context, args) => LuaValue.FromString(args[0].String))
);

LuaValue value = lua.Run("return log('hello')");
```

Runtime-owned userdata (file handles, debug upvalue identifiers, dynamic
expressions, JSON null, enumerable wrappers) is created by the runtime itself.
Host code cannot register new reflection descriptors.

______________________________________________________________________

## Controlling visibility

Use generator attributes:

| Attribute         | Purpose                           |
| ----------------- | --------------------------------- |
| `[LuaObject]`     | Bind a partial type               |
| `[LuaMember]`     | Bind a method, property, or field |
| `[LuaMetamethod]` | Bind a Lua metamethod             |
| `[LuaIgnore]`     | Exclude a member from binding     |

See [Host API](../../../docs/HostApi.md) for the bindable-shape rules.

______________________________________________________________________

## Additional guidance

Read [the detailed reference](references/REFERENCE.md) for calling Lua from C#,
working with tables, `LuaValue` conversions, and best practices.
