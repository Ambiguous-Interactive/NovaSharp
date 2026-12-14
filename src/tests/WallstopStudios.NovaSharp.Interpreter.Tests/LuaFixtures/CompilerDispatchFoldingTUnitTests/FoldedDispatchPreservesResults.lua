-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/CompilerDispatchFoldingTUnitTests.cs
-- @test: CompilerDispatchFoldingTUnitTests.FoldedDispatchPreservesResults
local function three() return 1, 2, 3 end
local function none() end
local out = {}
out[#out + 1] = (three() or 0)
out[#out + 1] = tostring(true and three())
out[#out + 1] = (false or three())
out[#out + 1] = tostring(none() or 'fallback')
local hits = 0
for i = 1, 10 do
  if i % 3 == 0 then
    hits = hits + i
  end
end
out[#out + 1] = hits
local value = 2
if value > 1 then value = value * 10 end
out[#out + 1] = value
local summary = table.concat(out, '|')
print(summary)
return summary
