-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local log = {}
local function push(value)
    log[#log + 1] = tostring(value)
end

-- Named literal reads that miss the hash cache take the outlined lookup helper,
-- then the generic slow path when the key is still nil.
local data = { present = 11, nilfield = nil }
push(data.present)
push(data.missing)
push(data["missing"])
push(data.nilfield)
push(data["nilfield"])
data.missing = 7
push(data.missing)
push(data["missing"])

local indexLog = {}
local fallback = setmetatable({}, {
    __index = function(_, key)
        indexLog[#indexLog + 1] = "get:" .. tostring(key)
        return "value:" .. tostring(key)
    end,
    __newindex = function(_, key, value)
        indexLog[#indexLog + 1] = "set:" .. tostring(key) .. "=" .. tostring(value)
        rawset(_, key, value)
    end,
})
push(fallback.alpha)
push(fallback["beta"])
push(fallback.gamma)
fallback.delta = 4
push(fallback.delta)
push(table.concat(indexLog, ","))

-- CLR metamethod functions route through the generic CLR call path.
local raw = setmetatable({ present = 12 }, { __index = rawget })
push(raw.present)
push(raw.missing)
local clrCall = setmetatable({}, { __call = tostring })
push(type(clrCall()))
local clrAdd = setmetatable({}, { __add = tostring })
push(type(clrAdd + 1))
local typedString = setmetatable({}, { __tostring = type })
push(tostring(typedString))
local callableString = setmetatable({}, {
    __call = tostring,
    __tostring = function()
        return "called-string"
    end,
})
push(callableString())

-- Lua __call and binary metamethods route through the generic Lua call path.
local luaCall = setmetatable({}, {
    __call = function(_, value)
        return value * 2
    end,
})
push(luaCall(21))
local luaAdd = setmetatable({}, {
    __add = function()
        return 15
    end,
})
push(luaAdd + 1)

-- Tail calls to Lua and CLR call targets.
local function tailCount(n, total)
    if n <= 0 then
        return total
    end
    return tailCount(n - 1, total + n)
end
push(tailCount(10, 0))
local function tailClr(text)
    return string.len(text)
end
push(tailClr("abcd"))

-- Callable tables, protected calls, and error-handler continuation composition.
local callable = setmetatable({}, {
    __call = function(_, a, b)
        return a + b
    end,
})
local ok, value = pcall(function()
    return callable(3, 4)
end)
push(ok)
push(value)
local failed, err = pcall(function()
    return ({})(1)
end)
push(failed)
push(type(err))

local handlerLog = {}
local protected = pcall(function()
    local meta = setmetatable({}, {
        __call = function(_, x)
            handlerLog[#handlerLog + 1] = "call:" .. tostring(x)
            if x < 0 then
                error("negative")
            end
            return x + 1
        end,
    })
    return meta(5)
end)
push(protected)
push(table.concat(handlerLog, ","))
local xok, xerr = xpcall(function()
    return setmetatable({}, {
        __call = function()
            error("xmeta")
        end,
    })()
end, function(message)
    return "handled:" .. type(message)
end)
push(xok)
push(xerr)

local summary = table.concat(log, "|")
print(summary)
return summary
