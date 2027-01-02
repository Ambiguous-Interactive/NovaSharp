-- @lua-versions: 5.4+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/StringFormatConversionTUnitTests.cs:269
-- @test: StringFormatConversionTUnitTests.FormatPointerConversionMatchesLua54
local function shape(s)
  return (s:gsub('^0x%x+$', 'ADDR'):gsub('^%x%x%x%x%x%x%x%x%x*$', 'ADDR'))
end
local function pointer(v) return string.format('%p', v) end
local t = {}
local t2 = {}
local f = function() end
local co = coroutine.create(function() end)
local s = 'abc'
local u = io.stdout
local rawT = pointer(t)
local rawT2 = pointer(t2)
local paddedLeft = string.format('%99p', t2)
local paddedRight = string.format('%-99p', t2)
local padOk = #paddedLeft == 99 and #paddedRight == 99
  and paddedLeft:sub(-#rawT2) == rawT2
  and paddedRight:sub(1, #rawT2) == rawT2
  and paddedLeft:sub(1, 1) == ' '
  and paddedRight:sub(-1) == ' '
local tight = string.format('%1p', t2) == rawT2
local shortA = string.sub('abcdef', 1, 3)
local shortB = string.sub('abcdef', 1, 3)
local longA = string.rep('x', 41)
local longB = string.rep('x', 41)
local shortMbA = string.rep('é', 20)
local shortMbB = string.rep('é', 20)
local longMbA = string.rep('é', 21)
local longMbB = string.rep('é', 21)
local keep = string.sub('abcdef', 1, 3)
local drop = string.sub('abcdef', 1, 3)
local keepPointer = pointer(keep)
local dropPointer = pointer(drop)
drop = nil
assert(drop == nil)
collectgarbage()
local unobservedKeep = string.sub('abcdef', 1, 3)
local observedTemp = pointer(string.sub('abcdef', 1, 3))
collectgarbage()
local weakStability = pointer(keep) == keepPointer
  and keepPointer == dropPointer
  and pointer(unobservedKeep) == observedTemp
local longSub = string.sub(longA, 1, #longA)
local lowerSame = string.lower(longA)
local upperSame = string.upper(longA)
local gsubSame, gsubSameCount = string.gsub(longA, 'y', 'z')
local gsubChanged, gsubCount = string.gsub(longA, 'x', 'x')
local gsubFnNil, fnNilCount = string.gsub(longA, 'x', function() return nil end)
local gsubFnFalse, fnFalseCount = string.gsub(longA, 'x', function() return false end)
local gsubFnString, fnStringCount = string.gsub(longA, 'x', function() return 'y' end)
local gsubTableNil, tableNilCount = string.gsub(longA, 'x', {})
local gsubTableFalse, tableFalseCount = string.gsub(longA, 'x', { x = false })
local gsubTableString, tableStringCount = string.gsub(longA, 'x', { x = 'y' })
local gsubShortSame = string.gsub(shortA, 'z', 'q')
local gsubShortChanged = string.gsub(shortA, 'a', 'x')
local matchedLong = string.match(longA, '^(x+)$')
local matchedShort = string.match(shortA, '^(abc)$')
local identityRules = pointer(shortA) == pointer(shortB)
  and pointer(shortA) == pointer('abc')
  and pointer('') == pointer(string.sub('abc', 1, 0))
  and pointer('') ~= '(null)'
  and pointer(string.sub(shortA, 1, #shortA)) == pointer(shortA)
  and pointer(longA) == pointer(longA)
  and pointer(longA) ~= pointer(longB)
  and pointer(longSub) ~= pointer(longA)
  and pointer(lowerSame) ~= pointer(longA)
  and pointer(upperSame) ~= pointer(longA)
  and pointer(lowerSame) ~= pointer(upperSame)
  and gsubSameCount == 0
  and pointer(gsubSame) == pointer(longA)
  and gsubCount == #longA
  and pointer(gsubChanged) ~= pointer(longA)
  and fnNilCount == #longA
  and pointer(gsubFnNil) == pointer(longA)
  and fnFalseCount == #longA
  and pointer(gsubFnFalse) == pointer(longA)
  and fnStringCount == #longA
  and pointer(gsubFnString) ~= pointer(longA)
  and tableNilCount == #longA
  and pointer(gsubTableNil) == pointer(longA)
  and tableFalseCount == #longA
  and pointer(gsubTableFalse) == pointer(longA)
  and tableStringCount == #longA
  and pointer(gsubTableString) ~= pointer(longA)
  and pointer(gsubShortSame) == pointer(shortA)
  and pointer(gsubShortChanged) == pointer('xbc')
  and pointer(matchedLong) ~= pointer(longA)
  and pointer(matchedShort) == pointer(shortA)
  and pointer(shortMbA) == pointer(shortMbB)
  and pointer(longMbA) ~= pointer(longMbB)
  and weakStability
  and #string.format('%20p', string.rep('x', 40)) == 20
local stable = pointer(t) == rawT and pointer(f) == pointer(f)
  and pointer(co) == pointer(co) and pointer(s) == pointer(s)
  and pointer(u) == pointer(u)
local distinct = rawT ~= rawT2
local tostringMatches = rawT == tostring(t):match('^table: (.+)$')
  and pointer(f) == tostring(f):match('^function: (.+)$')
  and pointer(co) == tostring(co):match('^thread: (.+)$')
local protected = setmetatable({}, { __tostring = function() error('called') end })
local ignoresTostring = pointer(protected) == pointer(protected)
local nulls = string.format('%p|%p|%p|%p|%p', nil, true, false, 1, 1.5)
local paddedNull = string.format('[%8p][%-8p]', nil, nil)
local invalid = {}
for _, spec in ipairs({ '%.3p', '%010p', '%+p', '% p', '%#p', '%5.2p', '%100p' }) do
  local ok, message = pcall(string.format, spec, 1)
  invalid[#invalid + 1] = ok and 'accepted' or message
end
local summary = table.concat({
  nulls,
  paddedNull,
  shape(rawT),
  shape(pointer(f)),
  shape(pointer(co)),
  shape(pointer(s)),
  shape(pointer(u)),
  tostring(stable),
  tostring(distinct),
  tostring(tostringMatches),
  tostring(ignoresTostring),
  tostring(padOk),
  tostring(tight),
  tostring(identityRules),
}, ';') .. ';' .. table.concat(invalid, '|')
print(summary)
return summary, rawT
