-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoModuleTUnitTests.cs:180
-- @test: IoModuleTUnitTests.DetachedFileMethodsTakeTheFileFromArgumentOne
local file = assert(io.tmpfile())
local write = file.write
local seek = file.seek
local read = file.read
local flush = file.flush
local close = file.close

local ok, unbound = pcall(write, 'alpha\n')
write(file, 'alpha\n')
assert(flush(file) == true)
assert(seek(file, 'set', 0) == 0)
local detached = read(file, '*l')
assert(seek(file, 'set', 0) == 0)
local colon = file:read('*l')
assert(close(file) == true)
print(detached, colon, ok, string.match(unbound, '%(([^()]*)%)$'))
return detached, colon, ok, unbound
