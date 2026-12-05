-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

-- Every iteration gets a fresh control variable and fresh body locals, even when
-- closures capture them (Lua 5.4 manual, section 3.3.5).
local controls, bodies = {}, {}
for i = 1, 3 do
    local doubled = i * 2
    controls[i] = function() return i end
    bodies[i] = function()
        doubled = doubled + 1
        return doubled
    end
end
assert(controls[1]() == 1 and controls[2]() == 2 and controls[3]() == 3, "control captures")
assert(bodies[1]() == 3 and bodies[1]() == 4, "body capture keeps its own cell")
assert(bodies[2]() == 5 and bodies[3]() == 7, "body captures are per iteration")

-- A body local without an initializer is nil on every iteration.
for i = 1, 3 do
    local unset
    assert(unset == nil, "uninitialized body local kept a previous value")
    unset = i
end

-- Locals of nested blocks start fresh too.
local nested = {}
for i = 1, 3 do
    do
        local inner
        assert(inner == nil, "nested local kept a previous value")
        inner = i
        nested[i] = function() return inner end
    end
end
assert(nested[1]() == 1 and nested[2]() == 2 and nested[3]() == 3, "nested captures")

-- Float loops share the back edge.
local floats = {}
for x = 0.5, 1.5, 0.5 do
    floats[#floats + 1] = function() return x end
end
assert(#floats == 3 and floats[1]() == 0.5 and floats[3]() == 1.5, "float captures")

-- Descending, nested, and broken loops.
local seen = {}
for i = 3, 1, -1 do
    for j = 1, i do
        if j == 3 then
            break
        end
        seen[#seen + 1] = i .. ":" .. j
    end
end
assert(table.concat(seen, ",") == "3:1,3:2,2:1,2:2,1:1", table.concat(seen, ","))

-- Single and zero iterations.
local count = 0
for _ = 7, 7 do
    count = count + 1
end
for _ = 1, 0 do
    count = count + 100
end
assert(count == 1, "single and empty ranges")
