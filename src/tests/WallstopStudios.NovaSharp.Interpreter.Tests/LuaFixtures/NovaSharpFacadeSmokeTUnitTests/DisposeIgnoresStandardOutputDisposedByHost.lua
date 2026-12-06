-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host disposes its stream while io.stdout still buffers this text; disposing the
-- engine afterwards must not throw.
assert(io.stdout:setvbuf("full"))
io.write("lost")
return true
