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
    using WallstopStudios.NovaSharp.Interpreter.Execution.VM;
    using WallstopStudios.NovaSharp.Interpreter.Interop;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Interop;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.Scopes;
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
        public async Task WeakKeyIterationSurvivesCollectionDuringTraversal(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local weak = setmetatable({}, { __mode = 'k' })
                local kept = {}
                do
                    local dead = {}
                    weak[dead] = 'dead'
                end
                weak[kept] = 'kept'
                collectgarbage('collect')
                collectgarbage('collect')
                local total = 0
                local keptSeen = 0
                for key, value in pairs(weak) do
                    total = total + 1
                    if key == kept and value == 'kept' then
                        keptSeen = keptSeen + 1
                    end
                    collectgarbage('collect')
                end
                print(total, keptSeen)
                local outcome = total == 1 and keptSeen == 1 and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
                "
            );

            await Assert.That(result.String).IsEqualTo("PASS").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WeakKeySweepPreservesActiveHostEnumerator(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            Table weak = new(script);
            Table meta = new(script);
            meta.Set("__mode", LuaValue.NewString("k"));
            weak.MetaTable = meta;
            Table key2 = new(script);
            Table key3 = new(script);
            TableKeysEnumerator enumerator = BeginWeakKeyEnumeration(weak, key2, key3);

            CollectHostGarbage();
            await Assert.That(weak.Count).IsEqualTo(2).ConfigureAwait(false);
            bool hasThird = enumerator.MoveNext();
            LuaValue thirdKey = enumerator.Current;

            await Assert.That(hasThird).IsTrue().ConfigureAwait(false);
            await Assert
                .That(ReferenceEquals(thirdKey.TableUnchecked, key3))
                .IsTrue()
                .ConfigureAwait(false);
            GC.KeepAlive(key2);
            GC.KeepAlive(key3);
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
                local kept = {}
                weak[1] = kept
                meta.__mode = ''
                collectgarbage('collect')
                collectgarbage('collect')
                print(weak[1] == kept)
                kept = nil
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
        public async Task WeakModesSupportNulBytesAndCollectiblePayloads(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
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
                "
            );

            await Assert.That(result.String).IsEqualTo("PASS").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WeakTableNextCursorSurvivesCollectedValue(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local function firstKey(t)
                    for key in pairs(t) do
                        return key
                    end
                end

                local weak = setmetatable({}, { __mode = 'v' })
                local function store()
                    local value = {}
                    weak[1] = value
                end
                store()
                local cursor = firstKey(weak)
                collectgarbage('collect')
                collectgarbage('collect')
                print(weak[1] == nil, cursor)
                local ok1, key1, value1 = pcall(next, weak, cursor)
                print(ok1, key1 == nil, value1 == nil)

                local middle = setmetatable({}, { __mode = 'v' })
                local function storeMiddle()
                    local value = {}
                    middle[1] = value
                    middle[2] = 'two'
                    middle[3] = 'three'
                end
                storeMiddle()
                local cursor2 = firstKey(middle)
                collectgarbage('collect')
                collectgarbage('collect')
                print(middle[1] == nil)
                local ok2, key2, value2 = pcall(next, middle, cursor2)
                print(ok2, key2, value2)

                local outcome = weak[1] == nil
                    and cursor == 1
                    and ok1
                    and key1 == nil
                    and value1 == nil
                    and middle[1] == nil
                    and ok2
                    and key2 == 2
                    and value2 == 'two'
                    and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
                "
            );

            await Assert.That(result.String).IsEqualTo("PASS").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WeakModeMigrationKeepsNamedFieldCacheValid(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local meta = {}
                local t = setmetatable({}, meta)
                t[1] = 'one'
                t[2] = 'two'
                t.a = 'A'
                local function readField()
                    return t.a
                end
                local before = readField()
                meta.__mode = 'k'
                collectgarbage('collect')
                collectgarbage('collect')
                local after = readField()
                print(before, after, t[1] == 'one')
                local outcome = before == 'A'
                    and after == 'A'
                    and t[1] == 'one'
                    and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
                "
            );

            await Assert.That(result.String).IsEqualTo("PASS").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task CollectGarbageRefreshesWeakModesAcrossScripts(
            LuaCompatibilityVersion version
        )
        {
            Script weakScript = new(version, CoreModulePresets.Complete);
            Script collectingScript = new(version, CoreModulePresets.Complete);
            Table meta = new(weakScript);
            meta.Set("__mode", LuaValue.NewString("v"));
            Table weak = new(weakScript);
            weak.MetaTable = meta;
            WeakReference<Table> valueReference = StoreHostWeakValueAndRemoveWeakMode(weak, meta);

            collectingScript.DoString("collectgarbage('collect'); collectgarbage('collect')");

            await Assert.That(valueReference.TryGetTarget(out _)).IsTrue().ConfigureAwait(false);
            await Assert.That(weak.RawGet(1).IsNil).IsFalse().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WeakKeyEphemeronAllowsCallbackValueToReleaseKey(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            Table weak = new(script);
            Table meta = new(script);
            meta.Set("__mode", LuaValue.NewString("k"));
            weak.MetaTable = meta;
            WeakReference<Table> keyReference = StoreCallbackRetainingKey(weak);

            CollectHostGarbage();

            if (version == LuaCompatibilityVersion.Lua51)
            {
                await Assert.That(keyReference.TryGetTarget(out _)).IsTrue().ConfigureAwait(false);
                await Assert.That(weak.Count).IsEqualTo(1).ConfigureAwait(false);
            }
            else
            {
                await Assert.That(keyReference.TryGetTarget(out _)).IsFalse().ConfigureAwait(false);
                await Assert.That(weak.Count).IsEqualTo(0).ConfigureAwait(false);
            }
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WeakTableRegistryDoesNotRetainOrdinaryMetatabledTables(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            WeakReference<Table> tableReference = CreateOrdinaryMetatabledTable(script);

            CollectHostGarbage();

            await Assert.That(tableReference.TryGetTarget(out _)).IsFalse().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.NotInParallel]
        public async Task WeakTableRegistryPrunesDeadRegistrationsDuringRegistration()
        {
            Script script = new(LuaCompatibilityVersion.Lua54, CoreModulePresets.Complete);
            CollectHostGarbage();
            int baselineSlots = WeakTableRegistry.GetRegisteredSlotCountForTests();

            CreateTemporaryMetatabledTables(script, 1200);
            CollectHostGarbage();
            Table[] retained = CreateRetainedMetatabledTables(script, 1000);
            int slotsAfterRegistration = WeakTableRegistry.GetRegisteredSlotCountForTests();

            GC.KeepAlive(retained);

            await Assert
                .That(slotsAfterRegistration - baselineSlots)
                .IsLessThan(1500)
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task CachedModeFieldWriteRefreshesDependentTable(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            Table meta = new(script);
            meta.Set("__mode", LuaValue.NewString("v"));
            Table weak = new(script);
            weak.MetaTable = meta;
            WeakReference<Table> valueReference = StoreHostWeakValueAndRemoveWeakModeViaNode(
                weak,
                meta
            );

            CollectHostGarbage();

            await Assert.That(valueReference.TryGetTarget(out _)).IsTrue().ConfigureAwait(false);
            await Assert.That(weak.RawGet(1).IsNil).IsFalse().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task CachedWeakFieldWriteDelegatesAfterCollection(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local weak = setmetatable({}, { __mode = 'v' })
                local meta = getmetatable(weak)
                local function setField(value)
                    weak.field = value
                end
                local seeded = {}
                rawset(weak, 'field', seeded)
                setField(seeded)
                meta.__newindex = function(t, key, value)
                    rawset(t, 'handled', key .. ':' .. tostring(value))
                end
                seeded = nil
                collectgarbage('collect')
                collectgarbage('collect')
                setField('fresh')
                print(weak.field, weak.handled)
                local outcome = weak.field == nil
                    and weak.handled == 'field:fresh'
                    and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
                "
            );

            await Assert.That(result.String).IsEqualTo("PASS").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task CachedWeakFieldWriteChecksExistenceBeforeOwnership(
            LuaCompatibilityVersion version
        )
        {
            Script tableScript = new(version, CoreModulePresets.Complete);
            Script valueScript = new(version, CoreModulePresets.Complete);
            Table weak = new(tableScript);
            Table meta = new(tableScript);
            meta.Set("__mode", LuaValue.NewString("v"));
            weak.MetaTable = meta;
            bool found = StoreHostWeakStringField(weak, "field", out int node);

            CollectHostGarbage();
            LuaValue foreign = LuaValue.NewTable(new Table(valueScript));
            bool updated = weak.TrySetExistingStringNode(node, "field", in foreign);

            await Assert.That(found).IsTrue().ConfigureAwait(false);
            await Assert.That(updated).IsFalse().ConfigureAwait(false);
            await Assert.That(weak.RawGet("field").IsNil).IsTrue().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task CachedWeakReadRejectsStaleStructureVersion(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            Table weak = new(script);
            Table meta = new(script);
            meta.Set("__mode", LuaValue.NewString("v"));
            weak.MetaTable = meta;
            Table value = new(script);
            weak.Set("field", LuaValue.NewTable(value));
            long cachedVersion = weak.StructureVersion;
            int hash = TableStorage.ComputeStringHash("field");
            LuaValue read = LuaValue.Nil;
            bool found = weak.TryRawGetNonNilStringHashedNode(
                "field",
                hash,
                ref read,
                out int node
            );
            weak.Set("other", LuaValue.NewNumber(1));

            bool stale = weak.TryGetCachedNodeNonNilValue(node, cachedVersion, out _);
            bool current = weak.TryGetCachedNodeNonNilValue(
                node,
                weak.StructureVersion,
                out LuaValue latest
            );

            await Assert.That(found).IsTrue().ConfigureAwait(false);
            await Assert.That(stale).IsFalse().ConfigureAwait(false);
            await Assert.That(current).IsTrue().ConfigureAwait(false);
            await Assert
                .That(ReferenceEquals(latest.TableUnchecked, value))
                .IsTrue()
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WeakModeChangeReleasesCollectibleCursorKey(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local weakValues = setmetatable({}, { __mode = 'v' })
                local weakKeys = setmetatable({}, { __mode = 'k' })
                local shared = {}
                do
                    local value = {}
                    weakValues[shared] = value
                end
                weakKeys[shared] = 'kept'
                collectgarbage('collect')
                collectgarbage('collect')
                getmetatable(weakValues).__mode = ''
                shared = nil
                collectgarbage('collect')
                collectgarbage('collect')
                local total = 0
                for _ in pairs(weakKeys) do
                    total = total + 1
                end
                print(total)
                local outcome = total == 0 and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
                "
            );

            await Assert.That(result.String).IsEqualTo("PASS").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task SharedHostMetatableDefersForeignMigrationWhileScriptActive(
            LuaCompatibilityVersion version
        )
        {
            Script foreignScript = new(version, CoreModulePresets.Complete);
            Table meta = new((Script)null);
            meta.Set("__mode", LuaValue.NewString(""));
            Table weak = new(foreignScript);
            weak.MetaTable = meta;
            WeakReference<Table> valueReference = StoreHostStringField(weak);
            Processor foreignProcessor = foreignScript.GetMainProcessorForTests();
            foreignProcessor.SetThreadOwnershipStateForTests(
                Environment.CurrentManagedThreadId + 1000,
                1
            );
            bool aliveWhileDeferred;
            using (
                DeferredActionScope.Run(() =>
                    foreignProcessor.SetThreadOwnershipStateForTests(-1, 0)
                )
            )
            {
                meta.Set("__mode", LuaValue.NewString("v"));
                CollectHostGarbage();
                aliveWhileDeferred = IsAlive(valueReference);
            }

            foreignScript.DoString("collectgarbage('collect')");
            CollectHostGarbage();
            bool aliveAfterOwnerCollection = IsAlive(valueReference);

            await Assert.That(aliveWhileDeferred).IsTrue().ConfigureAwait(false);
            await Assert.That(aliveAfterOwnerCollection).IsFalse().ConfigureAwait(false);
            await Assert.That(weak.RawGet("field").IsNil).IsTrue().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WeakModeChangePreservesCollectibleCursor(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local weak = setmetatable({}, { __mode = 'v' })
                local key = {}
                do
                    local value = {}
                    weak[key] = value
                end
                collectgarbage('collect')
                collectgarbage('collect')
                getmetatable(weak).__mode = ''
                local ok, nextKey, nextValue = pcall(next, weak, key)
                print(ok, weak[key] == nil, nextKey, nextValue)
                local outcome = ok
                    and weak[key] == nil
                    and nextKey == nil
                    and nextValue == nil
                    and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
                "
            );

            await Assert.That(result.String).IsEqualTo("PASS").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WeakStorageCountsPresentNilEntries(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            Table weak = new(script);
            Table meta = new(script);
            meta.Set("__mode", LuaValue.NewString("v"));
            weak.MetaTable = meta;
            weak.Set("missing", LuaValue.Nil);
            weak.Set("missing", LuaValue.Nil);

            await Assert.That(weak.Count).IsEqualTo(1).ConfigureAwait(false);
            await Assert
                .That(weak.TryRawGet("missing", out LuaValue present))
                .IsTrue()
                .ConfigureAwait(false);
            await Assert.That(present.IsNil).IsTrue().ConfigureAwait(false);
            int enumerated = 0;
            bool sawMissing = false;
            foreach (TablePair pair in weak.GetPairsEnumerator())
            {
                enumerated++;
                sawMissing |= pair.Key.String == "missing" && pair.Value.IsNil;
            }

            await Assert.That(enumerated).IsEqualTo(1).ConfigureAwait(false);
            await Assert.That(sawMissing).IsTrue().ConfigureAwait(false);

            weak.CollectDeadKeys();

            await Assert.That(weak.Count).IsEqualTo(0).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task SharedHostMetatablePromotesWeakToStrongWhileScriptActive(
            LuaCompatibilityVersion version
        )
        {
            Script foreignScript = new(version, CoreModulePresets.Complete);
            Table meta = new((Script)null);
            meta.Set("__mode", LuaValue.NewString("v"));
            Table weak = new(foreignScript);
            weak.MetaTable = meta;
            Processor foreignProcessor = foreignScript.GetMainProcessorForTests();
            foreignProcessor.SetThreadOwnershipStateForTests(
                Environment.CurrentManagedThreadId + 1000,
                1
            );
            WeakReference<Table> valueReference;
            bool aliveAfterPromotion;
            using (
                DeferredActionScope.Run(() =>
                    foreignProcessor.SetThreadOwnershipStateForTests(-1, 0)
                )
            )
            {
                valueReference = StoreHostWeakStringFieldAndPromote(weak, meta);
                CollectHostGarbage();
                aliveAfterPromotion = IsAlive(valueReference);
            }

            await Assert.That(aliveAfterPromotion).IsTrue().ConfigureAwait(false);
            await Assert.That(weak.RawGet("field").IsNil).IsFalse().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WeakNilArrayKeysInvalidateAfterRehash(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local weak = setmetatable({}, { __mode = 'v' })
                weak[1], weak[2], weak[3], weak[4] = true, true, true, true
                weak[1], weak[2], weak[3] = nil, nil, nil
                local beforeOk, beforeKey, beforeValue = pcall(next, weak, 1)
                weak[5] = true
                local afterOk = pcall(next, weak, 1)
                print(beforeOk, beforeKey, beforeValue, afterOk)
                local outcome = beforeOk
                    and beforeKey == 4
                    and beforeValue == true
                    and not afterOk
                    and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
                "
            );

            await Assert.That(result.String).IsEqualTo("PASS").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WeakTableTraversalUsesArrayOrder(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local weak = setmetatable({}, { __mode = 'v' })
                weak[2] = 'two'
                weak[1] = 'one'
                local k1, v1 = next(weak)
                local k2, v2 = next(weak, 1)
                local sparse = setmetatable({}, { __mode = 'v' })
                sparse[2] = 'two'
                sparse[3] = 'three'
                sparse[4] = 'four'
                local ok, k3, v3 = pcall(next, sparse, 1)
                print(k1, v1, k2, v2, ok, k3, v3)
                local outcome = k1 == 1
                    and v1 == 'one'
                    and k2 == 2
                    and v2 == 'two'
                    and ok
                    and k3 == 2
                    and v3 == 'two'
                    and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
                "
            );

            await Assert.That(result.String).IsEqualTo("PASS").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task AnotherScriptCollectionAppliesDeferredWeakMigration(
            LuaCompatibilityVersion version
        )
        {
            Script foreignScript = new(version, CoreModulePresets.Complete);
            Script collectingScript = new(version, CoreModulePresets.Complete);
            Table meta = new((Script)null);
            meta.Set("__mode", LuaValue.NewString(""));
            Table weak = new(foreignScript);
            weak.MetaTable = meta;
            WeakReference<Table> valueReference = StoreHostStringField(weak);
            Processor foreignProcessor = foreignScript.GetMainProcessorForTests();
            foreignProcessor.SetThreadOwnershipStateForTests(
                Environment.CurrentManagedThreadId + 1000,
                1
            );
            bool aliveWhileDeferred;
            using (
                DeferredActionScope.Run(() =>
                    foreignProcessor.SetThreadOwnershipStateForTests(-1, 0)
                )
            )
            {
                meta.Set("__mode", LuaValue.NewString("v"));
                CollectHostGarbage();
                aliveWhileDeferred = IsAlive(valueReference);
            }

            collectingScript.DoString("collectgarbage('collect')");
            CollectHostGarbage();
            bool aliveAfterForeignCollection = IsAlive(valueReference);

            await Assert.That(aliveWhileDeferred).IsTrue().ConfigureAwait(false);
            await Assert.That(aliveAfterForeignCollection).IsFalse().ConfigureAwait(false);
            await Assert.That(weak.RawGet("field").IsNil).IsTrue().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task CollectedTombstoneMigrationDoesNotBecomePresentNil(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            Table weak = new(script);
            Table meta = new(script);
            meta.Set("__mode", LuaValue.NewString("v"));
            weak.MetaTable = meta;
            Table key = new(script);
            StoreHostWeakValueKeyedByTable(weak, key);
            CollectHostGarbage();
            await Assert.That(weak.Count).IsEqualTo(0).ConfigureAwait(false);

            meta.Set("__mode", LuaValue.NewString(""));

            await Assert.That(weak.Count).IsEqualTo(0).ConfigureAwait(false);
            await Assert
                .That(weak.TryRawGetValue(LuaValue.NewTable(key), out _))
                .IsFalse()
                .ConfigureAwait(false);
            GC.KeepAlive(key);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WeakTableCursorValidationMatchesReference(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local array = setmetatable({true}, { __mode = 'v' })
                local hash = setmetatable({}, { __mode = 'v' })
                hash[2] = true
                local intArray = pcall(next, array, 1)
                local floatArray = pcall(next, array, 1.0)
                local intHash = pcall(next, hash, 2)
                local floatHash = pcall(next, hash, 2.0)
                local outcome = tostring(intArray) .. ',' .. tostring(floatArray) .. ',' .. tostring(intHash) .. ',' .. tostring(floatHash)
                print(outcome)
                return outcome
                "
            );
            string expected =
                version == LuaCompatibilityVersion.Lua53 ? "true,false,true,true"
                : version >= LuaCompatibilityVersion.Lua54 ? "true,false,true,false"
                : "true,true,true,true";

            await Assert.That(result.String).IsEqualTo(expected).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WeakModeChangePreservesCollectedCursor(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local weak = setmetatable({}, { __mode = 'v' })
                local function store()
                    local value = {}
                    weak[1] = value
                    weak[2] = 'two'
                    weak[3] = 'three'
                end
                store()
                local cursor = next(weak)
                collectgarbage('collect')
                collectgarbage('collect')
                local beforeOk, beforeKey, beforeValue = pcall(next, weak, cursor)
                getmetatable(weak).__mode = ''
                local afterOk, afterKey, afterValue = pcall(next, weak, cursor)
                local tailOk, tailKey, tailValue = pcall(next, weak, 2)
                print(weak[1] == nil, cursor, beforeOk, beforeKey, beforeValue)
                print(afterOk, afterKey, afterValue)
                print(tailOk, tailKey, tailValue)
                local outcome = weak[1] == nil
                    and cursor == 1
                    and beforeOk
                    and beforeKey == 2
                    and beforeValue == 'two'
                    and afterOk
                    and afterKey == 2
                    and afterValue == 'two'
                    and tailOk
                    and tailKey == 3
                    and tailValue == 'three'
                    and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
                "
            );

            await Assert.That(result.String).IsEqualTo("PASS").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task LazyLookupPreservesCollectedCursorForNext(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            Table weak = new(script);
            Table meta = new(script);
            meta.Set("__mode", LuaValue.NewString("v"));
            weak.MetaTable = meta;
            StoreHostWeakValue(weak);

            CollectHostGarbage();

            bool hasNext = weak.TryNextKey(LuaValue.FromInteger(1), out TablePair pair);
            await Assert.That(hasNext).IsTrue().ConfigureAwait(false);
            await Assert.That(pair.Key.IsNil).IsTrue().ConfigureAwait(false);
            await Assert.That(weak.Count).IsEqualTo(0).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WeakValueCollectionReleasesSharedWeakKey(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local weakValues = setmetatable({}, { __mode = 'v' })
                local weakKeys = setmetatable({}, { __mode = 'k' })
                local shared = {}
                local value = {}
                weakValues[shared] = value
                weakKeys[shared] = 'kept'
                value = nil
                shared = nil
                collectgarbage('collect')
                collectgarbage('collect')
                collectgarbage('collect')
                collectgarbage('collect')
                local total = 0
                for _ in pairs(weakKeys) do
                    total = total + 1
                end
                print(total)
                local outcome = total == 0 and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
                "
            );

            await Assert.That(result.String).IsEqualTo("PASS").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task CollectGarbageInAnotherScriptSweepsWeakValueTombstones(
            LuaCompatibilityVersion version
        )
        {
            Script weakScript = new(version, CoreModulePresets.Complete);
            Script collectingScript = new(version, CoreModulePresets.Complete);
            Table weakValues = new(weakScript);
            Table valueMeta = new(weakScript);
            valueMeta.Set("__mode", LuaValue.NewString("v"));
            weakValues.MetaTable = valueMeta;
            Table weakKeys = new(weakScript);
            Table keyMeta = new(weakScript);
            keyMeta.Set("__mode", LuaValue.NewString("k"));
            weakKeys.MetaTable = keyMeta;
            WeakReference<Table> keyReference = StoreWeakValueWithCollectibleKey(
                weakValues,
                weakKeys
            );

            collectingScript.DoString(
                "collectgarbage('collect'); collectgarbage('collect'); "
                    + "collectgarbage('collect'); collectgarbage('collect')"
            );

            await Assert.That(keyReference.TryGetTarget(out _)).IsFalse().ConfigureAwait(false);
            await Assert.That(weakValues.Count).IsEqualTo(0).ConfigureAwait(false);
            await Assert.That(weakKeys.Count).IsEqualTo(0).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WeakValueNilEntryReleasesCollectibleKey(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local weakValues = setmetatable({}, { __mode = 'v' })
                local weakKeys = setmetatable({}, { __mode = 'k' })
                local shared = {}
                local absent = {}
                weakValues[shared] = 1
                weakValues[shared] = nil
                weakValues[absent] = nil
                weakKeys[shared] = 'kept'
                weakKeys[absent] = 'kept'
                shared = nil
                absent = nil
                collectgarbage('collect')
                local total = 0
                for _ in pairs(weakKeys) do
                    total = total + 1
                end
                print(total)
                local outcome = total == 0 and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
                "
            );

            await Assert.That(result.String).IsEqualTo("PASS").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RepeatedWeakValueTombstonesDoNotGrowStorage(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            WeakTableStorage storage = new(WeakTableStorage.ModeWeakValues, version);

            for (int i = 1; i <= 64; i++)
            {
                StoreTemporaryWeakValue(storage, script, i);
                CollectHostGarbage();
                _ = storage.Count;
            }

            await Assert.That(storage.Count).IsEqualTo(0).ConfigureAwait(false);
            await Assert.That(storage.ArrayCapacity).IsLessThanOrEqualTo(8).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task SelfMetatableCachedModeWriteDoesNotCorruptEntries(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            Table table = new(script);
            table.Set(1, LuaValue.NewString("one"));
            table.Set("__mode", LuaValue.NewString(""));
            table.MetaTable = table;

            bool found = table.TryFindStringNode("__mode", out _);
            bool updated = table.TrySetExistingStringHashedNode(
                "__mode",
                TableStorage.ComputeStringHash("__mode"),
                LuaValue.NewString("v"),
                out int node
            );
            await Assert.That(found).IsTrue().ConfigureAwait(false);
            await Assert.That(updated).IsTrue().ConfigureAwait(false);
            await Assert.That(node).IsEqualTo(-1).ConfigureAwait(false);
            await Assert.That(table.RawGet(1).String).IsEqualTo("one").ConfigureAwait(false);

            bool foundWeakNode = table.TryFindStringNode("__mode", out int weakNode);
            bool updatedBack = table.TrySetExistingStringNode(
                weakNode,
                "__mode",
                LuaValue.NewString("")
            );
            await Assert.That(foundWeakNode).IsTrue().ConfigureAwait(false);
            await Assert.That(updatedBack).IsTrue().ConfigureAwait(false);
            await Assert.That(table.RawGet(1).String).IsEqualTo("one").ConfigureAwait(false);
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

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WeakValueTombstoneReleasesCollectibleKey(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            Table weak = new(script);
            Table meta = new(script);
            meta.Set("__mode", LuaValue.NewString("v"));
            weak.MetaTable = meta;
            Table weakKeys = new(script);
            Table keyMeta = new(script);
            keyMeta.Set("__mode", LuaValue.NewString("k"));
            weakKeys.MetaTable = keyMeta;
            WeakReference<Table> keyReference = StoreWeakValueWithCollectibleKey(weak, weakKeys);

            CollectHostGarbage();
            await Assert.That(weak.Count).IsEqualTo(0).ConfigureAwait(false);
            CollectHostGarbage();

            await Assert.That(keyReference.TryGetTarget(out _)).IsFalse().ConfigureAwait(false);
            await Assert.That(weak.Count).IsEqualTo(0).ConfigureAwait(false);
            await Assert.That(weakKeys.Count).IsEqualTo(0).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WeakKeyOverwritePreservesOriginalStoredWrapper(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            Table weak = new(script);
            Table meta = new(script);
            meta.Set("__mode", LuaValue.NewString("k"));
            weak.MetaTable = meta;
            CustomHostDescriptor descriptor = new CustomHostDescriptor();
            LuaValue first = StoreUserDataWeakKeyOverwrite(
                weak,
                script,
                descriptor,
                out WeakReference<UserData> releasedWrapper
            );

            CollectHostGarbage();

            await Assert.That(releasedWrapper.TryGetTarget(out _)).IsFalse().ConfigureAwait(false);
            await Assert.That(weak.GetValue(first).Number).IsEqualTo(2d).ConfigureAwait(false);
            await Assert.That(weak.Count).IsEqualTo(1).ConfigureAwait(false);
            GC.KeepAlive(first);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static TableKeysEnumerator BeginWeakKeyEnumeration(
            Table weak,
            Table key2,
            Table key3
        )
        {
            Table key1 = new(weak.OwnerScript);
            weak.SetValue(LuaValue.NewTable(key1), LuaValue.NewString("one"));
            weak.SetValue(LuaValue.NewTable(key2), LuaValue.NewString("two"));
            weak.SetValue(LuaValue.NewTable(key3), LuaValue.NewString("three"));
            TableKeysEnumerator enumerator = weak.GetKeysEnumerator();
            enumerator.MoveNext();
            enumerator.MoveNext();
            GC.KeepAlive(key1);
            return enumerator;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool IsAlive(WeakReference<Table> reference)
        {
            return reference.TryGetTarget(out _);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void StoreHostWeakValueKeyedByTable(Table weak, Table key)
        {
            Table value = new(weak.OwnerScript);
            weak.SetValue(LuaValue.NewTable(key), LuaValue.NewTable(value));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference<Table> StoreHostWeakStringFieldAndPromote(
            Table weak,
            Table meta
        )
        {
            Table value = new(weak.OwnerScript);
            WeakReference<Table> reference = new WeakReference<Table>(value);
            weak.Set("field", LuaValue.NewTable(value));
            meta.Set("__mode", LuaValue.NewString(""));
            GC.KeepAlive(value);
            return reference;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference<Table> StoreHostStringField(Table table)
        {
            Table value = new(table.OwnerScript);
            WeakReference<Table> reference = new WeakReference<Table>(value);
            table.Set("field", LuaValue.NewTable(value));
            return reference;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool StoreHostWeakStringField(Table weak, string key, out int node)
        {
            Table value = new(weak.OwnerScript);
            weak.Set(key, LuaValue.NewTable(value));
            bool found = weak.TryFindStringNode(key, out node);
            GC.KeepAlive(value);
            return found;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void StoreTemporaryWeakValue(
            WeakTableStorage storage,
            Script script,
            int key
        )
        {
            Table value = new(script);
            storage.SetInt(key, LuaValue.NewTable(value), out _);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference<Table> StoreWeakValueWithCollectibleKey(
            Table weakValues,
            Table weakKeys
        )
        {
            Table key = new(weakValues.OwnerScript);
            Table value = new(weakValues.OwnerScript);
            WeakReference<Table> reference = new WeakReference<Table>(key);
            weakValues.SetValue(LuaValue.NewTable(key), LuaValue.NewTable(value));
            weakKeys.SetValue(LuaValue.NewTable(key), LuaValue.NewString("kept"));
            return reference;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference<Table> StoreHostWeakValueAndRemoveWeakModeViaNode(
            Table weak,
            Table meta
        )
        {
            Table value = new(weak.OwnerScript);
            WeakReference<Table> reference = new WeakReference<Table>(value);
            weak.Set(1, LuaValue.NewTable(value));
            if (meta.TryFindStringNode("__mode", out int node))
            {
                meta.TrySetExistingStringNode(node, "__mode", LuaValue.NewString(""));
            }

            return reference;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static LuaValue StoreUserDataWeakKeyOverwrite(
            Table weak,
            Script script,
            IUserDataDescriptor descriptor,
            out WeakReference<UserData> releasedWrapper
        )
        {
            LuaValue first = UserData.Create(script, new EqualityHost("value"), descriptor);
            LuaValue second = UserData.Create(script, new EqualityHost("value"), descriptor);
            releasedWrapper = new WeakReference<UserData>(second.UserData);
            weak.SetValue(first, LuaValue.NewNumber(1));
            weak.SetValue(second, LuaValue.NewNumber(2));
            return first;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference<Table> StoreHostWeakValueAndRemoveWeakMode(
            Table weak,
            Table meta
        )
        {
            Table value = new(weak.OwnerScript);
            WeakReference<Table> reference = new WeakReference<Table>(value);
            weak.Set(1, LuaValue.NewTable(value));
            meta.Set("__mode", LuaValue.NewString(""));
            return reference;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference<Table> StoreCallbackRetainingKey(Table weak)
        {
            Table key = new(weak.OwnerScript);
            WeakReference<Table> reference = new WeakReference<Table>(key);
            LuaValue callback = LuaValue.NewCallback(weak.OwnerScript, (context, arguments) =>
                LuaValue.NewTable(key)
            );
            weak.SetValue(LuaValue.NewTable(key), callback);
            return reference;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference<Table> CreateOrdinaryMetatabledTable(Script script)
        {
            Table meta = new(script);
            Table table = new(script);
            table.MetaTable = meta;
            return new WeakReference<Table>(table);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void CreateTemporaryMetatabledTables(Script script, int count)
        {
            Table meta = new(script);
            for (int i = 0; i < count; i++)
            {
                Table table = new(script);
                table.MetaTable = meta;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Table[] CreateRetainedMetatabledTables(Script script, int count)
        {
            Table meta = new(script);
            Table[] tables = new Table[count];
            for (int i = 0; i < count; i++)
            {
                Table table = new(script);
                table.MetaTable = meta;
                tables[i] = table;
            }

            return tables;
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
