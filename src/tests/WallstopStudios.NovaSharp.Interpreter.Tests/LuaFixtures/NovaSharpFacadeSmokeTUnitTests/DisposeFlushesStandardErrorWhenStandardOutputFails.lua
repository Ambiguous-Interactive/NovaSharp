-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host's standard output stream fails on write. Disposing the engine must still
-- flush the text buffered in io.stderr before it reports the failure.
assert(io.stdout:setvbuf("full"))
assert(io.stderr:setvbuf("full"))
io.write("out")
io.stderr:write("err")
return true
