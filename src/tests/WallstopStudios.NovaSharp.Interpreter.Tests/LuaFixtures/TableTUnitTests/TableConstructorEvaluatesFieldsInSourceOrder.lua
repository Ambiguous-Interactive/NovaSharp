-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/TableTUnitTests.cs:48
-- @test: TableTUnitTests.TableConstructorEvaluatesFieldsInSourceOrder
local log = {}
local function f(n) log[#log + 1] = n return n end
local function multi() return 1, 2, 3 end
local t = { f('a'), x = f('b'), f('c'), [f('k')] = f('v') }
local trailing = { multi(), x = 9 }
local expanded = { f('d'), multi() }
local overwritten = { 'y', [1] = 'x' }
local keyedFirst = { [1] = 'x', 'y' }
local middle = { 'a', [2] = 'x', 'b' }
local mixed = { f('e'), [f(3)] = f('x'), f('f') }
local function none() end
local ok = pcall(function() local _ = { 'pending', [none()] = 1 } end)
local after = pcall(function() return 42 end)
local summary = table.concat(log, ' ')
    .. '|' .. tostring(t.x) .. tostring(t.k) .. t[1] .. t[2]
    .. '|' .. tostring(trailing[1]) .. tostring(trailing[2]) .. tostring(trailing.x)
    .. '|' .. #expanded .. expanded[1] .. expanded[2] .. expanded[3] .. expanded[4]
    .. '|' .. overwritten[1] .. keyedFirst[1] .. middle[1] .. middle[2]
    .. '|' .. mixed[1] .. mixed[2] .. mixed[3]
    .. '|' .. tostring(ok) .. tostring(after)
print(summary)
return summary
