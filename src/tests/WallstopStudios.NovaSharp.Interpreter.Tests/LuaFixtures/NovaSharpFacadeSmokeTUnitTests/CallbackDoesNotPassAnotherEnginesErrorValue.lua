-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host registers foreignRelay, a callback that calls a function on a second engine;
-- that function raises error({ code = 7 }). The table belongs to the other engine, so
-- this engine sees only its message.
local ok, err = pcall(foreignRelay)
assert(not ok, "pcall(foreignRelay) succeeded")
assert(type(err) == "string", type(err))
assert(not err:find("[compatibility:", 1, true), err)
return true
