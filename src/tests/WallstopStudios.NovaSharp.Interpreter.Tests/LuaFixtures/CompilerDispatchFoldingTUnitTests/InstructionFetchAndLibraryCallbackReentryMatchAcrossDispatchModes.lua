-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local load_chunk = loadstring or load

local function makeSumFunction(statement_count, offset)
    local lines = { "return function(values)", "local total = 0" }
    for i = 1, statement_count do
        lines[#lines + 1] = "total = total + (values[" .. i .. "] or 0) + " .. offset
    end
    lines[#lines + 1] = "return total"
    lines[#lines + 1] = "end"
    return assert(load_chunk(table.concat(lines, "\n")))()
end

local values = {}
for i = 1, 48 do
    values[i] = i
end

-- Load and run one chunk, then load another chunk so the executed flat prefix
-- stays immutable and the new tail must be refreshed on the next execution.
local first = makeSumFunction(48, 1)
local sum1 = first(values)
local second = makeSumFunction(48, 3)
local sum2 = second(values)
local sum3 = first(values)

-- Library callbacks exercise the Lua-function fast path while re-entering the VM.
local replaced = string.gsub("a1 b2 c3", "(%a)(%d)", function(letter, digit)
    return digit .. letter
end)

local formatted = setmetatable({ value = 17 }, {
    __tostring = function(self)
        return "v=" .. tostring(self.value)
    end,
})
local text = _VERSION == "Lua 5.1" and tostring(formatted) or string.format("%s", formatted)

-- A callable table and a callback chain keep both direct and library call paths active.
local multiply = setmetatable({}, {
    __call = function(_, left, right)
        return left * right
    end,
})
local callbackTotal = 0
string.gsub("1 2 3", "%d+", function(value)
    callbackTotal = callbackTotal + multiply(tonumber(value), 2)
end)

local results = { sum1, sum2, sum3, replaced, text, callbackTotal }
local summary = table.concat(results, "|")
print(summary)
return summary
