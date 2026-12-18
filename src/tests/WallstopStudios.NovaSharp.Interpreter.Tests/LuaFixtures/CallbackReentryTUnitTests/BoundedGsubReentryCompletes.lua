-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local remaining = 32
local function recurse()
    if remaining == 0 then
        return "ok"
    end
    remaining = remaining - 1
    local result
    string.gsub("a", "a", function()
        result = recurse()
    end)
    return result
end
local ok, value = pcall(recurse)
print(tostring(ok) .. "|" .. tostring(value))
