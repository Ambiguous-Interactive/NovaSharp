-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

-- Calls in the control list adjust to one value, except the last, whose extra
-- results are discarded with the rest of the list (Lua 5.4 manual, section 3.4.12).
local function two(first, second)
    return first, second
end

local integers = {}
for i = two(1, 100), two(3, 100), two(1, 100) do
    integers[#integers + 1] = i
end
assert(table.concat(integers, ",") == "1,2,3", table.concat(integers, ","))

local descending = {}
for i = two(3, 100), 1, two(-1, 100) do
    descending[#descending + 1] = i
end
assert(table.concat(descending, ",") == "3,2,1", table.concat(descending, ","))

local floats = {}
for x = two(0.5, 9), two(1.5, 9), two(0.5, 9) do
    floats[#floats + 1] = x
end
assert(#floats == 3 and floats[1] == 0.5 and floats[3] == 1.5, "float controls")
