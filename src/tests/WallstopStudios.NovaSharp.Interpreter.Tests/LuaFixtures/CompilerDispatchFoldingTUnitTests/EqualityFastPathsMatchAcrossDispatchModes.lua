-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local out = {}
local function rec(value)
    out[#out + 1] = tostring(value)
end

rec(1 == 1)
rec(1 == 2)
rec("a" == "a")
rec(true == true)
rec(nil == nil)
rec(nil == false)
rec(1 == "1")

local first = {}
local second = {}
rec(first == first)
rec(first == second)
local function fn()
    return 1
end
rec(fn == fn)
rec(fn == first)

local function pair()
    return 3, "x"
end
rec(pair() == 3)
rec(pair() == 4)
rec(pair() == "3")
local function none() end
rec(none() == nil)

rec(first == nil)
rec(nil == first)

local eqCalls = 0
local meta = {
    __eq = function(left, right)
        eqCalls = eqCalls + 1
        return left.value == right.value
    end,
}
local left = setmetatable({ value = 1 }, meta)
local right = setmetatable({ value = 1 }, meta)
local different = setmetatable({ value = 2 }, meta)
rec(left == right)
rec(left == different)
rec(eqCalls)

local identityEqCalls = 0
local identityTarget = setmetatable({}, {
    __eq = function()
        identityEqCalls = identityEqCalls + 1
        return false
    end,
})
local function identityPair()
    return identityTarget, 0
end
rec(identityPair() == identityTarget)
rec(identityEqCalls)

local total = 0
for index = 1, 10 do
    local temporary = {}
    if temporary == nil then
        total = total + 100
    end
    if temporary ~= nil then
        total = total + 1
    end
    total = total + index
end
rec(total)

local summary = table.concat(out, "|")
print(summary)
return summary
