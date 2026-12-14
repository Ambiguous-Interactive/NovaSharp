# Adding New VM Opcodes Reference

## Steps to Add an Opcode

### 1. Update the `OpCode` enum

Location: `src/runtime/WallstopStudios.NovaSharp.Interpreter/Execution/VM/OpCode.cs`

```csharp
public enum OpCode
{
    // ... existing opcodes ...
    
    /// <summary>
    /// Description of what the new opcode does.
    /// Stack: [operand1, operand2] → [result]
    /// </summary>
    NewOpCode = NextAvailableValue,
}
```

**Requirements**:

- Explicit integer value
- XML doc comment describing stack effect
- Follow existing naming conventions

### 2. Implement in the dispatch loop

Location: `src/runtime/WallstopStudios.NovaSharp.Interpreter/Execution/VM/Processor/ProcessorInstructionLoop.cs`

Add the case to both `RunPlainDispatchLoop` and `RunInstrumentedDispatchLoop`. Keep the two switches semantically identical; normal execution exercises the plain loop, while sandbox and debugger tests exercise the instrumented one.

```csharp
case OpCode.NewOpCode:
{
    // Pop operands from stack
    LuaValue operand2 = m_ValueStack.Pop();
    LuaValue operand1 = m_ValueStack.Pop();
    
    // Perform operation
    LuaValue result = /* compute result */;
    
    // Push result
    m_ValueStack.Push(result);
    break;
}
```

### 3. Emit in AST node's `Compile()` method

Location: Relevant AST node in `src/runtime/WallstopStudios.NovaSharp.Interpreter/Tree/`

```csharp
public override void Compile(ByteCode bc, FunctionBuilder fb)
{
    // Compile operands (pushes to stack)
    m_Operand1.Compile(bc, fb);
    m_Operand2.Compile(bc, fb);
    
    // Emit the opcode
    bc.Emit_NewOpCode();
}
```

You may need to add an emit helper in `ByteCode.cs`:

```csharp
public void Emit_NewOpCode()
{
    Emit(OpCode.NewOpCode);
}
```

### 4. Test execution

Create TUnit tests:

```csharp
[Test]
[AllLuaVersions]
public async Task NewOpcodeWorksCorrectly(LuaCompatibilityVersion version)
{
    Script script = CreateScript(version);
    LuaValue result = script.DoString("return <lua code that triggers opcode>");
    await Assert.That(result.AsNumber()).IsEqualTo(expectedValue).ConfigureAwait(false);
}
```

### 5. Test serialization (if applicable)

If the opcode appears in serialized bytecode, ensure it round-trips correctly:

```csharp
[Test]
[AllLuaVersions]
public async Task NewOpcodeSerializesCorrectly(LuaCompatibilityVersion version)
{
    Script script = CreateScript(version);
    LuaValue func = script.LoadString("return <code>");
    
    // Serialize
    using MemoryStream ms = new();
    script.Dump(func, ms);
    
    // Deserialize and execute
    ms.Position = 0;
    LuaValue loaded = script.LoadStream(ms);
    LuaValue result = script.Call(loaded);
    
    await Assert.That(result.AsNumber()).IsEqualTo(expectedValue).ConfigureAwait(false);
}
```

______________________________________________________________________

## Fusing, Replacing, or Eliding Instructions

- Carry over every input guard of a handler you replace, or prove its inputs are
  normalized. A value-stack operand can still hold a raw multi-value `Tuple` (for
  example a numeric-for control written as `f()`); the old `Incr` threw on it, and
  the fused `ForLoop` would have iterated wrong values until `ForPrep` stored the
  adjusted scalars. Probe a multi-value call in every operand position against
  reference Lua.
- Keep scope work observable: `ValueSlot.IsActive` drives `debug.getlocal`,
  dynamic-expression lookup, and the debugger's locals, and clearing a slot is what
  gives each iteration fresh captured upvalue cells.
- Take jump targets and label addresses with `GetJumpPointForNextInstruction()`
  before emitting an instruction that may be elided; never point at an emitted
  instruction that might not exist.
- Retire a removed opcode's value (`ReservedNN` in `OpCodeStrings`) and bump
  `DumpChunkVersion` so stale chunks are rejected instead of misexecuted.
- Instruction counts are host-visible (sandbox `MaxInstructions`, coroutine
  `AutoYieldCounter`); document changed costs on `SandboxOptions.MaxInstructions`.

## Key Files

| File                                                 | Purpose                     |
| ---------------------------------------------------- | --------------------------- |
| `Execution/VM/OpCode.cs`                             | Opcode enum definition      |
| `Execution/VM/Processor/ProcessorInstructionLoop.cs` | Main dispatch loops         |
| `Execution/VM/Processor.cs`                          | Processor state and helpers |
| `Execution/VM/ByteCode.cs`                           | Bytecode emission helpers   |
| `Tree/Expressions/*.cs`                              | AST expression nodes        |
| `Tree/Statements/*.cs`                               | AST statement nodes         |

______________________________________________________________________

## Architecture Context

```
Lua Source → Lexer → Parser → AST → Compiler → Bytecode → VM → Execution
                                        ↑              ↑
                                    Emit opcode    Execute opcode
```

- **Compiler**: AST nodes call `ByteCode.Emit_*()` methods
- **VM**: `Processor.Processing_Loop()` executes opcodes
- **Stack**: Operations pop operands and push results

______________________________________________________________________

## Debugging Tips

See [codebase-navigation](../../codebase-navigation/SKILL.md) for detailed debugging techniques.

- Add logging in `Processing_Loop()` to trace execution
- Use `ByteCode.Dump()` to inspect generated bytecode
- Compare generated bytecode with reference Lua using `luac -l`
