namespace WallstopStudios.NovaSharp.Interpreter.DataTypes
{
    using System;
    using System.Collections.Generic;
    using WallstopStudios.NovaSharp.Interpreter.Execution.VM;

    /// <summary>
    /// Tracks tables that have a metatable so Lua-visible collections can refresh weak-table modes
    /// before the host collector runs and sweep collected entries afterward. The registry stores
    /// only weak references and prunes dead entries while registering new tables so it never
    /// extends a table's lifetime or grows without bound.
    /// </summary>
    internal static class WeakTableRegistry
    {
        private const int PruneInterval = 64;

        /// Serializes weak-table storage mutations, mode migration, and foreign-thread sweeps.
        internal static readonly object WeakOperationSync = new object();

        private static readonly object Sync = new object();
        private static readonly List<WeakReference<Table>> RegisteredTables =
            new List<WeakReference<Table>>();
        private static int RegistrationsSincePrune;

        /// Registers a table that has a metatable for mode refresh and sweeping.
        internal static void Register(Table table)
        {
            if (table == null || table.WeakRegistryRegistered)
            {
                return;
            }

            lock (Sync)
            {
                if (table.WeakRegistryRegistered)
                {
                    return;
                }

                table.WeakRegistryRegistered = true;
                RegisteredTables.Add(new WeakReference<Table>(table));
                RegistrationsSincePrune++;
                if (RegistrationsSincePrune >= PruneInterval)
                {
                    PruneDeadRegistrationsLocked();
                    RegistrationsSincePrune = 0;
                }
            }
        }

        /// Refreshes weak modes before a host-wide collection. Tables owned by the collecting
        /// script or by idle scripts are safe to migrate on this thread; tables whose owner is
        /// active on another thread are deferred until that owner reaches a safe point.
        internal static void PrepareForCollection(Script script)
        {
            if (script == null)
            {
                return;
            }

            lock (Sync)
            {
                PruneDeadRegistrationsLocked();
                for (int i = 0; i < RegisteredTables.Count; i++)
                {
                    if (RegisteredTables[i].TryGetTarget(out Table table))
                    {
                        TryRefreshTableSafely(table);
                    }
                }
            }
        }

        /// Sweeps collected weak entries for all tables after a host-wide collection. Foreign
        /// scripts' tables only drop collected weak storage under the weak-operation lock; their
        /// owner-script cache bookkeeping is left alone until the owner collects.
        internal static void SweepAfterCollection(Script script)
        {
            lock (Sync)
            {
                PruneDeadRegistrationsLocked();
                for (int i = 0; i < RegisteredTables.Count; i++)
                {
                    if (RegisteredTables[i].TryGetTarget(out Table table))
                    {
                        table.SweepWeakEntries(ReferenceEquals(table.OwnerScript, script));
                    }
                }
            }
        }

        /// Refreshes every table whose metatable is the supplied table after its mode field changes.
        internal static void RefreshTablesUsingMetatable(Table metaTable)
        {
            if (metaTable == null)
            {
                return;
            }

            lock (Sync)
            {
                for (int i = 0; i < RegisteredTables.Count; i++)
                {
                    if (
                        RegisteredTables[i].TryGetTarget(out Table table)
                        && ReferenceEquals(table.MetaTable, metaTable)
                    )
                    {
                        TryRefreshTableSafely(table);
                    }
                }
            }
        }

        private static void TryRefreshTableSafely(Table table)
        {
            Script owner = table.OwnerScript;
            if (
                table.HasWeakStorage
                || owner == null
                || owner.MainProcessor.IsOwnedByCurrentThread()
            )
            {
                table.RefreshWeakMode();
                return;
            }

            Processor processor = owner.MainProcessor;
            if (!processor.TryBeginExclusiveIdle())
            {
                return;
            }

            try
            {
                table.RefreshWeakMode();
            }
            finally
            {
                processor.EndExclusiveIdle();
            }
        }

        /// Gets the number of live table registrations for tests.
        internal static int GetRegisteredTableCountForTests()
        {
            lock (Sync)
            {
                int count = 0;
                for (int i = 0; i < RegisteredTables.Count; i++)
                {
                    if (RegisteredTables[i].TryGetTarget(out _))
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        /// Gets the number of stored registration slots, including dead weak references, for tests.
        internal static int GetRegisteredSlotCountForTests()
        {
            lock (Sync)
            {
                return RegisteredTables.Count;
            }
        }

        private static void PruneDeadRegistrationsLocked()
        {
            int writeIndex = 0;
            for (int readIndex = 0; readIndex < RegisteredTables.Count; readIndex++)
            {
                WeakReference<Table> reference = RegisteredTables[readIndex];
                if (reference.TryGetTarget(out _))
                {
                    if (writeIndex != readIndex)
                    {
                        RegisteredTables[writeIndex] = reference;
                    }

                    writeIndex++;
                }
            }

            int removed = RegisteredTables.Count - writeIndex;
            if (removed > 0)
            {
                RegisteredTables.RemoveRange(writeIndex, removed);
            }
        }
    }
}
