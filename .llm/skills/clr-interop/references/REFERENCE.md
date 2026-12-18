# CLR Interop (C# ↔ Lua Bridge) Reference

## Calling Lua from C\#

### Execute code

```csharp
using LuaEngine engine = LuaEngine.Create();
LuaValue result = engine.Run("return 1 + 2");
int value = checked((int)result.AsNumber());  // 3
```

### Call Lua functions

```csharp
using LuaEngine engine = LuaEngine.Create();
engine.Run(@"
    function greet(name)
        return 'Hello, ' .. name
    end
");

LuaFunction greetFunc = engine.Globals.Get("greet").AsFunction();
LuaValue result = engine.Call(greetFunc, LuaValue.FromString("World"));
string message = result.AsString();  // "Hello, World"
```

### Pass callbacks

```csharp
using LuaEngine engine = LuaEngine.Create();
engine.Globals.Set(
    "log",
    engine.CreateCallback(
        (_, args) =>
        {
            Console.WriteLine(args[0].AsString());
            return LuaValue.Nil;
        }
    )
);
engine.Run("log('Hello from Lua!')");
```

______________________________________________________________________

## Working with Tables

### Create table in C\#

```csharp
using LuaEngine engine = LuaEngine.Create();
LuaTable table = engine.CreateTable();
table.Set("name", LuaValue.FromString("Item"));
table.Set("value", LuaValue.FromInteger(42));
table.Set(1, LuaValue.FromString("first"));
table.Set(2, LuaValue.FromString("second"));

engine.Globals.Set("myTable", table.ToValue());
```

### Read table from Lua

```csharp
using LuaEngine engine = LuaEngine.Create();
engine.Run("result = { a = 1, b = 2, 'x', 'y' }");
LuaTable result = engine.Globals.Get("result").AsTable();

int a = (int)result.Get("a").AsNumber();  // 1
string first = result.Get(1).AsString();   // "x"
```

______________________________________________________________________

## LuaValue Conversions

### C# to LuaValue

```csharp
using LuaEngine engine = LuaEngine.Create();
LuaCallback myFunc = static (context, args) => LuaValue.Nil;

LuaValue number = LuaValue.FromNumber(42);
LuaValue integer = LuaValue.FromInteger(42);
LuaValue text = LuaValue.FromString("hello");
LuaValue boolean = LuaValue.FromBoolean(true);
LuaValue table = engine.CreateTable().ToValue();
LuaValue callback = engine.CreateCallback(myFunc);
LuaValue nil = LuaValue.Nil;
```

### LuaValue to C\#

```csharp
double num = luaValue.AsNumber();
long integer = luaValue.AsInteger();
string str = luaValue.AsString();
bool b = luaValue.AsBoolean();
LuaTable t = luaValue.AsTable();
LuaFunction f = luaValue.AsFunction();

// Safe conversion
if (luaValue.IsNumber)
{
    double n = luaValue.AsNumber();
}
```

______________________________________________________________________

## Best Practices

### 1. Use generated [LuaObject] bindings

Bind host types with the `[LuaObject]` source generator instead of runtime
reflection registration. The generated dispatch is reflection-free and works
on IL2CPP/AOT.

### 2. Prefer methods over properties for complex operations

```csharp
// Good: Method for expensive operation
public List<Item> GetInventory() { ... }

// Avoid: Property that does heavy work
public List<Item> Inventory => /* expensive */ 
```

### 3. Handle errors gracefully

```csharp
try
{
    engine.Run(luaCode);
}
catch (LuaException ex)
{
    Console.WriteLine($"Lua error: {ex.Message}");
}
```

______________________________________________________________________

## Testing Interop

```csharp
[Test]
[AllLuaVersions]
public async Task InteropTest(LuaCompatibilityVersion version)
{
    Script script = CreateScript(version);
    script.Globals["echo"] = LuaValue.NewCallback(
        (_, args) => args[0]
    );

    LuaValue result = script.DoString("return echo(42)");
    await Assert.That(result.Number).IsEqualTo(42d).ConfigureAwait(false);
}
```

______________________________________________________________________

## Key Files

| File                          | Purpose                       |
| ----------------------------- | ----------------------------- |
| `Api/LuaInteropAttributes.cs` | `[LuaObject]` binding surface |
| `Api/LuaObjectType.cs`        | Generated binding base type   |
| `Interop/Converters/`         | Runtime type conversion       |
| `Api/LuaValue.cs`             | Universal value type          |
| `DataTypes/Table.cs`          | Lua table                     |
