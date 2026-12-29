-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local function stepDemo()
    local bodies = {
        { x = 0.5, y = -1.25, mass = 1.0 },
        { x = -2.0, y = 3.0, mass = 0.5 },
        { x = 4.25, y = -0.75, mass = 0.25 },
    }
    local steps = 0.01
    for tick = 1, 8 do
        local current = bodies[((tick - 1) % #bodies) + 1]
        for i = 1, #bodies do
            local bi = bodies[i]
            for j = i + 1, #bodies do
                local bj = bodies[j]
                local dx = bi.x - bj.x
                local dy = bi.y - bj.y
                local distance_squared = dx * dx + dy * dy
                local magnitude = steps / (distance_squared + 1.0)
                bi.x = bi.x - dx * bj.mass * magnitude
                bi.y = bi.y - dy * bj.mass * magnitude
                bj.x = bj.x + dx * bi.mass * magnitude
                bj.y = bj.y + dy * bi.mass * magnitude
            end
        end
        current.x = current.x + steps * current.mass
        current.y = current.y - steps * current.mass
        steps = steps + 0.001
    end
    local checksum = 0.0
    for i = 1, #bodies do
        local body = bodies[i]
        checksum = checksum + body.x * 3.0 - body.y / 2.0
    end
    return checksum
end

local checksum = stepDemo()
assert(math.abs(checksum - 7.9353487518896) < 1e-9, "checksum mismatch: " .. tostring(checksum))

local int_total = 0
for i = 10, 1, -2 do
    int_total = int_total + i * 2 - 1
end
assert(int_total == 55)

local float_total = 0.0
for x = 0.0, 1.0, 0.25 do
    float_total = float_total + (x * x) / 2.0
end
assert(math.abs(float_total - 0.9375) < 1e-12)

local t = { field = 1, other = 2 }
for i = 1, 32 do
    t.field = t.field + i
    t.other = t.other - 1
end
assert(t.field == 529)
assert(t.other == -30)

local rows = { { value = 1 }, { value = 2 }, { value = 3 }, { value = 4 } }
for round = 1, 16 do
    for i = 1, #rows do
        local row = rows[i]
        row.value = row.value + i * 2 - 1
    end
end
local row_sum = 0
for i = 1, #rows do
    row_sum = row_sum + rows[i].value
end
assert(row_sum == 266)

print("ok")
return "ok"
