-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local loader
if _VERSION == "Lua 5.1" then
    loader = loadstring
else
    loader = load
end

local total = 0
local function bump(value)
    return value + 1
end

for i = 1, 8 do
    local chunk = assert(loader("local a, b = ...; return a * 10 + b"))
    local value = chunk(i, i + 1)
    total = total + value + bump(i)
end

local ok, err = pcall(function()
    error("fetch-error", 0)
end)
assert(not ok and err == "fetch-error")

local co = coroutine.create(function(value)
    coroutine.yield(value + 2)
    return value + 3
end)
local resumed, yielded = coroutine.resume(co, 5)
assert(resumed and yielded == 7)
local resumedAgain, returned = coroutine.resume(co)
assert(resumedAgain and returned == 8)

local result = total + yielded + returned
print(result)
return result
