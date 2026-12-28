-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local hasMathType = math.type ~= nil
local function expectFloat(value, name)
    if hasMathType then
        assert(math.type(value) == "float", name)
    else
        assert(type(value) == "number", name)
    end
end

expectFloat(math.sin(0), "sin0")
expectFloat(math.cos(0), "cos0")
assert(math.sin(0) == 0)
assert(math.cos(0) == 1)

local angle = 0.75
assert(math.sin(angle) == math.sin(angle))
assert(math.cos(angle) == math.cos(angle))
assert(math.sin(1) == math.sin(1.0))
assert(math.cos(1) == math.cos(1.0))
assert(math.sin("0.5") == math.sin(0.5))
assert(math.cos("0.5") == math.cos(0.5))
assert(math.sin(0, "ignored") == 0)
assert(math.cos(0, 1, 2) == 1)

local okMissing, errMissing = pcall(math.sin)
assert(
    not okMissing
        and tostring(errMissing):find("bad argument", 1, true) ~= nil
        and tostring(errMissing):find("number expected", 1, true) ~= nil
)
local okBad, errBad = pcall(math.sin, "not-a-number")
assert(not okBad and tostring(errBad):find("number expected", 1, true) ~= nil)
assert(not pcall(math.cos, nil))
local okColon, errColon = pcall(function()
    return math:sin(0)
end)
assert(not okColon and tostring(errColon):find("number expected", 1, true) ~= nil)

local sin = math.sin
local cos = math.cos
local function tailSin(value)
    return math.sin(value)
end
assert(tailSin(angle) == sin(angle))
for i = 1, 10 do
    assert(math.sin(i) == sin(i))
    assert(cos(i) == math.cos(i))
end

local originalSin = math.sin
local originalCos = math.cos
math.sin = function(value)
    return value + 100
end
math.cos = function(value)
    return value + 200
end
assert(math.sin(1) == 101)
assert(math.cos(1) == 201)
assert(sin(1) == originalSin(1))
math.sin = originalSin
math.cos = originalCos
assert(math.sin(1) == originalSin(1))
assert(math.cos(1) == originalCos(1))

print("ok")
return "ok"
