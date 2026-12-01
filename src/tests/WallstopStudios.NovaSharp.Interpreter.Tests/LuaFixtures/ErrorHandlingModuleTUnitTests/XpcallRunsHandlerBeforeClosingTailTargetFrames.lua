-- @lua-versions: 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/ErrorHandlingModuleTUnitTests.cs:1174
-- @test: ErrorHandlingModuleTUnitTests.XpcallRunsHandlerBeforeClosingTailTargetFrames
-- Compatibility notes: Test targets Lua 5.4+; Lua 5.4+: close attribute
local log = {}
                local value = setmetatable({}, { __tostring = function()
                    local guard <close> = setmetatable({}, {
                        __close = function() log[#log + 1] = 'close' end
                    })
                    error('boom')
                end })
                local ok, err = xpcall(tostring, function(e)
                    log[#log + 1] = 'handler'
                    return 'handled'
                end, value)
                print(ok, err, log[1], log[2])
                return ok, err, log[1], log[2]
