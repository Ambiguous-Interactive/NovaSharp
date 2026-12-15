-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ByteCodeTUnitTests.cs:917
-- @test: ByteCodeTUnitTests.SegmentedInstructionStoragePreservesDynamicChunks
local results = {}
for i = 1, 6 do
    local source = "local a, b = ...; return a * 10 + b"
    local loader = _VERSION == "Lua 5.1" and loadstring or load
    results[#results + 1] = assert(loader(source))(i, i + 1)
end

local function total(values)
    local sum = 0
    for index = 1, #values do
        sum = sum + values[index]
    end
    return sum
end

local function downto(n)
    if n == 0 then
        return 0
    end
    return n + downto(n - 1)
end

local dynamic = 0
for i = 1, 4 do
    local loader = _VERSION == "Lua 5.1" and loadstring or load
    local factory = assert(loader("return function(value) return value * 2 end"))
    dynamic = dynamic + factory()(i)
end

local answer = total(results) + downto(5) + dynamic
print(answer)
return answer
