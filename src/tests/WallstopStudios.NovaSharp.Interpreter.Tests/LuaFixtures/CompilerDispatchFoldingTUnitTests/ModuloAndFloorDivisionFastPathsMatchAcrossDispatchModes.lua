-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local function near(a, b)
    return a == b or (a ~= a and b ~= b)
end

-- Float, mixed, integer, string, and metamethod modulo paths.
assert(near(17.5 % 4, 1.5))
assert(near(17.5 % -4, -2.5))
assert(near(-17.5 % 4, 2.5))
assert(near(-17 % 4, 3))
assert(near(-17 % -4, -1))
assert(near(17 % -4, -3))
assert(near(5.5 % 2.5, 0.5))
assert(near((-5.5) % 2.5, 2.0))
assert(near(5.5 % (-2.5), -2.0))
assert(near(0.0 % 3.0, 0.0))
assert(near((-0.0) % 3.0, 0.0))
assert((5.0 % 0.0) ~= (5.0 % 0.0))

local left = 17.5
local right = 4
assert(near(left % right, 1.5))
assert(near(left % 2.5, 0.0))
local intLeft = 19
local floatRight = 5.0
assert(near(intLeft % floatRight, 4.0))
assert(near(intLeft % 5, 4))
local literalFloatLeft = 17.5
assert(near(literalFloatLeft % 4, 1.5))
assert(near(literalFloatLeft % -4, -2.5))
assert(near(literalFloatLeft % 4.0, 1.5))
local literalIntLeft = 19
assert(near(literalIntLeft % 5, 4))
assert(near(literalIntLeft % 5.0, 4.0))

if math.type then
    assert(math.type(19 % 5) == "integer")
    assert(math.type(19 % 5.0) == "float")
    assert(math.type(19.0 % 5) == "float")
    assert(math.type(19.5 % 5) == "float")
    assert(near(5.0 % (1 / 0), 5.0))
    assert(near(5.0 % (-1 / 0), -1 / 0))
    local ok, err = pcall(function()
        return 19 % 0
    end)
    assert(not ok and err:find("n%0", 1, true))
    local okLiteral, literalErr = pcall(function()
        local value = 19
        return value % 0
    end)
    assert(not okLiteral and literalErr:find("n%0", 1, true))
end

assert(near("17" % 5, 2.0))
assert(near("17.5" % "5", 2.5))

local metaCalls = 0
local meta = {
    __mod = function(a, b)
        metaCalls = metaCalls + 1
        return a.value % b
    end,
}
local object = setmetatable({ value = 17 }, meta)
assert(near(object % 5, 2))
assert(metaCalls == 1)
local rightObject = setmetatable({ value = 5 }, {
    __mod = function(a, b)
        metaCalls = metaCalls + 1
        return a % b.value
    end,
})
assert(near(17 % rightObject, 2))
assert(metaCalls == 2)

-- Lua 5.3+ floor division fast paths and fallbacks.
if math.type then
    local floorChunk = assert((load or loadstring)([[
        local function near(a, b)
            return a == b or (a ~= a and b ~= b)
        end
        assert(near(17.5 // 4, 4.0))
        assert(near(17.5 // 4.0, 4.0))
        assert(near(-17.5 // 4, -5.0))
        assert(near(17.5 // -4, -5.0))
        assert(near(-17.5 // -4, 4.0))
        assert(near(17 // 4, 4))
        assert(near(-17 // 4, -5))
        assert(near(17 // -4, -5))
        assert(near(-17 // -4, 4))
        assert(near(17.0 // 4, 4.0))
        assert(near(17 // 4.0, 4.0))
        assert(near(5.0 // 0.0, 1 / 0))
        assert(near(-5.0 // 0.0, -1 / 0))
        local nan = 0.0 // 0.0
        assert(nan ~= nan)
        assert(math.type(17 // 4) == "integer")
        assert(math.type(17 // 4.0) == "float")
        assert(math.type(17.0 // 4) == "float")
        local literalFloatLeft = 17.5
        local literalIntLeft = 17
        assert(near(literalFloatLeft // 4, 4.0))
        assert(near(literalFloatLeft // -4, -5.0))
        assert(near(literalFloatLeft // 4.0, 4.0))
        assert(near(literalIntLeft // 5, 3))
        assert(near(literalIntLeft // 5.0, 3.0))
        assert(math.type(literalIntLeft // 5) == "integer")
        assert(math.type(literalFloatLeft // 4) == "float")
        assert(math.type(literalIntLeft // 5.0) == "float")
        assert(near("17" // 5, 3))
        local ok, err = pcall(function()
            return 17 // 0
        end)
        assert(not ok and err:find("divide by zero", 1, true))
        local okLiteral, literalErr = pcall(function()
            local value = 17
            return value // 0
        end)
        assert(not okLiteral and literalErr:find("divide by zero", 1, true))
        local metaCalls = 0
        local object = setmetatable({ value = 17 }, {
            __idiv = function(a, b)
                metaCalls = metaCalls + 1
                return math.floor(a.value / b)
            end,
        })
        assert(object // 5 == 3)
        local rightObject = setmetatable({ value = 5 }, {
            __idiv = function(a, b)
                metaCalls = metaCalls + 1
                return math.floor(a / b.value)
            end,
        })
        assert(17 // rightObject == 3)
        assert(metaCalls == 2)
        return "ok"
    ]]))()
    assert(floorChunk == "ok")
end

print("ok")
return "ok"
