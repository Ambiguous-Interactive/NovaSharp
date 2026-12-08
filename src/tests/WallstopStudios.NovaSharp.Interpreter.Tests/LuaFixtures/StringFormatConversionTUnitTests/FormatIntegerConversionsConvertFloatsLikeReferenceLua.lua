-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/StringFormatConversionTUnitTests.cs:151
-- @test: StringFormatConversionTUnitTests.FormatIntegerConversionsConvertFloatsLikeReferenceLua
local function convert(cases)
  local out = {}
  for _, case in ipairs(cases) do
    local ok, value = pcall(string.format, case[1], case[2])
    out[#out + 1] = ok and value or (value:gsub("'string%.format'", "'format'"):gsub("'%?'", "'format'"))
  end
  return table.concat(out, ' | ')
end
local summary = convert({ { '%d', -3.7 }, { '%u', 3.7 }, { '%x', 255.9 }, { '%5.3o', 8 } })
print(summary)
-- Before Lua 5.3 these are C casts whose result depends on the CPU and the width of long, so they are returned, not printed.
return summary .. ' || ' .. convert({ { '%d', 2 ^ 63 }, { '%d', -2 ^ 63 }, { '%x', 2 ^ 63 }, { '%x', 2 ^ 64 }, { '%x', -3.7 },
  { '%o', 0 / 0 } })
