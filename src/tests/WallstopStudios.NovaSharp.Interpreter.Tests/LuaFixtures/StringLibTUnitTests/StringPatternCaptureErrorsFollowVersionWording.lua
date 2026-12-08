-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
print(select(2, pcall(string.gsub, 'a', 'a', '%9')))
print(select(2, pcall(string.match, 'a', '%1')))
return select(2, pcall(string.gsub, 'a', 'a', '%9'))
