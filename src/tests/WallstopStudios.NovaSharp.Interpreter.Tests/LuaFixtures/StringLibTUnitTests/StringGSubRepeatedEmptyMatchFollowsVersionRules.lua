-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
local a, ac = string.gsub('a', 'a*', 'X')
local b, bc = string.gsub('abc', 'a*', 'X')
local c, cc = string.gsub('aaa', 'a?', 'X')
print(a, ac)
print(b, bc)
print(c, cc)
return a, ac, b, bc, c, cc
