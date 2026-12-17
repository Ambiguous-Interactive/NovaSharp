-- @lua-versions: 5.4+
-- @novasharp-only: true
-- @expects-error: false

-- NovaSharp's compatibility diagnostic goes to standard error, not the print sink.
local ok1 = pcall(function()
    require("bit32")
end)
local ok2 = pcall(function()
    require("bit32")
end)
assert(ok1 == false and ok2 == false)
return true
