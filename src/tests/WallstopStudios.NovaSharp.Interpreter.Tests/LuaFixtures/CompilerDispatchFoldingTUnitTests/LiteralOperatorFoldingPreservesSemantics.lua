-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local x = 10
assert(x + 2 == 12)
assert(x - 3 == 7)
assert(x * 4 == 40)
assert(x / 4 == 2.5)
assert(x % 3 == 1)
assert(x ^ 2 == 100)
assert(x < 11)
assert(not (x < 10))
assert(x <= 10)
assert(not (x <= 9))
assert(x == 10)
assert(not (x == 11))
assert(x ~= 11)
assert(not (x ~= 10))
local numericText = "10"
assert((numericText + 2) == 12)
local digitText = "7"
assert((digitText % 2) == 1)

if math.type then
    assert(math.type(x + 2) == "integer")
    assert(math.type(x / 4) == "float")
    assert(math.type(x * 0.5) == "float")
    assert(math.type(x % 3) == "integer")
    local throws = not pcall(function()
        local value = 5
        return value % 0
    end)
    assert(throws)
else
    local value = 5
    assert((value % 0) ~= (value % 0))
end

local meta = {
    __add = function(_, right)
        return "add:" .. tostring(right)
    end,
    __lt = function()
        return true
    end,
    __le = function()
        return false
    end,
}
local object = setmetatable({}, meta)
assert((object + 5) == "add:5")
if _VERSION ~= "Lua 5.1" then
    assert(object < 3)
    assert(not (object <= 3))
end

local hits = 0
for i = 1, 5 do
    if i < 3 then
        hits = hits + i
    end
    if i == 4 then
        hits = hits + 10
    end
end
assert(hits == 13)

local n = 0
while n < 3 do
    n = n + 1
end
assert(n == 3)

print("ok")
return "ok"
