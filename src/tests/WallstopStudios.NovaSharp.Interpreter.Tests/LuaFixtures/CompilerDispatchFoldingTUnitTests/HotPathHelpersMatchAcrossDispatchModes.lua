-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local out = {}
local function rec(value)
    out[#out + 1] = tostring(value)
end

-- Argument binding fast path (fixed arguments, missing arguments) and slow path
-- (varargs and trailing tuple/void expansion).
local function add(a, b)
    return (a or 0) + (b or 0)
end
rec(add(4, 5))
rec(add(4))

local function fixedArgs(a, b, c)
    return tostring(a) .. "/" .. tostring(b) .. "/" .. tostring(c)
end
rec(fixedArgs("a"))
rec(fixedArgs("a", "b", "c"))

local function varArgs(a, ...)
    local first = select(1, ...)
    return tostring(a) .. ":" .. tostring(select("#", ...)) .. ":" .. tostring(first)
end
rec(varArgs(1))
rec(varArgs(1, 2, 3))

local function zero() end
local function one()
    return 7
end
local function two()
    return 7, 8
end
rec(fixedArgs(zero()))
rec(fixedArgs(one()))
rec(fixedArgs(two()))

-- Direct CLR callback dispatch through plain calls and coroutine resume/yield.
local co = coroutine.create(function(x)
    local y = coroutine.yield(x + 1)
    return y + 5
end)
local ok, value = coroutine.resume(co, 4)
rec(tostring(ok) .. ":" .. tostring(value))
ok, value = coroutine.resume(co, 7)
rec(tostring(ok) .. ":" .. tostring(value))

-- String-literal and integer-key reads, plus metatable fallback.
local indexCalls = 0
local proxy = setmetatable({}, {
    __index = function(_, key)
        indexCalls = indexCalls + 1
        if key == "missing" then
            return 21
        end
        if key == 9 then
            return 22
        end
        return nil
    end,
    __newindex = function(tbl, key, val)
        rawset(tbl, "w_" .. tostring(key), val)
    end,
})
rec(proxy.missing)
rec(indexCalls)
rec(proxy[9])
rec(indexCalls)
proxy[9] = 31
rec(rawget(proxy, "w_9"))
rec(proxy.w_9)
rec(indexCalls)
proxy.missing = 40
rec(rawget(proxy, "w_missing"))
proxy.missing = 41
rec(proxy.missing)
rec(indexCalls)

-- Constructor, nil, dead-key, and dynamic-key read/write paths.
local array = { 10, 20, 30 }
rec(array[1])
rec(array[2.0])
rec(array[3])
local key = #"ab"
rec(array[key])
array[key] = 99
rec(array[key])
rec(array[2])
array[1] = nil
rec(array[1] == nil)
array[1] = 11
rec(array[1])

-- Unconstructed tables hit the existing-integer write fast path directly.
local runtime = {}
runtime[1] = 5
runtime[2] = 6
runtime[key] = 7
rec(runtime[key])
rec(runtime[2])
local stringKey = "dynamic"
array[stringKey] = 12
rec(array[stringKey])
array[stringKey] = 13
rec(array[stringKey])
local missingNumber = #"abcd"
rec(array[missingNumber] == nil)
local absentKey = "absent"
rec(array[absentKey] == nil)

-- Missing key __newindex fallback runs once; existing keys take the raw-write path.
local metaCalls = 0
local guarded = setmetatable({}, {
    __newindex = function(tbl, key, val)
        metaCalls = metaCalls + 1
        rawset(tbl, key, val)
    end,
})
guarded[1] = 5
rec(guarded[1])
rec(metaCalls)
guarded[1] = 6
rec(guarded[1])
rec(metaCalls)
guarded.k = 7
rec(guarded.k)
rec(metaCalls)
guarded.k = 8
rec(guarded.k)
rec(metaCalls)

-- Global lookup and assignment use the literal string-key paths.
hot_path_helper_global = 123
rec(hot_path_helper_global)
hot_path_helper_global = 456
rec(_G.hot_path_helper_global)

local summary = table.concat(out, "|")
print(summary)
return summary
