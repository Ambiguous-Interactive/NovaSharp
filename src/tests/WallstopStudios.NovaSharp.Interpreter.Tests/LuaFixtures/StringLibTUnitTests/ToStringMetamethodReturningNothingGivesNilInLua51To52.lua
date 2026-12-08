-- @lua-versions: 5.1, 5.2
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/StringLibTUnitTests.cs:258
-- @test: StringLibTUnitTests.ToStringMetamethodReturningNothingGivesNilInLua51To52
-- Compatibility notes: Test targets Lua 5.1
t = {}
				mt = {}
				a = nil
				function mt.__tostring () a = 'yup' end
				setmetatable(t, mt)
				local s = tostring(t)
				print(s, a)
				return s, a
