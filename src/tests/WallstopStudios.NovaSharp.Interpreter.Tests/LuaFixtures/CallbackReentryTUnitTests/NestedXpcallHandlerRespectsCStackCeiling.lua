-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local handler
handler = function(message)
    return xpcall(function()
        error(message)
    end, handler)
end
local ok, err = xpcall(function()
    error("boom")
end, handler)
print(tostring(ok) .. "|" .. tostring(err))
