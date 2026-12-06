-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- Fully buffered output must reach the host stream when the engine is disposed,
-- as the C runtime flushes stdout when reference Lua exits.
assert(io.stdout:setvbuf("full"))
io.write("buffered")
return true
