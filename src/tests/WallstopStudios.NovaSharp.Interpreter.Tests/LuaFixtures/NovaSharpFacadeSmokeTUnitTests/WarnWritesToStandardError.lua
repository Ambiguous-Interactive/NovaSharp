-- @lua-versions: 5.4, 5.5
-- @novasharp-only: true
-- @expects-error: false

-- With no _WARN handler, enabled warnings go to LuaEngineOptions.StandardError.
warn("@on")
warn("hot ", "dog")
return true
