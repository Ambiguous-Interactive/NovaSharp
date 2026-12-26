namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Modules
{
    using System;
    using System.Globalization;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.CoreLib;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    internal sealed class TableIteratorsModuleTUnitTests
    {
        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RegisteredTableIteratorsUseArgumentViews(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);

            foreach (string name in new[] { "next", "pairs", "ipairs" })
            {
                LuaValue callback = script.Globals.Get(name);
                await Assert
                    .That(callback.Type)
                    .IsEqualTo(DataType.ClrFunction)
                    .ConfigureAwait(false);
                await Assert
                    .That(callback.Callback.HasArgumentViewCallback)
                    .IsTrue()
                    .Because($"{name} should use stack-only arguments")
                    .ConfigureAwait(false);
            }

            LuaValue table = LuaValue.NewTable(script);
            LuaValue pairsIterator = script.Call(script.Globals.Get("pairs"), table).Tuple[0];
            LuaValue ipairsIterator = script.Call(script.Globals.Get("ipairs"), table).Tuple[0];
            await Assert
                .That(pairsIterator.Callback.HasArgumentViewCallback)
                .IsTrue()
                .ConfigureAwait(false);
            await Assert
                .That(ipairsIterator.Callback.HasArgumentViewCallback)
                .IsTrue()
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task NextCallsUseStackOnlyArgumentsWithoutWrapperAllocations(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                makeTable = function(n)
                    local t = {}
                    for i = 1, n do t[i] = i end
                    return t
                end
                prober = function(t, n)
                    local key = nil
                    for i = 1, n do
                        key = next(t, key)
                        if key == nil then key = nil end
                    end
                end
                "
            );
            const int callsPerProbe = 1000;
            LuaValue table = script.Call(
                script.Globals.Get("makeTable"),
                LuaValue.FromNumber(callsPerProbe)
            );
            LuaValue prober = script.Globals.Get("prober");
            for (int i = 0; i < 20; i++)
            {
                script.Call(prober, table, LuaValue.FromNumber(callsPerProbe));
            }

            long before = GC.GetAllocatedBytesForCurrentThread();
            script.Call(prober, table, LuaValue.FromNumber(callsPerProbe));
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            await Assert
                .That(allocated / (double)callsPerProbe)
                .IsLessThan(32.0)
                .Because(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"next should reuse its traversal tuple and avoid legacy CallbackArguments wrappers; measured {allocated} B"
                    )
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task DirectNextCallsCopyBorrowedTraversalPairs(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue next = script.Globals.Get("next");
            LuaValue table = LuaValue.NewTable(script);
            table.Table.Set(1, LuaValue.NewNumber(10));
            table.Table.Set(2, LuaValue.NewNumber(20));

            LuaValue first = script.Call(next, table);
            LuaValue second = script.Call(next, table, first.Tuple[0]);

            await Assert.That(first.Tuple[0].Number).IsEqualTo(1).ConfigureAwait(false);
            await Assert.That(first.Tuple[1].Number).IsEqualTo(10).ConfigureAwait(false);
            await Assert.That(second.Tuple[0].Number).IsEqualTo(2).ConfigureAwait(false);
            await Assert.That(second.Tuple[1].Number).IsEqualTo(20).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task NextReturnsKeyValuePairsAndRejectsInvalidKeys(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local values = { first = 1 }
                local key, value = next(values)
                local key2, value2 = next(values, key)
                local invalidOk, invalidError = pcall(next, values, 'missing')
                return key, value, key2, value2, invalidOk, invalidError
                "
            );

            LuaValue[] values = result.Tuple;
            await Assert.That(values[0].Type).IsEqualTo(DataType.String).ConfigureAwait(false);
            await Assert.That(values[0].String).IsEqualTo("first").ConfigureAwait(false);
            await Assert.That(values[1].Number).IsEqualTo(1).ConfigureAwait(false);
            await Assert.That(values[2].IsNil).IsTrue().ConfigureAwait(false);
            await Assert.That(values[3].IsNil).IsTrue().ConfigureAwait(false);
            await Assert.That(values[4].Boolean).IsFalse().ConfigureAwait(false);
            await Assert
                .That(values[5].String)
                .Contains("invalid key to 'next'")
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task NextTraversalRemainsStableAcrossNestedCalls(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);

            LuaValue result = script.DoString(
                @"
                local values = { alpha = 10, beta = 20, gamma = 30 }
                local seen = {}
                local count = 0
                local sum = 0
                local key = nil
                while true do
                    local nextKey, nextValue = next(values, key)
                    if nextKey == nil then
                        break
                    end
                    if seen[nextKey] then
                        return -1, 0, 0, false, false
                    end
                    seen[nextKey] = true
                    count = count + 1
                    sum = sum + nextValue
                    local probeKey, probeValue = next(values)
                    if probeKey == nil or probeValue == nil then
                        return -2, 0, 0, false, false
                    end
                    key = nextKey
                end
                local pairsSum = 0
                for _, value in pairs(values) do
                    pairsSum = pairsSum + value
                end
                local firstKey, firstValue = next(values)
                return count, sum, pairsSum, firstKey ~= nil, firstValue ~= nil
                "
            );

            await Assert.That(result.Tuple[0].Number).IsEqualTo(3d).ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Number).IsEqualTo(60d).ConfigureAwait(false);
            await Assert.That(result.Tuple[2].Number).IsEqualTo(60d).ConfigureAwait(false);
            await Assert.That(result.Tuple[3].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[4].Boolean).IsTrue().ConfigureAwait(false);
        }
    }
}
