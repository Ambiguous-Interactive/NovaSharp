-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host binds generated VectorApi instances (1, 2) as `a`, (3, 4) as `b`, and (1, 2) as
-- `closable`. Every [LuaMetamethod] lives in the type's shared metatable, so Lua's
-- operators reach it. Static metamethods receive the operands in Lua's order, so the bound
-- value may be on either side; instance metamethods take the receiver from operand 1.
local function expect(actual, expected)
  assert(actual == expected, tostring(actual) .. " ~= " .. tostring(expected))
end

expect(type(a), "userdata")
expect(tostring(a), "(1, 2)")

-- Binary operators, including results that are new bound values.
local sum = a + b
expect(sum.x, 4)
expect(sum.y, 6)
expect(tostring(a * 3), "(3, 6)")
local ok, err = pcall(function()
  return 3 * a
end)
assert(not ok and string.find(tostring(err), "bad argument #1 to '__mul' (vector expected, got number)", 1, true), tostring(err))
expect(a - 1, "vector - number")
expect(1 - a, "number - vector")
expect("v=" .. a, "v=<vector>")
expect(a .. "!", "<vector>!")

-- Unary operators; Lua 5.2+ passes the operand twice, which metamethods ignore.
expect(tostring(-a), "(-1, -2)")
expect(#a, 2)

-- Comparisons share one handler per type, as Lua 5.1 and 5.2 require.
expect(a == a:new(1, 2), true)
expect(a == b, false)
expect(a ~= b, true)
expect(a < b, true)
expect(b < a, false)
expect(a <= a:new(1, 2), true)
expect(b <= a, false)

-- __call receives the called value first.
expect(a(b), 11)

-- Metamethods are not members.
expect(a.__add, nil)

-- __close runs for to-be-closed variables (Lua 5.4+).
if _VERSION >= "Lua 5.4" then
  assert(load("do local handle <close> = closable end"))()
end
return true
