namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Execution
{
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    internal sealed class HotPathAllocationBehaviorTUnitTests
    {
        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task HotPathAllocationSuppressionsPreserveLuaSemantics(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version);

            LuaValue result = script.DoString(
                @"
local function multi()
    return 1, 2, 3
end

local function passthrough(...)
    return ...
end

local a, b, c = multi()
assert(a == 1 and b == 2 and c == 3)

local x, y, z, w = passthrough(4, 5, multi())
assert(x == 4 and y == 5 and z == 1 and w == 2)

local callable = setmetatable({}, {
    __call = function(self, value)
        return value + 1
    end,
})
assert(callable(41) == 42)

local co = coroutine.create(function(value)
    local first, second = coroutine.yield(value + 1)
    return first, second
end)
local ok, yielded = coroutine.resume(co, 1)
assert(ok and yielded == 2)
local ok2, first, second = coroutine.resume(co, ""a"", ""b"")
assert(ok2 and first == ""a"" and second == ""b"")
assert(coroutine.status(co) == ""dead"")

local ok3, err = pcall(function()
    error(""boom"", 0)
end)
assert(not ok3 and err == ""boom"")

local ok4, handled = xpcall(function()
    error(""boom"", 0)
end, function(message)
    return ""handled: "" .. tostring(message)
end)
assert(not ok4)
assert(handled == ""handled: boom"")

print(""PASS"")
return ""PASS""
"
            );

            await Assert.That(result.String).IsEqualTo("PASS").ConfigureAwait(false);
        }
    }
}
