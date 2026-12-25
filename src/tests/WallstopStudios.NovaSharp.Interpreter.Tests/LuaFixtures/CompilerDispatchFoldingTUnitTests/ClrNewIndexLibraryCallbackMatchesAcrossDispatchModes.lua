-- @lua-versions: 5.3+
-- @novasharp-only: true
-- @expects-error: false
local proxy = setmetatable({}, { __newindex = clrWrite })
table.move({ 42 }, 1, 1, 1, proxy)
return proxy[1] == nil
