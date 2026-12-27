-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local parts = {}
local function add(name, value)
    parts[#parts + 1] = name .. "=" .. tostring(value)
end

local function compare(a, b)
    local eq = a == b
    local ne = a ~= b
    local lt = a < b
    local gt = a > b
    local negEq = not eq
    local negNil = not nil
    return tostring(eq)
        .. ","
        .. tostring(ne)
        .. ","
        .. tostring(lt)
        .. ","
        .. tostring(gt)
        .. ","
        .. tostring(negEq)
        .. ","
        .. tostring(negNil)
end

add("cmp", compare(2, 3))
add("cmpEq", compare(4, 4))

local truthyMeta = {
    __lt = function()
        return "truthy"
    end,
    __eq = function()
        return 0
    end,
}
local truthyLeft = setmetatable({}, truthyMeta)
local truthyRight = setmetatable({}, truthyMeta)
add(
    "metaCmp",
    tostring(truthyLeft < truthyRight) .. "," .. tostring(truthyLeft == truthyRight)
)

local falsyMeta = {
    __lt = function() end,
    __eq = function() end,
}
local falsyLeft = setmetatable({}, falsyMeta)
local falsyRight = setmetatable({}, falsyMeta)
add(
    "metaCmpEmpty",
    tostring(falsyLeft < falsyRight) .. "," .. tostring(falsyLeft == falsyRight)
)

local function noop() end
local function identity(value)
    return value
end
local function pair(value)
    return value, value + 1
end

local emptyNot = not noop()
add("emptyNot", emptyNot)

local total = 0
for i = 1, 20 do
    local n = noop()
    local v = identity(i)
    local p, q = pair(v)
    total = total + p + q
    if not (n == nil) then
        total = total - 1
    end
end
add("calls", total)

local blockTotal = 0
for i = 1, 5 do
    do
        local x = i
        blockTotal = blockTotal + x
    end
    if i == 3 then
        break
    end
end
add("blocks", blockTotal)

local co = coroutine.create(function()
    coroutine.yield("first")
    coroutine.yield(2, 3)
    local a, b = coroutine.yield()
    return "done", a + b
end)
local ok1, y1 = coroutine.resume(co)
local ok2, y2, y3 = coroutine.resume(co)
local ok3 = coroutine.resume(co)
local ok4, y4, y5 = coroutine.resume(co, 4, 6)
add(
    "yield",
    tostring(ok1)
        .. ":"
        .. tostring(y1)
        .. "|"
        .. tostring(ok2)
        .. ":"
        .. tostring(y2)
        .. ":"
        .. tostring(y3)
        .. "|"
        .. tostring(ok3)
        .. "|"
        .. tostring(ok4)
        .. ":"
        .. tostring(y4)
        .. ":"
        .. tostring(y5)
        .. "|"
        .. coroutine.status(co)
)

local summary = table.concat(parts, "|")
print(summary)
return summary
