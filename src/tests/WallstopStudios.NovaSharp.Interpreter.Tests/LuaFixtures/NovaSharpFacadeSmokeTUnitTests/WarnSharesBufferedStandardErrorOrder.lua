-- @lua-versions: 5.4+
-- @novasharp-only: true
-- @expects-error: false

-- Diagnostics share io.stderr's buffer so writes keep reference Lua's order.
assert(io.stderr:setvbuf("full"))
io.stderr:write("before")
warn("@on")
warn("after")
return true
