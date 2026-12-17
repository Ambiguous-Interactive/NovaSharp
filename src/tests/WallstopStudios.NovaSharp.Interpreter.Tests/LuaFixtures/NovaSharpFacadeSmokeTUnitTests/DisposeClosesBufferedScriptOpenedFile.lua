-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- A script-opened file left open with buffered output must be flushed and closed
-- when the engine is disposed, as reference Lua closes open files when it closes the state.
local file = assert(io.open(path, "w"))
assert(file:setvbuf("full"))
file:write("buffered file")
return true
