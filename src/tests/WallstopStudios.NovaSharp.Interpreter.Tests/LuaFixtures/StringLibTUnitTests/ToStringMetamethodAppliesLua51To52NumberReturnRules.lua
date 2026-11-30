-- @lua-versions: 5.1, 5.2
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/StringLibTUnitTests.cs:367
-- @test: StringLibTUnitTests.ToStringMetamethodAppliesLua51To52NumberReturnRules
-- Compatibility notes: Test targets Lua 5.1
t = {}
				mt = {}
				function mt.__tostring () return 42 end
				setmetatable(t, mt)
                local value = tostring(t)
                print(value)
                return value
