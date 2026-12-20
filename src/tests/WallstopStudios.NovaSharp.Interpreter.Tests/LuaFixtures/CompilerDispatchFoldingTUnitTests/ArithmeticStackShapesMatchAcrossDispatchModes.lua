-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local out = {}
local function rec(value)
    out[#out + 1] = tostring(value)
end

rec(1 + 2)
rec(5 - 8)
rec(6 * 7)
rec(7 / 2 == 3.5)
rec(7 % 3)
rec(2 ^ 3 == 8)
rec(-5)
rec(-(-7))
rec(-2.5)
rec(1.5 + 2.5 == 4)
rec(1.5 - 0.5 == 1)
rec(2.5 * 2 == 5)
rec(1.5 % 1 == 0.5)
rec("6" + 1 == 7)
rec("6" - 1 == 5)
rec("3" * 2 == 6)
rec("8" / 2 == 4)
rec("7" % 3 == 1)
rec("2" ^ 3 == 8)
rec(-"5" == -5)

local moduloByZeroOk = false
if math.type then
    moduloByZeroOk = pcall(function()
        return 1 % 0
    end)
end
rec(moduloByZeroOk)
rec(10 + 20)

local function pair()
    return 4, 9
end
rec(pair() + 6)
rec(pair() * 2)
rec(pair() - 1)
rec(pair() / 2 == 2)
rec(pair() % 3)

local a, b = 1 + 2, 3 * 4
rec(a .. ":" .. b)

local metaCalls = {}
local arithmeticMeta = {
    __add = function()
        metaCalls[#metaCalls + 1] = "add"
        return "add"
    end,
    __sub = function()
        metaCalls[#metaCalls + 1] = "sub"
        return "sub"
    end,
    __mul = function()
        metaCalls[#metaCalls + 1] = "mul"
        return "mul"
    end,
    __div = function()
        metaCalls[#metaCalls + 1] = "div"
        return "div"
    end,
    __mod = function()
        metaCalls[#metaCalls + 1] = "mod"
        return "mod"
    end,
    __pow = function()
        metaCalls[#metaCalls + 1] = "pow"
        return "pow"
    end,
    __unm = function()
        metaCalls[#metaCalls + 1] = "unm"
        return "unm"
    end,
}
local operand = setmetatable({}, arithmeticMeta)
rec(operand + 1)
rec(operand - 1)
rec(operand * 1)
rec(operand / 1)
rec(operand % 1)
rec(operand ^ 1)
rec(-operand)
rec(table.concat(metaCalls, ","))

local addFailed = pcall(function()
    return {} + 1
end)
rec(addFailed)
rec(1 + 1)

local sum = 0
for index = 1, 10 do
    sum = sum + (index * 2 - 1)
end
rec(sum)

local repeated = 0
for _ = 1, 5 do
    repeated = repeated + (pair() - 1)
end
rec(repeated)

local summary = table.concat(out, "|")
print(summary)
return summary
