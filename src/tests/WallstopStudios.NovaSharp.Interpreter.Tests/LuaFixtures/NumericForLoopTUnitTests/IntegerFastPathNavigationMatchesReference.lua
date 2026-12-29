-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local out = {}

local function record(values)
    out[#out + 1] = table.concat(values, ',')
end

local function collect(init, limit, step)
    local values = {}
    for i = init, limit, step do
        values[#values + 1] = tostring(i)
    end
    return values
end

record(collect(1, 5, 1))
record(collect(1, 10, 3))
record(collect(5, 1, -1))
record(collect(10, 1, -3))
record(collect(5, 1, 1))
record(collect(1, 5, -1))
record(collect(-3, 3, 2))
record(collect(3, -3, -2))
record(collect(1, 3.5, 1))
record(collect(3, 0.5, -1))
record(collect(1000000000, 1000000006, 2))

local floats = {}
for i = 1, 2.5, 0.5 do
    floats[#floats + 1] = string.format('%.1f', i)
end
record(floats)

local floatStep = {}
for i = 1, 5, 2.0 do
    floatStep[#floatStep + 1] = string.format('%.1f', i)
end
record(floatStep)

local summary = table.concat(out, '|')
local expected = '1,2,3,4,5|1,4,7,10|5,4,3,2,1|10,7,4,1|||-3,-1,1,3|3,1,-1,-3|1,2,3|3,2,1|1000000000,1000000002,1000000004,1000000006|1.0,1.5,2.0,2.5|1.0,3.0,5.0'
assert(summary == expected, summary)
print(summary)
return summary
