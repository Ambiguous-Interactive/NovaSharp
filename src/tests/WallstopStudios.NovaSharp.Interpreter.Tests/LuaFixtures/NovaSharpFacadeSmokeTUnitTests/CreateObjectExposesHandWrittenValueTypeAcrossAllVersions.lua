-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host binds a hand-written ILuaObject value type as the global `bound` with
-- LuaEngine.CreateObject. Its CreateLuaValue returns a table with a `score` field.
assert(type(bound) == "table", type(bound))
local function read(o)
  return o.score
end
return read(bound)
