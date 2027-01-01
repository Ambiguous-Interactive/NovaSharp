namespace WallstopStudios.NovaSharp.Interpreter.DataTypes
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Tracks tables that have a metatable so Lua-visible collections can refresh weak-table modes
    /// before the host collector runs and sweep collected entries afterward. The registry stores
    /// only weak references and prunes dead entries while registering new tables so it never
    /// extends a table's lifetime or grows without bound.
    /// </summary>
    internal static class WeakTableRegistry
    {
        private const int PruneInterval = 64;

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

        /// Refreshes weak modes for the collecting script before a host-wide collection. Mode
        /// changes propagate immediately from metatable writes, so other scripts' tables are
        /// already synchronized and must not be touched without their execution lock.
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
                    if (
                        RegisteredTables[i].TryGetTarget(out Table table)
                        && ReferenceEquals(table.OwnerScript, script)
                    )
                    {
                        table.RefreshWeakMode();
                    }
                }
            }
        }

        /// Sweeps collected weak entries for tables owned by the collecting script.
        internal static void SweepAfterCollection(Script script)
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
                    if (
                        RegisteredTables[i].TryGetTarget(out Table table)
                        && ReferenceEquals(table.OwnerScript, script)
                    )
                    {
                        table.SweepWeakEntries();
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
                        table.RefreshWeakMode();
                    }
                }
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
