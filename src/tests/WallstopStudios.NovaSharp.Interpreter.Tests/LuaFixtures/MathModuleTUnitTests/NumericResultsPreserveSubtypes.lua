-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local hasTypes = math.type ~= nil
local function kind(value)
    if hasTypes then
        return math.type(value)
    end
    return type(value)
end
local function expectFloat(name, value)
    local expected = hasTypes and "float" or "number"
    assert(kind(value) == expected, name .. ": expected " .. expected .. ", got " .. kind(value))
end
local function expectInteger(name, value)
    local expected = hasTypes and "integer" or "number"
    assert(kind(value) == expected, name .. ": expected " .. expected .. ", got " .. kind(value))
end

expectFloat("sin0", math.sin(0))
expectFloat("cos0", math.cos(0))
expectFloat("tan0", math.tan(0))
expectFloat("asin0", math.asin(0))
expectFloat("acos1", math.acos(1))
expectFloat("atan0", math.atan(0))
expectFloat("exp0", math.exp(0))
expectFloat("log1", math.log(1))
expectFloat("sqrt4", math.sqrt(4))
expectFloat("absFloat", math.abs(-2.0))
expectInteger("absInteger", math.abs(-2))
expectFloat("fmodFloat", math.fmod(4.0, 2.0))
expectFloat("fmodFraction", math.fmod(5.5, 2.0))
expectInteger("fmodInteger", math.fmod(4, 2))
expectFloat("fmodNumericString", math.fmod(4, "2"))
expectInteger("floor", math.floor(3.5))
expectInteger("ceil", math.ceil(3.5))
expectInteger("maxInteger", math.max(2, 3))
expectFloat("maxFloat", math.max(2.0, 3.0))
expectInteger("minInteger", math.min(2, 3))
expectFloat("minFloat", math.min(2.0, 3.0))
expectFloat("random", math.random())
expectInteger("randomInteger", math.random(5))

local integerPart, fractionalPart = math.modf(3.5)
expectInteger("modfInteger", integerPart)
expectFloat("modfFraction", fractionalPart)

if math.log10 then
    expectFloat("log10", math.log10(100))
end
if math.pow then
    expectFloat("pow", math.pow(2, 3))
end
if math.sinh then
    expectFloat("sinh0", math.sinh(0))
end

local seedX, seedY = math.randomseed(12345)
if seedX ~= nil and hasTypes then
    assert(math.type(seedX) == "integer", "randomseed x subtype")
    assert(math.type(seedY) == "integer", "randomseed y subtype")
end

print("ok")
return "ok"
