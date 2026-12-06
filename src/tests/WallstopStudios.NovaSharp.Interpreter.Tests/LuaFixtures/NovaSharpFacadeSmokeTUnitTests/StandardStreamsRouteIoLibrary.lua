-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host supplies standard input "first line\nsecond line\n" and captures standard
-- output and standard error through LuaEngineOptions.StandardInput/Output/Error.
local first = io.read("*l")
assert(first == "first line", tostring(first))
io.write("out:", first)
io.stderr:write("err:", io.stdin:read("*l"))
assert(io.read("*l") == nil, "standard input should be exhausted")
return true
