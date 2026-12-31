namespace WallstopStudios.NovaSharp.Interpreter.DataTypes
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;

    /// <summary>
    /// Tracks tables that have a metatable so Lua-visible collections can refresh weak-table modes
    /// before the host collector runs and sweep collected entries afterward. The registry stores
    /// only weak references and is scoped per script so one script's collection never touches
    /// another script's tables.
    /// </summary>
    internal static class WeakTableRegistry
    {
        private sealed class RegistrationState
        {
            private readonly object _syncRoot = new object();
            private readonly List<WeakReference<Table>> _tableReferences =
                new List<WeakReference<Table>>();

            /// <summary>Gets the per-script registry lock.</summary>
            internal object SyncRoot => _syncRoot;

            /// <summary>Gets the weak references to tables registered for this script.</summary>
            internal List<WeakReference<Table>> TableReferences => _tableReferences;
        }

        private static readonly object Sync = new object();
        private static readonly ConditionalWeakTable<Script, RegistrationState> States =
            new ConditionalWeakTable<Script, RegistrationState>();

        /// Registers a table that has a metatable for mode refresh and sweeping.
        internal static void Register(Table table)
        {
            if (table == null || table.WeakRegistryRegistered)
            {
                return;
            }

            Script owner = table.OwnerScript;
            if (owner == null)
            {
                return;
            }

            lock (Sync)
            {
                if (table.WeakRegistryRegistered)
                {
                    return;
                }

                if (!States.TryGetValue(owner, out RegistrationState state))
                {
                    state = new RegistrationState();
                    States.Add(owner, state);
                }

                lock (state.SyncRoot)
                {
                    table.WeakRegistryRegistered = true;
                    state.TableReferences.Add(new WeakReference<Table>(table));
                }
            }
        }

        /// Refreshes weak modes for a script before the host collector runs.
        internal static void PrepareForCollection(Script script)
        {
            RegistrationState state = GetState(script);
            if (state == null)
            {
                return;
            }

            lock (state.SyncRoot)
            {
                RefreshTables(state, sweep: false);
            }
        }

        /// Sweeps collected weak entries for a script after the host collector runs.
        internal static void SweepAfterCollection(Script script)
        {
            RegistrationState state = GetState(script);
            if (state == null)
            {
                return;
            }

            lock (state.SyncRoot)
            {
                RefreshTables(state, sweep: true);
            }
        }

        private static RegistrationState GetState(Script script)
        {
            if (script == null)
            {
                return null;
            }

            lock (Sync)
            {
                return States.TryGetValue(script, out RegistrationState state) ? state : null;
            }
        }

        private static void RefreshTables(RegistrationState state, bool sweep)
        {
            for (int i = state.TableReferences.Count - 1; i >= 0; i--)
            {
                WeakReference<Table> reference = state.TableReferences[i];
                if (!reference.TryGetTarget(out Table table))
                {
                    state.TableReferences.RemoveAt(i);
                    continue;
                }

                if (sweep)
                {
                    table.SweepWeakEntries();
                }
                else
                {
                    table.RefreshWeakMode();
                }
            }
        }
    }
}
