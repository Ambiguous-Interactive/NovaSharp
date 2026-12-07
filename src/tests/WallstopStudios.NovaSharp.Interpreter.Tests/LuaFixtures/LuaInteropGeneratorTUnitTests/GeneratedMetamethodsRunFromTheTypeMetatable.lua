-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host binds generated VectorApi instances (1, 2) as `a`, (3, 4) as `b`, and (1, 2) as
-- `closable`, binds the instance behind `a` again as `again`, and binds a PointApi, a second
-- generated type with its own __eq, as `point`. Every [LuaMetamethod] lives in the type's shared metatable, so Lua's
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
if _VERSION >= "Lua 5.3" then
  local flipped, flipError = pcall(assert(load("return ~a")))
  assert(not flipped and string.find(tostring(flipError), "'__bnot' expects 1 argument", 1, true), tostring(flipError))
end

-- Comparisons share one handler per type, which Lua 5.1 and 5.2 require for __eq (and 5.1
-- for __lt and __le).
expect(a == a:new(1, 2), true)
expect(a == b, false)
expect(a ~= b, true)
expect(a < b, true)
expect(b < a, false)
expect(a <= a:new(1, 2), true)
expect(b <= a, false)

-- Values of different types are never equal, and Lua calls no __eq for them.
expect(a == nil, false)
expect(nil == a, false)
expect(a ~= nil, true)
expect(a == 1, false)
expect(a == {}, false)

-- Values for one instance are raw-equal, so == holds without calling __eq.
expect(rawequal(a, again), true)
expect(a == again, true)

-- Two bound types: Lua 5.1 and 5.2 call __eq only for a shared handler, so they are unequal;
-- 5.3+ call the first operand's, which rejects the other type.
local equalTypes, equalError = pcall(function()
  return a == point
end)
if _VERSION == "Lua 5.1" or _VERSION == "Lua 5.2" then
  assert(equalTypes and equalError == false, tostring(equalError))
else
  assert(not equalTypes and string.find(tostring(equalError), "bad argument #2 to '__eq' (vector expected, got userdata)", 1, true), tostring(equalError))
end

-- Lua 5.1 orders only operands that share the handler; later versions call the first operand's.
local orderedTypes, orderError = pcall(function()
  return a < point
end)
local expectedOrderError = _VERSION == "Lua 5.1" and "attempt to compare"
  or "bad argument #2 to '__lt' (vector expected, got userdata)"
assert(not orderedTypes and string.find(tostring(orderError), expectedOrderError, 1, true), tostring(orderError))

local compared, compareError = pcall(function()
  return a < 1
end)
local expectedError = _VERSION == "Lua 5.1" and "attempt to compare userdata with number"
  or "bad argument #2 to '__lt' (vector expected, got number)"
assert(not compared and string.find(tostring(compareError), expectedError, 1, true), tostring(compareError))

-- __call receives the called value first.
expect(a(b), 11)

-- Metamethods are not members.
expect(a.__add, nil)

-- __close runs for to-be-closed variables (Lua 5.4+).
if _VERSION >= "Lua 5.4" then
  assert(load("do local handle <close> = closable end"))()
end
return true
