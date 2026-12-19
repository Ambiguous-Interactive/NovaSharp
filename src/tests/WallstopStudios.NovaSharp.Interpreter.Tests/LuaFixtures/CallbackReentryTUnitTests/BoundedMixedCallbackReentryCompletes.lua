-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local function recurse(remaining)
    if remaining == 0 then
        return "ok"
    end
    local result = nil
    string.gsub("a", "a", function()
        local values = { 3, 1, 2 }
        table.sort(values, function(left, right)
            result = recurse(remaining - 1)
            return left < right
        end)
    end)
    return result
end
local ok, value = pcall(recurse, 6)
print(tostring(ok) .. "|" .. tostring(value))
