namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Execution
{
    using System;
    using System.Runtime.CompilerServices;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Execution.VM;
    using WallstopStudios.NovaSharp.Interpreter.Modules;

    internal sealed class NamedIndexCacheTUnitTests
    {
        [global::TUnit.Core.Test]
        public async Task CacheValidatesInstructionsTablesAndVersions()
        {
            Script script = new(LuaCompatibilityVersion.Lua54, CoreModulePresets.Complete);
            NamedIndexCache cache = new();
            Table first = new(script);
            first.Set("field", LuaValue.NewString("one"));
            Table second = new(script);
            second.Set("field", LuaValue.NewString("two"));

            LuaValue cached = LuaValue.NewString("cached");
            cache.Store(instructionIndex: 5, valueIndex: 0, first, in cached);
            await Assert
                .That(cache.TryGet(5, 0, first, out LuaValue hit))
                .IsTrue()
                .ConfigureAwait(false);
            await Assert.That(hit.String).IsEqualTo("cached").ConfigureAwait(false);
            await Assert.That(cache.TryGet(5, 1, first, out _)).IsFalse().ConfigureAwait(false);
            await Assert.That(cache.TryGet(5, 0, second, out _)).IsFalse().ConfigureAwait(false);

            cache.Store(instructionIndex: 69, valueIndex: 0, second, in cached);
            await Assert.That(cache.TryGet(5, 0, first, out _)).IsFalse().ConfigureAwait(false);
            await Assert
                .That(cache.TryGet(69, 0, second, out LuaValue replaced))
                .IsTrue()
                .ConfigureAwait(false);
            await Assert.That(replaced.String).IsEqualTo("cached").ConfigureAwait(false);

            cache.Store(instructionIndex: 5, valueIndex: 0, first, in cached);
            first.Set("field", LuaValue.NewString("changed"));
            await Assert.That(cache.TryGet(5, 0, first, out _)).IsFalse().ConfigureAwait(false);

            cache.Store(instructionIndex: 5, valueIndex: 0, first, in cached);
            cache.Clear();
            await Assert.That(cache.TryGet(5, 0, first, out _)).IsFalse().ConfigureAwait(false);

            cache.Store(7, 0, first, LuaValue.NewInteger(42));
            await Assert
                .That(cache.TryGet(7, 0, first, out LuaValue numeric))
                .IsTrue()
                .ConfigureAwait(false);
            await Assert.That(numeric.IsInteger).IsTrue().ConfigureAwait(false);
            await Assert.That(numeric.Number).IsEqualTo(42d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task CacheDoesNotRetainTablesOrReferenceValues()
        {
            Script script = new(LuaCompatibilityVersion.Lua54, CoreModulePresets.Complete);
            NamedIndexCache cache = new();

            StoreCachedReferencePairForTests(
                cache,
                script,
                out WeakReference weakTable,
                out WeakReference weakValue
            );

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            await Assert.That(weakTable.IsAlive).IsFalse().ConfigureAwait(false);
            await Assert.That(weakValue.IsAlive).IsFalse().ConfigureAwait(false);
            GC.KeepAlive(cache);
        }

        [global::TUnit.Core.Test]
        public async Task CacheInstancesRemainIndependent()
        {
            Script script = new(LuaCompatibilityVersion.Lua54, CoreModulePresets.Complete);
            Table table = new(script);
            NamedIndexCache first = new();
            NamedIndexCache second = new();

            first.Store(3, 0, table, LuaValue.NewInteger(1));
            second.Store(3, 0, table, LuaValue.NewInteger(2));

            await Assert
                .That(first.TryGet(3, 0, table, out LuaValue firstValue))
                .IsTrue()
                .ConfigureAwait(false);
            await Assert
                .That(second.TryGet(3, 0, table, out LuaValue secondValue))
                .IsTrue()
                .ConfigureAwait(false);
            await Assert.That(firstValue.Number).IsEqualTo(1d).ConfigureAwait(false);
            await Assert.That(secondValue.Number).IsEqualTo(2d).ConfigureAwait(false);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void StoreCachedReferencePairForTests(
            NamedIndexCache cache,
            Script script,
            out WeakReference weakTable,
            out WeakReference weakValue
        )
        {
            Table table = new(script);
            Table value = new(script);
            weakTable = new WeakReference(table);
            weakValue = new WeakReference(value);
            LuaValue cached = LuaValue.NewTable(value);
            cache.Store(1, 0, table, in cached);
        }
    }
}
