-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host registers echo(value), a callback that returns its first argument. Runtime-owned
-- userdata (a prepared dynamic expression, a JSON null, and a standard file) must come back
-- unchanged, with no CLR conversion or registered descriptor.
assert(type(echo) == "function", "the host did not register echo")
local prepared = echo(dynamic.prepare("1 + 1"))
local null = echo(json.parse('{"a": null}').a)
local file = echo(io.stdout)
return tostring(dynamic.eval(prepared))
  .. ","
  .. tostring(json.isnull(null))
  .. ","
  .. io.type(file)
  .. ","
  .. tostring(rawequal(file, io.stdout))
