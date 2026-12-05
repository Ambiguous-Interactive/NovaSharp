-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

-- Every iteration gets fresh loop variables and body locals, so closures
-- capture distinct ones.
local fns = {}
for k, v in ipairs({ 10, 20, 30 }) do
    local doubled = v * 2
    fns[#fns + 1] = function()
        return k, v, doubled
    end
end
local k1, v1, d1 = fns[1]()
local k3, v3, d3 = fns[3]()
assert(k1 == 1 and v1 == 10 and d1 == 20, "first iteration")
assert(k3 == 3 and v3 == 30 and d3 == 60, "third iteration")

-- Missing results fill the extra variables with nil; surplus results are
-- discarded.
local function pairsOfTens(n)
    return function(_, i)
        if i < n then
            return i + 1, (i + 1) * 10, "surplus"
        end
    end, nil, 0
end
local seen = {}
for i, ten, missing, absent in pairsOfTens(3) do
    assert(absent == nil, "absent result")
    seen[#seen + 1] = i .. ":" .. ten .. ":" .. tostring(missing)
end
assert(table.concat(seen, ",") == "1:10:surplus,2:20:surplus,3:30:surplus", table.concat(seen, ","))

-- The iterator receives the state and the previous control value; only nil
-- ends the loop, so false is an ordinary control value.
local calls = {}
local function stepper(state, control)
    calls[#calls + 1] = tostring(state) .. "/" .. tostring(control)
    if control == nil then
        return false
    elseif control == false then
        return 1
    elseif control < 3 then
        return control + 1
    end
    return nil
end
local out = {}
for x in stepper, "s", nil do
    out[#out + 1] = tostring(x)
end
assert(table.concat(out, ",") == "false,1,2,3", table.concat(out, ","))
assert(table.concat(calls, ",") == "s/nil,s/false,s/1,s/2,s/3", table.concat(calls, ","))

-- An iterator that returns nothing ends the loop before the body runs.
local count = 0
for _ in function() end do
    count = count + 1
end
assert(count == 0, "empty iterator")

-- Assigning a non-control loop variable in the body does not affect the
-- next call, which receives the control value the iterator produced.
local controls = {}
for i, second in function(_, c)
    controls[#controls + 1] = c
    if c < 3 then
        return c + 1, "x"
    end
end, nil, 0 do
    second = "changed"
    assert(second == "changed")
end
assert(table.concat(controls, ",") == "0,1,2,3", table.concat(controls, ","))

-- A callable table works as the iterator.
local callable = setmetatable({}, {
    __call = function(_, _, c)
        if c < 2 then
            return c + 1
        end
    end,
})
local called = {}
for i in callable, nil, 0 do
    called[#called + 1] = i
end
assert(table.concat(called, ",") == "1,2", table.concat(called, ","))

-- A coroutine.wrap generator works as the iterator.
local generator = coroutine.wrap(function()
    for i = 1, 3 do
        coroutine.yield(i, i * i)
    end
end)
local squares = {}
for i, square in generator do
    squares[#squares + 1] = i .. "=" .. square
end
assert(table.concat(squares, ",") == "1=1,2=4,3=9", table.concat(squares, ","))

-- An error raised by the iterator propagates out of the loop.
local ok, err = pcall(function()
    for _ in function()
        error("iterator failed")
    end do
    end
end)
assert(not ok and tostring(err):find("iterator failed", 1, true), tostring(err))

-- break leaves the loop with its variables out of scope; nested loops keep
-- their own iterators.
local pairsSeen = {}
for i in ipairs({ 1, 2, 3 }) do
    for j in ipairs({ 1, 2, 3 }) do
        if j > i then
            break
        end
        pairsSeen[#pairsSeen + 1] = i .. j
    end
end
assert(table.concat(pairsSeen, ",") == "11,21,22,31,32,33", table.concat(pairsSeen, ","))
