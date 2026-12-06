-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host captures standard output through LuaEngineOptions.StandardOutput and
-- leaves Print unset, so print shares io.stdout with io.write.
print("first", 1)
io.write("second\n")
print("third")
return true
