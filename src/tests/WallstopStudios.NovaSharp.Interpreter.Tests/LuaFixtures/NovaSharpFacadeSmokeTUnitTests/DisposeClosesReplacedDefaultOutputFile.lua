-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- Replacing the default output leaves the previously selected file open; disposal
-- must still close it and flush its buffered output.
local file = assert(io.open(path, "w"))
assert(file:setvbuf("full"))
io.output(file)
io.write("default output")
io.output(io.stdout)
return true
