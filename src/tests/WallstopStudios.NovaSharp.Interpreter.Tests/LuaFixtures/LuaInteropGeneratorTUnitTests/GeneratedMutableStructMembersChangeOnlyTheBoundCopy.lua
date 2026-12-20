-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host binds two generated MutableCounterApi copies as `counter` (0) and
-- `other` (10). Methods, setters, setter-only properties, and fields change the
-- bound copy in place without changing the host's original or the other value.
local function expect(actual, expected)
  assert(actual == expected, tostring(actual) .. " ~= " .. tostring(expected))
end

expect(counter.count, 0)
expect(counter:increment(), 1)
expect(counter:increment(), 2)
expect(counter.value, nil)
counter.value = 7
expect(counter.count, 7)
counter.count = 10
expect(counter.count, 10)
counter:increment()
expect(counter.count, 11)
counter.bonus = 5
expect(counter.bonus, 5)
expect(other.count, 10)
expect(other.bonus, 0)
other.count = 4
expect(other.count, 4)
expect(counter.count, 11)
return counter.count
