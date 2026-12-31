namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.DataTypes
{
    using System;
    using System.Runtime.CompilerServices;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    [ScriptDefaultOptionsIsolation]
    internal sealed class WeakTableTUnitTests
    {
        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WeakValueEntriesDropCollectedValues(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local weak = setmetatable({}, { __mode = 'v' })
                local function store()
                    local value = {}
                    weak[1] = value
                    weak.key = value
                    weak[2] = 'kept'
                end
                store()
                collectgarbage('collect')
                collectgarbage('collect')

                local function count()
                    local total = 0
                    for _ in pairs(weak) do
                        total = total + 1
                    end
                    return total
                end

                print(weak[1] == nil, weak.key == nil, weak[2], count())
                local kept = {}
                weak[3] = kept
                collectgarbage('collect')
                collectgarbage('collect')
                print(weak[3] == kept)
                local outcome = weak[1] == nil
                    and weak.key == nil
                    and weak[2] == 'kept'
                    and weak[3] == kept
                    and count() == 2
                    and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
                "
            );

            await Assert.That(result.String).IsEqualTo("PASS").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WeakKeyEntriesDropCollectedKeys(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local weak = setmetatable({}, { __mode = 'k' })
                local function store()
                    local key = {}
                    weak[key] = 'collectible'
                    weak.text = 'kept'
                    weak[7] = 'number'
                    weak[true] = 'boolean'
                end
                store()
                collectgarbage('collect')
                collectgarbage('collect')

                local total = 0
                for _ in pairs(weak) do
                    total = total + 1
                end

                print(weak.text, weak[7], weak[true], total)
                local outcome = weak.text == 'kept'
                    and weak[7] == 'number'
                    and weak[true] == 'boolean'
                    and total == 3
                    and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
                "
            );

            await Assert.That(result.String).IsEqualTo("PASS").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WeakKeysUseVersionedEphemeronRetention(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local weak = setmetatable({}, { __mode = 'k' })
                local key = {}
                do
                    local value = {}
                    weak[key] = value
                end
                collectgarbage('collect')
                collectgarbage('collect')
                print(weak[key] ~= nil)

                local cyclic = setmetatable({}, { __mode = 'k' })
                local function store()
                    local cycleKey = {}
                    local cycleValue = { key = cycleKey }
                    cycleKey.value = cycleValue
                    cyclic[cycleKey] = cycleValue
                end
                store()
                collectgarbage('collect')
                collectgarbage('collect')
                local total = 0
                for _ in pairs(cyclic) do
                    total = total + 1
                end
                print(total)
                return (weak[key] ~= nil and '1' or '0') .. ':' .. total
                "
            );

            string expected = version == LuaCompatibilityVersion.Lua51 ? "1:1" : "1:0";
            await Assert.That(result.String).IsEqualTo(expected).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WeakModeChangesApplyAtCollection(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local meta = { __mode = 'v' }
                local weak = setmetatable({}, meta)
                local function store()
                    local value = {}
                    weak[1] = value
                end
                store()
                meta.__mode = ''
                collectgarbage('collect')
                collectgarbage('collect')
                print(weak[1] ~= nil)

                local meta2 = {}
                local weak2 = setmetatable({}, meta2)
                local function store2()
                    local value = {}
                    weak2[1] = value
                end
                store2()
                meta2.__mode = 'v'
                collectgarbage('collect')
                collectgarbage('collect')
                print(weak2[1] == nil)

                local outcome = weak[1] ~= nil and weak2[1] == nil and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
                "
            );

            await Assert.That(result.String).IsEqualTo("PASS").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WeakStorageDoesNotRetainHostCreatedObjects(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            Table weakValues = new(script);
            Table valueMeta = new(script);
            valueMeta.Set("__mode", LuaValue.NewString("v"));
            weakValues.MetaTable = valueMeta;
            WeakReference<Table> valueReference = StoreHostWeakValue(weakValues);

            Table weakKeys = new(script);
            Table keyMeta = new(script);
            keyMeta.Set("__mode", LuaValue.NewString("k"));
            weakKeys.MetaTable = keyMeta;
            WeakReference<Table> keyReference = StoreHostWeakKey(weakKeys);

            CollectHostGarbage();

            await Assert.That(valueReference.TryGetTarget(out _)).IsFalse().ConfigureAwait(false);
            await Assert.That(weakValues.RawGet(1).IsNil).IsTrue().ConfigureAwait(false);
            await Assert.That(keyReference.TryGetTarget(out _)).IsFalse().ConfigureAwait(false);
            await Assert.That(weakKeys.Count).IsEqualTo(0).ConfigureAwait(false);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference<Table> StoreHostWeakValue(Table weak)
        {
            Table value = new(weak.OwnerScript);
            WeakReference<Table> reference = new WeakReference<Table>(value);
            weak.Set(1, LuaValue.NewTable(value));
            return reference;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference<Table> StoreHostWeakKey(Table weak)
        {
            Table key = new(weak.OwnerScript);
            WeakReference<Table> reference = new WeakReference<Table>(key);
            weak.SetValue(LuaValue.NewTable(key), LuaValue.NewNumber(1));
            return reference;
        }

        private static void CollectHostGarbage()
        {
            for (int i = 0; i < 3; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
        }
    }
}
