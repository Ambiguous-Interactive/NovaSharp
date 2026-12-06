-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host's standard output stream fails on every write. print ignores the failure,
-- and disposing the engine ignores it too, as reference Lua ignores flush failures at
-- exit, while still flushing the text buffered in io.stderr.
assert(io.stdout:setvbuf("full"))
assert(io.stderr:setvbuf("full"))
io.write("out")
print("printed")
io.stderr:write("err")
return true
