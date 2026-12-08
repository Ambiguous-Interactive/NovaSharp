-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local function check_nan(formatted)
    local normalized = formatted:lower():gsub("^%-", ""):gsub("%(ind%)$", "")
    assert(normalized == "nan", "expected a NaN spelling, got [" .. formatted .. "]")
end

-- The sign of 0/0 depends on the CPU, so format both signs and sort the results.
local function both_signs(format)
    local nan = 0 / 0
    local first, second = string.format(format, nan), string.format(format, -nan)
    check_nan(first)
    check_nan(second)
    if first > second then
        first, second = second, first
    end
    return first .. "/" .. second
end

local decimal = both_signs("%g")

local hex = "unsupported"
if _VERSION ~= "Lua 5.1" then
    hex = both_signs("%A")
end

return decimal, hex
