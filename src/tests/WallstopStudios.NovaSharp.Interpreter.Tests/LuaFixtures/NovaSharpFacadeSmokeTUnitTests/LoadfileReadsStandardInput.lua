-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- loadfile without a file name reads the chunk from LuaEngineOptions.StandardInput,
-- which the host fills with "return 40 + 2".
local chunk = assert(loadfile())
return chunk()
