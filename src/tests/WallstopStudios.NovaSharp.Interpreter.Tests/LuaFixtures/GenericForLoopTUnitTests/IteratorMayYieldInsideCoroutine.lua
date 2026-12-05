-- @lua-versions: 5.2+
-- @novasharp-only: false
-- @expects-error: false

-- From Lua 5.2 on, an iterator function may yield from inside a coroutine that
-- runs the loop (Lua 5.1 raises "attempt to yield across metamethod/C-call
-- boundary"). The loop resumes at the iterator's results.
local worker = coroutine.create(function()
    local sum = 0
    for i in function(_, c)
        c = c + 1
        coroutine.yield(c)
        if c <= 3 then
            return c
        end
    end, nil, 0 do
        sum = sum + i
    end
    return sum
end)
local yielded = {}
while true do
    local ok, value = coroutine.resume(worker)
    assert(ok, value)
    if coroutine.status(worker) == "dead" then
        assert(value == 6, "sum")
        break
    end
    yielded[#yielded + 1] = value
end
assert(table.concat(yielded, ",") == "1,2,3,4", table.concat(yielded, ","))


-- A host function can be the iterator and yield: coroutine.yield passes the
-- state and control out, and the resume values become the loop variables.
local hostYield = coroutine.create(function()
    local got = {}
    for a, b in coroutine.yield, "S", "C0" do
        got[#got + 1] = a .. b
    end
    return table.concat(got, ",")
end)
local steps = {}
local function step(...)
    local results = { coroutine.resume(hostYield, ...) }
    assert(results[1], tostring(results[2]))
    steps[#steps + 1] = table.concat(results, " ", 2)
end
step()
step("x", "1")
step("y", "2")
step()
assert(coroutine.status(hostYield) == "dead", coroutine.status(hostYield))
assert(table.concat(steps, "|") == "S C0|S x|S y|x1,y2", table.concat(steps, "|"))
