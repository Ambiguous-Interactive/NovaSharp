-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local out = {}
local function rec(value)
    out[#out + 1] = tostring(value)
end

-- Arithmetic fast paths and metamethod slow-path fallbacks.
rec(1 + 2)
rec(1.5 + 2.5 == 4)
local arithmeticMeta = {
    __add = function(a, b)
        local av = type(a) == "table" and a.value or a
        local bv = type(b) == "table" and b.value or b
        return av + bv
    end,
}
local left = setmetatable({ value = 10 }, arithmeticMeta)
local right = setmetatable({ value = 7 }, arithmeticMeta)
rec(left + 5)
rec(5 + right)
rec(left + right)
rec(pcall(function()
    return {} + 1
end))

-- Table index fast path, metamethod fallback, and chained lookup.
local indexMeta = {
    __index = function(_, key)
        if key == "nested" then
            return { deep = 41 }
        end
        return nil
    end,
}
local tableValue = setmetatable({ present = 3, [5] = 9 }, indexMeta)
rec(tableValue.present)
rec(tableValue[5])
rec(tableValue.missing == nil)
rec(tableValue.nested.deep)

local target = setmetatable({}, {
    __newindex = function(tbl, key, value)
        rawset(tbl, "redirect_" .. key, value + 1)
    end,
    __index = function(tbl, key)
        return rawget(tbl, "redirect_" .. key)
    end,
})
target.existing = 1
target.existing = 2
rec(target.existing)
rec(rawget(target, "redirect_existing"))
target.fresh = 10
rec(rawget(target, "redirect_fresh"))
rec(target.fresh)
rec(rawget(target, "fresh"))

-- Table-valued __newindex and __index redirection.
local store = {}
local proxy = setmetatable({}, { __newindex = store, __index = store })
proxy.k = 12
rec(store.k)
rec(rawget(proxy, "k") == nil)

-- Numeric integral keys share the table array path.
local numbers = {}
numbers[1] = 5
numbers[2.0] = 6
rec(numbers[1] + numbers[2])

-- To-be-closed locals use the slow local-assignment path on Lua 5.4+.
if _VERSION == "Lua 5.4" or _VERSION == "Lua 5.5" then
    local loader = load
    local chunk = assert(loader([[
        local log = {}
        local mt = { __close = function(self) log[#log + 1] = self.tag end }
        do
            local first <close> = setmetatable({ tag = "first" }, mt)
            local second <close> = setmetatable({ tag = "second" }, mt)
        end
        local loopLog = {}
        local loopMeta = { __close = function(self) loopLog[#loopLog + 1] = self.tag end }
        for i = 1, 3 do
            local item <close> = setmetatable({ tag = tostring(i) }, loopMeta)
            local mirror = item.tag
        end
        return table.concat(log, ",") .. "|" .. table.concat(loopLog, ",")
    ]]))
    rec(chunk())
end

local summary = table.concat(out, "|")
print(summary)
return summary
