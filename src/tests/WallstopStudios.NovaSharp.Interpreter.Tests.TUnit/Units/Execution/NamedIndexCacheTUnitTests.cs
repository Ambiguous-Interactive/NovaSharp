namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Execution
{
    using System;
    using System.Globalization;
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
        public async Task CacheValidatesInstructionsTablesAndStructureVersions()
        {
            Script script = new(LuaCompatibilityVersion.Lua54, CoreModulePresets.Complete);
            NamedIndexCache cache = new();
            Table first = new(script);
            first.Set("field", LuaValue.NewString("one"));
            int firstNode = NodeOf(first, "field");

            cache.Store(5, 0, first, firstNode);
            await Assert
                .That(cache.TryGet(5, 0, first, out LuaValue hit))
                .IsTrue()
                .ConfigureAwait(false);
            await Assert.That(hit.String).IsEqualTo("one").ConfigureAwait(false);
            await Assert.That(cache.TryGet(5, 1, first, out _)).IsFalse().ConfigureAwait(false);

            // Choose a second table whose direct-mapped slot differs from first so the assertion
            // does not depend on process-wide ReferenceId spacing.
            int firstSlot = CacheSlot(5, 0, first);
            Table second;
            do
            {
                second = new Table(script);
                second.Set("field", LuaValue.NewString("two"));
            } while (CacheSlot(5, 0, second) == firstSlot);
            int secondNode = NodeOf(second, "field");
            await Assert.That(cache.TryGet(5, 0, second, out _)).IsFalse().ConfigureAwait(false);

            // One instruction site serves several tables in loops such as NBody.
            cache.Store(5, 0, second, secondNode);
            await Assert
                .That(cache.TryGet(5, 0, first, out LuaValue firstHit))
                .IsTrue()
                .ConfigureAwait(false);
            await Assert.That(firstHit.String).IsEqualTo("one").ConfigureAwait(false);
            await Assert
                .That(cache.TryGet(5, 0, second, out LuaValue secondHit))
                .IsTrue()
                .ConfigureAwait(false);
            await Assert.That(secondHit.String).IsEqualTo("two").ConfigureAwait(false);

            cache.Clear();
            await Assert.That(cache.TryGet(5, 0, first, out _)).IsFalse().ConfigureAwait(false);
            await Assert.That(cache.TryGet(5, 0, second, out _)).IsFalse().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task CacheReadsLiveValuesAndInvalidatesOnStructureChanges()
        {
            Script script = new(LuaCompatibilityVersion.Lua54, CoreModulePresets.Complete);
            NamedIndexCache cache = new();
            Table table = new(script);
            table.Set("field", LuaValue.NewString("one"));
            int node = NodeOf(table, "field");
            cache.Store(7, 0, table, node);

            table.Set("field", LuaValue.NewString("changed"));
            await Assert
                .That(cache.TryGet(7, 0, table, out LuaValue updated))
                .IsTrue()
                .ConfigureAwait(false);
            await Assert.That(updated.String).IsEqualTo("changed").ConfigureAwait(false);

            table.Set("field", LuaValue.NewInteger(42));
            await Assert
                .That(cache.TryGet(7, 0, table, out LuaValue numeric))
                .IsTrue()
                .ConfigureAwait(false);
            await Assert.That(numeric.IsInteger).IsTrue().ConfigureAwait(false);
            await Assert.That(numeric.Number).IsEqualTo(42d).ConfigureAwait(false);

            table.Set("field", LuaValue.Nil);
            await Assert.That(cache.TryGet(7, 0, table, out _)).IsFalse().ConfigureAwait(false);

            table.Set("field", LuaValue.NewString("restored"));
            long structureBeforeResize = table.StructureVersion;
            for (int i = 0; i < 64; i++)
            {
                table.Set(
                    "extra_" + i.ToString(CultureInfo.InvariantCulture),
                    LuaValue.NewInteger(i)
                );
            }

            await Assert
                .That(table.StructureVersion)
                .IsNotEqualTo(structureBeforeResize)
                .ConfigureAwait(false);
            await Assert.That(cache.TryGet(7, 0, table, out _)).IsFalse().ConfigureAwait(false);

            await Assert.That(table.Remove("field")).IsTrue().ConfigureAwait(false);
            await Assert
                .That(table.TryFindStringNode("field", out _))
                .IsFalse()
                .ConfigureAwait(false);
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
            table.Set("field", LuaValue.NewInteger(1));
            int node = NodeOf(table, "field");
            NamedIndexCache first = new();
            NamedIndexCache second = new();

            first.Store(3, 0, table, node);
            second.Store(3, 0, table, node);
            table.Set("field", LuaValue.NewInteger(2));

            await Assert
                .That(first.TryGet(3, 0, table, out LuaValue firstValue))
                .IsTrue()
                .ConfigureAwait(false);
            await Assert
                .That(second.TryGet(3, 0, table, out LuaValue secondValue))
                .IsTrue()
                .ConfigureAwait(false);
            await Assert.That(firstValue.Number).IsEqualTo(2d).ConfigureAwait(false);
            await Assert.That(secondValue.Number).IsEqualTo(2d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task CacheNodeLookupTracksStructureVersion()
        {
            Script script = new(LuaCompatibilityVersion.Lua54, CoreModulePresets.Complete);
            NamedIndexCache cache = new();
            Table table = new(script);
            table.Set("field", LuaValue.NewInteger(1));
            int node = NodeOf(table, "field");

            cache.Store(9, 0, table, node);
            await Assert
                .That(cache.TryGetNode(9, 0, table, out int cachedNode))
                .IsTrue()
                .ConfigureAwait(false);
            await Assert.That(cachedNode).IsEqualTo(node).ConfigureAwait(false);

            table.Set("field", LuaValue.NewInteger(2));
            await Assert
                .That(cache.TryGetNode(9, 0, table, out int refreshedNode))
                .IsTrue()
                .ConfigureAwait(false);
            await Assert.That(refreshedNode).IsEqualTo(node).ConfigureAwait(false);

            await Assert.That(table.Remove("field")).IsTrue().ConfigureAwait(false);
            await Assert.That(cache.TryGetNode(9, 0, table, out _)).IsFalse().ConfigureAwait(false);
        }

        private static int CacheSlot(int instructionIndex, int valueIndex, Table table)
        {
            uint hash =
                ((uint)instructionIndex * 397u)
                ^ ((uint)valueIndex * 17u)
                ^ ((uint)table.ReferenceId * 31u);
            return (int)(hash & 511u);
        }

        private static int NodeOf(Table table, string key)
        {
            if (!table.TryFindStringNode(key, out int node))
            {
                throw new InvalidOperationException($"Expected table node for '{key}'.");
            }

            return node;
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
            table.Set("field", LuaValue.NewTable(value));
            int node = NodeOf(table, "field");
            weakTable = new WeakReference(table);
            weakValue = new WeakReference(value);
            cache.Store(1, 0, table, node);
        }
    }
}
