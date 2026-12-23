-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local out = {}
local function rec(value)
    out[#out + 1] = tostring(value)
end

-- Returning a frame with many locals covers oversized local-scope reclamation.
local function many_locals(seed)
    local v01 = seed + 1
    local v02 = seed + 2
    local v03 = seed + 3
    local v04 = seed + 4
    local v05 = seed + 5
    local v06 = seed + 6
    local v07 = seed + 7
    local v08 = seed + 8
    local v09 = seed + 9
    local v10 = seed + 10
    local v11 = seed + 11
    local v12 = seed + 12
    local v13 = seed + 13
    local v14 = seed + 14
    local v15 = seed + 15
    local v16 = seed + 16
    local v17 = seed + 17
    local v18 = seed + 18
    local v19 = seed + 19
    local v20 = seed + 20
    return v01 + v20
end
rec(many_locals(5))

-- Error handlers resume after unwinding frames, and a failing handler replaces the error.
local function fail()
    error("deep")
end
local function middle()
    fail()
end
local function outer()
    middle()
end
local ok, err = pcall(outer)
rec(ok)
rec(string.find(tostring(err), "deep", 1, true) ~= nil)

local okH, valueH = xpcall(outer, function(message)
    return "handled:" .. string.match(tostring(message), "deep")
end)
rec(okH)
rec(valueH)

local ok2, err2 = xpcall(outer, function()
    error("secondary")
end)
rec(ok2)
rec(tostring(err2) ~= "")

-- Coroutine resume/error unwinds reset suspended and completed frames.
local co = coroutine.create(function(value)
    coroutine.yield(value + 1)
    error("coroutine-error")
end)
local ok3, value3 = coroutine.resume(co, 4)
rec(ok3)
rec(value3)
local ok4, err4 = coroutine.resume(co)
rec(ok4)
rec(string.find(tostring(err4), "coroutine-error", 1, true) ~= nil)
local ok5, err5 = coroutine.resume(co)
rec(ok5)
rec(tostring(err5) ~= "")

-- Lua 5.4+ to-be-closed locals release nested block collections on normal and error exits.
if _VERSION >= "Lua 5.4" then
    local closeChunk = assert((load or loadstring)([[
        local closed = {}
        local function with_close(fail_mode)
            local inner <close> = setmetatable({}, {
                __close = function(_, err)
                    closed[#closed + 1] = err == nil and "normal" or "error"
                end,
            })
            if fail_mode then
                error("close-failure")
            end
            return "closed"
        end
        local ok6, value6 = pcall(with_close, false)
        local ok7 = pcall(with_close, true)
        return table.concat(
            { tostring(ok6), value6, tostring(ok7), table.concat(closed, ",") },
            "|"
        )
    ]]))()
    rec(closeChunk)
end

local summary = table.concat(out, "|")
print(summary)
return summary
