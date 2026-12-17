-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local function compare()
    local values = { 3, 1, 2 }
    table.sort(values, function(left, right)
        return compare() or left < right
    end)
end
local ok, result = xpcall(compare, function()
    return string.gsub("a", "a", function()
        return "x"
    end)
end)
print(tostring(ok) .. "|" .. tostring(result))
