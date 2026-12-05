-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host registers two callbacks that call into a second engine:
-- foreignRelay(kind) calls a function there that raises error({ code = 7 }) for "table"
-- and error("foreign failure") otherwise; foreignSpin calls a function that exhausts the
-- second engine's instruction limit. Only messages cross between engines.
assert(type(foreignRelay) == "function", "the host did not register foreignRelay")
assert(type(foreignSpin) == "function", "the host did not register foreignSpin")

local tableOk, tableErr = pcall(foreignRelay, "table")
assert(not tableOk, "pcall(foreignRelay, 'table') succeeded")
assert(type(tableErr) == "string", type(tableErr))
assert(not tableErr:find("[compatibility:", 1, true), tableErr)

local stringOk, stringErr = pcall(foreignRelay, "string")
assert(not stringOk, "pcall(foreignRelay, 'string') succeeded")
assert(type(stringErr) == "string" and stringErr:find("foreign failure", 1, true), tostring(stringErr))
assert(not stringErr:find("[compatibility:", 1, true), stringErr)

local spinOk, spinErr = pcall(foreignSpin)
assert(not spinOk, "pcall(foreignSpin) succeeded")
assert(type(spinErr) == "string", type(spinErr))
assert(not spinErr:find("[compatibility:", 1, true), spinErr)
return true
