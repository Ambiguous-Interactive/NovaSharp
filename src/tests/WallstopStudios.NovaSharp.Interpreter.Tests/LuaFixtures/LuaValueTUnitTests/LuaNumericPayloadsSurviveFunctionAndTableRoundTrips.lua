-- @lua-versions: 5.3, 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/LuaValueTUnitTests.cs:78
-- @test: LuaValueTUnitTests.LuaNumericPayloadsSurviveFunctionAndTableRoundTrips
-- Compatibility notes: Test targets Lua 5.3+; Lua 5.3+: math.type (5.3+); Lua 5.3+: math.maxinteger (5.3+); Lua 5.3+: math.mininteger (5.3+)
local values = {
                math.maxinteger,
                math.mininteger,
                0,
                -1,
                1.5,
                -0.0,
                math.huge,
                -math.huge,
            }

            local function identity(value)
                return value
            end

            for index = 1, #values do
                local original = values[index]
                local copied = identity(original)
                assert(copied == original, "identity changed value at " .. index)
                assert(math.type(copied) == math.type(original), "identity changed subtype at " .. index)

                local stored = { copied }
                assert(stored[1] == copied, "table changed value at " .. index)
                assert(math.type(stored[1]) == math.type(copied), "table changed subtype at " .. index)
            end

            assert(1 / -0.0 == -math.huge, "negative zero")
            local nan = 0 / 0
            assert(nan ~= nan, "nan")

            local function add(a, b)
                return a + b
            end

            assert(math.type(add(math.maxinteger, 0)) == "integer")
            assert(math.type(add(math.maxinteger, 0.0)) == "float")
            assert(add(math.maxinteger, -math.maxinteger) == 0)
            return "ok"
