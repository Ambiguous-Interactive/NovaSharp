-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local function accumulate(limit)
    local total = 0
    for i = 1, limit do
        total = total + i
    end
    return total
end

local function describe(value)
    return value * 2, value + 1
end

local first = accumulate(10)
local doubled, incremented = describe(4)
local chunkSource = "local prefix, value = ...; return prefix + value * 3"
local loader
if _VERSION == "Lua 5.1" then
    loader = assert(loadstring(chunkSource))
else
    loader = assert(load(chunkSource))
end
local second = loader(5, 9)

local ok, err = pcall(function()
    error("flat-storage-error", 0)
end)
assert(not ok and err == "flat-storage-error")

local co = coroutine.create(function(value)
    coroutine.yield(value + 1)
    return value + 2
end)
local resumed1, yielded = coroutine.resume(co, 4)
local resumed2, returned = coroutine.resume(co)
assert(resumed1 and yielded == 5 and resumed2 and returned == 6)

local result = first + doubled + incremented + second + yielded + returned
print(result)
return result
