-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- `reflected` is a userdata wrapping the same BossApi instance through a custom
-- descriptor. Generated bindings accept only values from generated bindings, so
-- it is rejected as a receiver and as a bound-type argument; a derived generated
-- value is still accepted.
local function expect(actual, expected)
  assert(actual == expected, tostring(actual) .. " ~= " .. tostring(expected))
end

local function expectBadArgument(got, ...)
  local ok, err = pcall(...)
  expect(ok, false)
  assert(string.find(tostring(err), got, 1, true), tostring(err))
end

expectBadArgument(
  "bad argument #1 to 'damage' (boss expected, got userdata)",
  function() boss.damage(reflected, 1) end
)
expectBadArgument(
  "bad argument #2 to 'echo' (unit expected, got userdata)",
  function() boss:echo(reflected) end
)
expect(boss:echo(boss), boss)
expect(unit:echo(boss), boss)
return true
