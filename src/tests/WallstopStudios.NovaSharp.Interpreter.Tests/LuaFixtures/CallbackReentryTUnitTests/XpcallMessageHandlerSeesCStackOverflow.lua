-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local function compare()
    local values = { 3, 1, 2 }
    table.sort(values, function(left, right)
        return compare() or left < right
    end)
end
local ok, err = xpcall(compare, function(message)
    return "H:" .. tostring(message)
end)
print(tostring(ok) .. "|" .. tostring(err))
