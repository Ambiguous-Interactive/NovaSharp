-- @lua-versions: 5.3, 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Spec/StringPackModuleTUnitTests.cs:624
-- @test: StringPackModuleTUnitTests.UnpackWideIntegerFieldsEnforceExtensionBytes
-- Compatibility notes: Test targets Lua 5.3+; Lua 5.3+: string.unpack (5.3+)
local ff8 = string.rep(string.char(255), 8)
                local z8 = string.rep(string.char(0), 8)

                local function rejected(spec, data)
                    return not pcall(string.unpack, spec, data)
                end

                return string.unpack('I16', ff8 .. z8),
                    string.unpack('i16', ff8 .. ff8),
                    rejected('i16', ff8 .. z8),
                    rejected('I16', ff8 .. ff8),
                    rejected('I16', ff8 .. z8:sub(2) .. string.char(1))
