-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/InstructionStorageTUnitTests.cs
-- @test: InstructionStorageTUnitTests.LiteralAndIndexOperandsSurviveCompilation
local t = { 10, 20, name = "nova", [3] = 30 }
local out = {}

out[#out + 1] = t[1] + t[2] + t[3]
out[#out + 1] = t.name
out[#out + 1] = t["name"]

t.dynamic = 4
out[#out + 1] = t.dynamic

local function join(a, b, c)
    return a .. b .. c
end

out[#out + 1] = join("a", "b", "c")

local sum = 0
for i = 1, 4 do
    sum = sum + i
end
for _, value in ipairs({ 5, 6, 7 }) do
    sum = sum + value
end
out[#out + 1] = sum

out[#out + 1] = tostring(nil) .. ":" .. tostring(true) .. ":" .. tostring(1.5)

local wide = {}
for i = 1, 40 do
    wide[i] = i * 2
end

local wideTotal = 0
for i = 1, 40 do
    wideTotal = wideTotal + wide[i]
end
out[#out + 1] = wideTotal

local result = table.concat(out, "|")
print(result)
return result
