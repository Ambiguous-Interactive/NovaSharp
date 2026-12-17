-- @lua-versions: 5.2, 5.3, 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false

local recursive = setmetatable({}, {
    __tostring = function(value)
        return string.format("%s", value)
    end,
})
local ok, err = xpcall(function()
    return string.format("%s", recursive)
end, function(message)
    return "H:" .. tostring(message)
end)
print(tostring(ok) .. "|" .. tostring(err))
