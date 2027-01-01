-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:189
-- @test: WeakTableTUnitTests.WeakModesSupportNulBytesAndCollectiblePayloads
local function count(t)
                    local total = 0
                    for _ in pairs(t) do
                        total = total + 1
                    end
                    return total
                end

                local nul = setmetatable({}, { __mode = string.char(0) .. 'v' })
                do
                    local value = {}
                    nul[1] = value
                end
                collectgarbage('collect')
                collectgarbage('collect')
                print(nul[1] ~= nil)

                local nulKey = setmetatable({}, { __mode = 'v' .. string.char(0) .. 'k' })
                local keptKey = {}
                do
                    local deadKey = {}
                    nulKey[deadKey] = 1
                    nulKey[keptKey] = 'kept'
                end
                collectgarbage('collect')
                collectgarbage('collect')
                print(nulKey[keptKey], count(nulKey))

                local kv = setmetatable({}, { __mode = 'kv' })
                local strongKey = {}
                local strongValue = {}
                local function storeKv(target, key, value)
                    local weakKey = {}
                    local weakValue = {}
                    target[key] = weakValue
                    target[weakKey] = value
                end
                storeKv(kv, strongKey, strongValue)
                collectgarbage('collect')
                collectgarbage('collect')
                local kvFirstNil = kv[strongKey] == nil
                local kvFirstCount = count(kv)
                print(kvFirstNil, kvFirstCount)
                kv[strongKey] = strongValue
                collectgarbage('collect')
                collectgarbage('collect')
                local kvBothAlive = kv[strongKey] == strongValue
                local kvBothCount = count(kv)
                print(kvBothAlive, kvBothCount)
                strongKey = nil
                strongValue = nil
                collectgarbage('collect')
                collectgarbage('collect')
                local kvCollectedCount = count(kv)
                print(kvCollectedCount)

                local closures = setmetatable({}, { __mode = 'v' })
                local keptClosure = function()
                    return 'kept'
                end
                local function storeClosure()
                    local deadClosure = function()
                        return 'dead'
                    end
                    closures[1] = deadClosure
                    closures[2] = keptClosure
                end
                storeClosure()
                collectgarbage('collect')
                collectgarbage('collect')
                print(closures[1] == nil, closures[2] == keptClosure)

                local threads = setmetatable({}, { __mode = 'v' })
                local keptThread = coroutine.create(function() end)
                local function storeThread()
                    local deadThread = coroutine.create(function() end)
                    threads[1] = deadThread
                    threads[2] = keptThread
                end
                storeThread()
                collectgarbage('collect')
                collectgarbage('collect')
                print(threads[1] == nil, threads[2] == keptThread)

                local outcome = nul[1] ~= nil
                    and nulKey[keptKey] == 'kept'
                    and count(nulKey) == 2
                    and kvFirstNil
                    and kvFirstCount == 0
                    and kvBothAlive
                    and kvBothCount == 1
                    and kvCollectedCount == 0
                    and closures[1] == nil
                    and closures[2] == keptClosure
                    and threads[1] == nil
                    and threads[2] == keptThread
                    and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
