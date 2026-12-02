-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/LoadModuleTUnitTests.cs:53
-- @test: LoadModuleTUnitTests.RequireReportsNativeFunctionMetadata
local info = debug.getinfo(require, 'S')
                assert(info.what == 'C', 'require should report C metadata')
                assert(info.source == '=[C]', 'require source should be [C]')
                assert(info.short_src == '[C]', 'require short source should be [C]')
                assert(info.linedefined == -1, 'require should have no definition line')
                assert(info.lastlinedefined == -1, 'require should have no end line')
                return info
