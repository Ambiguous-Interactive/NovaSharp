-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoStdHandleUserDataTUnitTests.cs:71
-- @test: IoStdHandleUserDataTUnitTests.StdHandlesResolveOnFirstAccess
local stdin, stdout, stderr = io.stdin, io.stdout, io.stderr
                return stdin == io.stdin,
                    stdout == io.stdout,
                    stderr == io.stderr,
                    stdin ~= stdout and stdout ~= stderr and stdin ~= stderr,
                    io.input() == stdin,
                    io.output() == stdout
