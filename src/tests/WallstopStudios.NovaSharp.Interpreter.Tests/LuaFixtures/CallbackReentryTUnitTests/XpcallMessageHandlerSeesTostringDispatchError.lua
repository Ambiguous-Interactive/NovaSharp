-- @lua-versions: 5.2, 5.3, 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false

local bad = setmetatable({}, { __tostring = 5 })
local ok, err = xpcall(tostring, function(message)
    return "H:" .. tostring(message)
end, bad)
print(tostring(ok) .. "|" .. tostring(err))
