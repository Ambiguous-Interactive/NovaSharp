-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local function same(expected, actual, label)
    assert(type(actual) == "boolean", label .. ": expected a boolean, got " .. type(actual))
    assert(actual == expected, label .. ": wrong comparison result")
end

-- Built-in results in value position.
local one, two = 1, 2
same(true, one < two, "number <")
same(false, two < one, "number < false")
same(true, one <= one, "number <=")
same(false, two <= one, "number <= false")
same(true, two > one, "number >")
same(true, two >= two, "number >=")
same(false, one >= two, "number >= false")
same(true, one == 1, "number ==")
same(true, one ~= two, "number ~=")
same(true, "a" < "b", "string <")
same(true, "b" <= "b", "string <=")
same(false, "b" <= "a", "string <= false")
same(true, "x" == "x", "string ==")
local t = {}
same(true, t == t, "identity ==")
same(false, t == {}, "distinct tables ==")
same(false, one == "1", "mixed types ==")
same(true, nil == nil, "nil ==")
same(false, nil == false, "nil == false")

-- Branch, negation, short-circuit, and loop-condition positions.
local hits = 0
if one < two then hits = hits + 1 end
if not (two <= one) then hits = hits + 1 end
if one == 1 and "a" < "b" then hits = hits + 1 end
if two < one or one >= 1 then hits = hits + 1 end
while hits < 6 and hits >= 4 do hits = hits + 1 end
same(true, hits == 6, "branch count")
same(false, not (one < two), "not <")
same(true, (two < one) == false, "comparison of comparisons")
local evens = 0
for i = 1, 10 do
    if i % 2 == 0 and i <= 6 then evens = evens + 1 end
end
same(true, evens == 3, "loop comparisons")

-- Metamethod results are still coerced to booleans.
local truthyMeta = {
    __lt = function() return {} end,
    __le = function() return 0 end,
    __eq = function() return "yes" end,
}
local a, b = setmetatable({}, truthyMeta), setmetatable({}, truthyMeta)
same(true, a < b, "__lt truthy")
same(true, a <= b, "__le truthy")
same(true, a == b, "__eq truthy")
same(false, a ~= b, "__eq truthy negated")

local falsyMeta = {
    __lt = function() return nil end,
    __le = function() return false end,
    __eq = function() return nil end,
}
local c, d = setmetatable({}, falsyMeta), setmetatable({}, falsyMeta)
same(false, c < d, "__lt nil")
same(false, c <= d, "__le false")
same(false, c == d, "__eq nil")
same(true, c ~= d, "__eq nil negated")
if c < d then
    error("__lt nil took the branch")
end
