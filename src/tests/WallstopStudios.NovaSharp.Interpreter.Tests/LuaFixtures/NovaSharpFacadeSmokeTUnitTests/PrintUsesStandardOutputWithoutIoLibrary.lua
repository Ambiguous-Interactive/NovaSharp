-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host loads no io module, so print writes to LuaEngineOptions.StandardOutput
-- through its own handle.
print("no io", type(io))
return true
