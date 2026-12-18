-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/LoadModuleTUnitTests.cs:375
-- @test: LoadModuleTUnitTests.RequireAllowsDeepLoadedLookupChain
local loaded = debug.getregistry()._LOADED
local remaining = 30
setmetatable(loaded, {
    __index = function(_, key)
        if remaining > 0 then
            remaining = remaining - 1
            return require('chain' .. remaining)
        end
        return 'ok'
    end,
})
local result = require('chain30')
assert(result == 'ok', 'deep require chain failed: ' .. tostring(result))
return result
