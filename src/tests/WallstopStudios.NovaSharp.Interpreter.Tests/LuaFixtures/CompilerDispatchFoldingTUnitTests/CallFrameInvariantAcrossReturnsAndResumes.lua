-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local function recurse(n, ...)
    local extra = select("#", ...)
    if n <= 0 then
        return extra
    end
    local value = recurse(n - 1, ...)
    return value + 1
end
assert(recurse(6, "x", "y") == 8)

local function tail(n, acc)
    if n == 0 then
        return acc
    end
    return tail(n - 1, acc + n)
end
assert(tail(10, 0) == 55)

local function localAfterCall()
    local a = 2
    local b = 3
    local function add(x)
        return x + a
    end
    local first = add(b)
    a = a + 5
    return first + a + b
end
assert(localAfterCall() == 15)

local co = coroutine.create(function()
    local total = 0
    for i = 1, 4 do
        local squared = i * i
        total = total + squared
        coroutine.yield(total)
    end
    return total
end)
local seen = {}
while true do
    local ok, value = coroutine.resume(co)
    assert(ok)
    seen[#seen + 1] = value
    if coroutine.status(co) == "dead" then
        break
    end
end
assert(seen[1] == 1)
assert(seen[2] == 5)
assert(seen[3] == 14)
assert(seen[4] == 30)
assert(seen[5] == 30)

local function errorThenContinue(flag)
    local marker = "kept"
    if flag then
        local ok = pcall(function()
            error("boom")
        end)
        assert(not ok)
    end
    return marker
end
assert(errorThenContinue(true) == "kept")

local function varargsMissing(...)
    return select("#", ...)
end
assert(varargsMissing() == 0)
assert(varargsMissing(nil) == 1)
assert(varargsMissing(1, nil) == 2)

local function returnsNothing()
    return
end
assert(returnsNothing() == nil)

local object = { value = 3 }
function object:add(delta)
    return self.value + delta
end
function object:tailAdd(depth)
    if depth == 0 then
        return self.value
    end
    return self:tailAdd(depth - 1)
end
assert(object:add(4) == 7)
assert(object:tailAdd(3) == 3)

print("ok")
return "ok"
