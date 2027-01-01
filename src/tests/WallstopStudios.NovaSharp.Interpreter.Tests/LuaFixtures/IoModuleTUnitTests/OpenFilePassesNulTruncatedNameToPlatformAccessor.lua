-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoModuleTUnitTests.cs:538
-- @test: IoModuleTUnitTests.OpenFilePassesNulTruncatedNameToPlatformAccessor
local base = os.tmpname()
os.remove(base)
local f = assert(io.open(base .. '\0suffix', 'w'))
f:write('nul payload')
f:close()
local reader = assert(io.open(base, 'rb'))
local content = reader:read('*a')
reader:close()
os.remove(base)
print(content)
return base, content
