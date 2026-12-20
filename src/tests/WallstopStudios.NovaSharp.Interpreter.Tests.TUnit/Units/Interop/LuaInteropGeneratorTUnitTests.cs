namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Interop
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Globalization;
    using System.IO;
    using System.Reflection;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Core;
    using global::WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using global::WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using global::WallstopStudios.NovaSharp.Tests.TestInfrastructure.LuaFixtures;
    using global::WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;
    using Microsoft.CodeAnalysis;
    using Microsoft.CodeAnalysis.CSharp;
    using Microsoft.CodeAnalysis.Emit;
    using WallstopStudios.NovaSharp.Interop.Generator;

    internal sealed class LuaInteropGeneratorTUnitTests
    {
        private static readonly Lazy<MetadataReference[]> CachedMetadataReferences =
            new Lazy<MetadataReference[]>(CreateMetadataReferences);

        [Test]
        public async Task GeneratorEmitsGoldenSourceForLuaObjectShape()
        {
            await AssertGeneratedSourceMatchesGolden(
                    PlayerApiSource,
                    "Fixtures.PlayerApi.NovaSharpLuaInterop.g.cs",
                    "PlayerApi.g.cs.txt"
                )
                .ConfigureAwait(false);
        }

        [Test]
        public async Task GeneratorEmitsGoldenSourceForCallShapes()
        {
            await AssertGeneratedSourceMatchesGolden(
                    OptionsApiSource,
                    "Fixtures.OptionsApi.NovaSharpLuaInterop.g.cs",
                    "OptionsApi.g.cs.txt"
                )
                .ConfigureAwait(false);
        }

        [Test]
        public async Task GeneratorEmitsGoldenSourceForLuaObjectStructShape()
        {
            await AssertGeneratedSourceMatchesGolden(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial struct CounterApi
    {
        [LuaMember]
        public int Count { get; set; }
    }
}
",
                    "Fixtures.CounterApi.NovaSharpLuaInterop.g.cs",
                    "CounterApi.g.cs.txt"
                )
                .ConfigureAwait(false);
        }

        [Test]
        public async Task GeneratorEmitsGoldenSourceForLuaObjectRecordShape()
        {
            await AssertGeneratedSourceMatchesGolden(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial record SaveApi
    {
        [LuaMember]
        public string Name { get; init; }
    }
}
",
                    "Fixtures.SaveApi.NovaSharpLuaInterop.g.cs",
                    "SaveApi.g.cs.txt"
                )
                .ConfigureAwait(false);
        }

        [Test]
        public async Task GeneratorEmitsGoldenSourceForLuaObjectRecordStructShape()
        {
            await AssertGeneratedSourceMatchesGolden(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial record struct CounterRecordApi
    {
        [LuaMember]
        public int Count { get; init; }
    }
}
",
                    "Fixtures.CounterRecordApi.NovaSharpLuaInterop.g.cs",
                    "CounterRecordApi.g.cs.txt"
                )
                .ConfigureAwait(false);
        }

        [Test]
        public async Task GeneratorSkipsInvalidNonPartialLuaObjectShapes()
        {
            GeneratedSourceResult[] generatedSources = RunGenerator(
                @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal class PlayerApi
    {
        [LuaMember]
        public int Health { get; set; }
    }
}
"
            );

            await Assert.That(generatedSources.Length).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task GeneratorSkipsStaticLuaObjectTypes()
        {
            // A static class cannot implement ILuaObject. The analyzer reports NS0003, and the
            // generator emits nothing, so RunGeneratorWithCompilation sees no compile errors.
            GeneratorOutput output = RunGeneratorWithCompilation(
                @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal static partial class MathApi
    {
        [LuaMember(""add"")]
        public static int Add(int left, int right)
        {
            return left + right;
        }
    }
}
"
            );

            await Assert.That(output.GeneratedSources.Length).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task GeneratorSkipsTypesWithHandWrittenCreateLuaValue()
        {
            // A second explicit CreateLuaValue would not compile; the analyzer reports NS0003.
            GeneratorOutput output = RunGeneratorWithCompilation(
                @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class ExplicitApi : ILuaObject
    {
        [LuaMember(""hp"")]
        public int Health { get; set; }

        LuaValue ILuaObject.CreateLuaValue(LuaEngine engine) { return default; }
    }
}
"
            );

            await Assert.That(output.GeneratedSources.Length).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task GeneratorDoesNotBindExplicitInterfaceProperties()
        {
            // An explicit interface property has no name the partial can call through
            // `instance`; the analyzer reports NS0003 and the binding omits it.
            GeneratorOutput output = RunGeneratorWithCompilation(
                @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    internal interface IRanked
    {
        int Rank { get; set; }
    }

    [LuaObject]
    internal partial class RankApi : IRanked
    {
        [LuaMember(""rank"")]
        int IRanked.Rank { get; set; }

        [LuaMember(""level"")]
        public int Level { get; set; }
    }
}
"
            );

            await Assert.That(output.GeneratedSources.Length).IsEqualTo(1).ConfigureAwait(false);
            string generated = output.GeneratedSources[0].SourceText.ToString();
            await Assert.That(generated).Contains("member:level").ConfigureAwait(false);
            await Assert.That(generated).DoesNotContain("member:rank").ConfigureAwait(false);
        }

        [Test]
        public async Task GeneratedEnumTablesAreStringKeyedAndSharedPerEngine()
        {
            GeneratorOutput output = RunGeneratorWithCompilation(PlayerApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type playerApiType = assembly.GetType("Fixtures.PlayerApi", throwOnError: true);

            using LuaEngine engine = LuaEngine.Create();
            BoundMembers destination = new BoundMembers(engine, playerApiType);

            // Each engine creates an enum's table once and serves it to every bound value.
            await Assert
                .That(destination.Get("Fixtures.Team") == destination.Get("Fixtures.Team"))
                .IsTrue()
                .ConfigureAwait(false);

            LuaValue teamValue = destination.Get("Fixtures.Team");
            LuaTable teamTable = teamValue.AsTable();

            await Assert.That(teamValue.Kind).IsEqualTo(LuaKind.Table).ConfigureAwait(false);
            await Assert.That(teamTable.Get("Red").AsInteger()).IsEqualTo(1).ConfigureAwait(false);
            await Assert.That(teamTable.Get("Blue").AsInteger()).IsEqualTo(2).ConfigureAwait(false);
        }

        [Test]
        public async Task GeneratedEnumTablesSupportSignedAndUnsignedEnumConstants()
        {
            GeneratorOutput output = RunGeneratorWithCompilation(EnumApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type enumApiType = assembly.GetType("Fixtures.EnumApi", throwOnError: true);
            PropertyInfo maskProperty = enumApiType.GetProperty("Mask");
            Type unsignedMaskType = assembly.GetType("Fixtures.UnsignedMask", throwOnError: true);

            await Assert.That(maskProperty).IsNotNull().ConfigureAwait(false);

            using LuaEngine engine = LuaEngine.Create();
            BoundMembers destination = new BoundMembers(engine, enumApiType);

            LuaTable signedModeTable = destination.Get("SignedMode").AsTable();
            LuaTable unsignedMaskTable = destination.Get("UnsignedMask").AsTable();

            await Assert
                .That(signedModeTable.Get("Negative").AsInteger())
                .IsEqualTo(-1)
                .ConfigureAwait(false);
            await Assert
                .That(signedModeTable.Get("Min").AsInteger())
                .IsEqualTo(long.MinValue)
                .ConfigureAwait(false);
            await Assert
                .That(unsignedMaskTable.Get("Low").AsInteger())
                .IsEqualTo(4)
                .ConfigureAwait(false);
            await Assert
                .That(unsignedMaskTable.Get("High").AsNumber())
                .IsEqualTo(9223372036854775808d)
                .ConfigureAwait(false);

            object enumApi = Activator.CreateInstance(enumApiType);
            engine.Globals.Set("EnumApi", engine.CreateObject((ILuaObject)enumApi));

            LuaValue highMaskResult = await engine
                .RunAsync("EnumApi.Mask = EnumApi.UnsignedMask.High; return EnumApi.Mask")
                .ConfigureAwait(false);
            LuaValue smallMaskOverflowCaught = await engine
                .RunAsync("return pcall(function() EnumApi.SmallMask = 256 end)")
                .ConfigureAwait(false);

            await Assert
                .That(highMaskResult.AsNumber())
                .IsEqualTo(9223372036854775808d)
                .ConfigureAwait(false);
            await Assert
                .That(maskProperty.GetValue(enumApi))
                .IsEqualTo(Enum.Parse(unsignedMaskType, "High"))
                .ConfigureAwait(false);
            await Assert.That(smallMaskOverflowCaught.AsBoolean()).IsFalse().ConfigureAwait(false);
        }

        [Test]
        public async Task GeneratedEnumTablesDisambiguateDuplicateSimpleEnumNames()
        {
            GeneratorOutput output = RunGeneratorWithCompilation(DuplicateEnumApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type collisionApiType = assembly.GetType("Fixtures.CollisionApi", throwOnError: true);

            using LuaEngine engine = LuaEngine.Create();
            BoundMembers destination = new BoundMembers(engine, collisionApiType);

            await Assert.That(destination.Get("Team").IsNil).IsTrue().ConfigureAwait(false);

            LuaTable firstTeamTable = destination.Get("Fixtures.First.Team").AsTable();
            LuaTable secondTeamTable = destination.Get("Fixtures.Second.Team").AsTable();

            await Assert
                .That(firstTeamTable.Get("Red").AsInteger())
                .IsEqualTo(1)
                .ConfigureAwait(false);
            await Assert
                .That(secondTeamTable.Get("Blue").AsInteger())
                .IsEqualTo(2)
                .ConfigureAwait(false);
        }

        [Test]
        public async Task GeneratedEnumTablesYieldToMemberNameCollisions()
        {
            GeneratorOutput output = RunGeneratorWithCompilation(MemberCollisionEnumApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type collisionApiType = assembly.GetType(
                "Fixtures.MemberCollisionApi",
                throwOnError: true
            );

            using LuaEngine engine = LuaEngine.Create();
            BoundMembers destination = new BoundMembers(engine, collisionApiType);

            await Assert
                .That(destination.Get("Team").AsInteger())
                .IsEqualTo(0)
                .ConfigureAwait(false);

            LuaTable teamTable = destination.Get("Fixtures.Team").AsTable();

            await Assert.That(teamTable.Get("Red").AsInteger()).IsEqualTo(1).ConfigureAwait(false);
        }

        [Test]
        public async Task GeneratedEnumTablesSkipIgnoredEnumsAndMembers()
        {
            GeneratorOutput output = RunGeneratorWithCompilation(IgnoredEnumApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type ignoreApiType = assembly.GetType("Fixtures.IgnoreApi", throwOnError: true);

            using LuaEngine engine = LuaEngine.Create();
            BoundMembers destination = new BoundMembers(engine, ignoreApiType);

            await Assert.That(destination.Get("IgnoredMode").IsNil).IsTrue().ConfigureAwait(false);

            LuaTable visibleModeTable = destination.Get("VisibleMode").AsTable();

            await Assert
                .That(visibleModeTable.Get("Shown").AsInteger())
                .IsEqualTo(1)
                .ConfigureAwait(false);
            await Assert.That(visibleModeTable.Get("Hidden").IsNil).IsTrue().ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task GeneratedRegistrationExposesEnumTablesAndMethodCallbacks(
            LuaCompatibilityVersion version
        )
        {
            GeneratorOutput output = RunGeneratorWithCompilation(PlayerApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type playerApiType = assembly.GetType("Fixtures.PlayerApi", throwOnError: true);
            object player = Activator.CreateInstance(playerApiType);
            PropertyInfo healthProperty = playerApiType.GetProperty("Health");
            PropertyInfo teamProperty = playerApiType.GetProperty("Team");

            await Assert.That(healthProperty).IsNotNull().ConfigureAwait(false);
            await Assert.That(teamProperty).IsNotNull().ConfigureAwait(false);

            using LuaEngine engine = LuaEngine.Create(
                new LuaEngineOptions { Version = LuaVersionData.ToFacadeVersion(version) }
            );
            engine.Globals.Set("player", engine.CreateObject((ILuaObject)player));

            LuaValue enumResult = await engine
                .RunAsync("return player['Fixtures.Team'].Red")
                .ConfigureAwait(false);
            LuaValue moveResult = await engine
                .RunAsync("return player:move(20, 22)")
                .ConfigureAwait(false);
            LuaValue healthResult = await engine
                .RunAsync("return player.Health")
                .ConfigureAwait(false);
            LuaValue healthSetResult = await engine
                .RunAsync("player.Health = 5; return player.Health")
                .ConfigureAwait(false);
            LuaValue teamSetResult = await engine
                .RunAsync("player.Team = player['Fixtures.Team'].Blue; return player.Team")
                .ConfigureAwait(false);
            LuaValue tostringResult = await engine
                .RunAsync("return tostring(player)")
                .ConfigureAwait(false);
            LuaValue arityErrorCaught = await engine
                .RunAsync("return pcall(function() player:move(1) end)")
                .ConfigureAwait(false);
            LuaValue typeErrorCaught = await engine
                .RunAsync("return pcall(function() player:move('x', 1) end)")
                .ConfigureAwait(false);
            LuaValue setterTypeErrorCaught = await engine
                .RunAsync("return pcall(function() player.Health = 'x' end)")
                .ConfigureAwait(false);
            LuaValue unknownSetterErrorCaught = await engine
                .RunAsync("return pcall(function() player.Unknown = 1 end)")
                .ConfigureAwait(false);
            LuaValue numericIndexIsNil = await engine
                .RunAsync("return player[1] == nil")
                .ConfigureAwait(false);
            LuaValue numericSetterHasFocusedError = await engine
                .RunAsync(
                    "local ok, err = pcall(function() player[1] = 2 end); return not ok and string.find(tostring(err), 'Lua member keys must be strings.', 1, true) ~= nil"
                )
                .ConfigureAwait(false);

            await Assert.That(enumResult.AsInteger()).IsEqualTo(1).ConfigureAwait(false);
            await Assert.That(moveResult.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
            await Assert.That(healthResult.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
            await Assert.That(healthSetResult.AsInteger()).IsEqualTo(5).ConfigureAwait(false);
            await Assert.That(teamSetResult.AsInteger()).IsEqualTo(2).ConfigureAwait(false);
            await Assert.That(tostringResult.AsString()).IsEqualTo("player").ConfigureAwait(false);
            await Assert.That(arityErrorCaught.AsBoolean()).IsFalse().ConfigureAwait(false);
            await Assert.That(typeErrorCaught.AsBoolean()).IsFalse().ConfigureAwait(false);
            await Assert.That(setterTypeErrorCaught.AsBoolean()).IsFalse().ConfigureAwait(false);
            await Assert.That(unknownSetterErrorCaught.AsBoolean()).IsFalse().ConfigureAwait(false);
            await Assert.That(numericIndexIsNil.AsBoolean()).IsTrue().ConfigureAwait(false);
            await Assert
                .That(numericSetterHasFocusedError.AsBoolean())
                .IsTrue()
                .ConfigureAwait(false);
            await Assert
                .That((int)healthProperty.GetValue(player))
                .IsEqualTo(5)
                .ConfigureAwait(false);
            await Assert
                .That(Convert.ToInt32(teamProperty.GetValue(player), CultureInfo.InvariantCulture))
                .IsEqualTo(2)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task GeneratedMethodsTakeTheBoundValueAsSelf(LuaCompatibilityVersion version)
        {
            GeneratorOutput output = RunGeneratorWithCompilation(PlayerApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type playerApiType = assembly.GetType("Fixtures.PlayerApi", throwOnError: true);
            ILuaObject player = (ILuaObject)Activator.CreateInstance(playerApiType);
            ILuaObject other = (ILuaObject)Activator.CreateInstance(playerApiType);
            PropertyInfo healthProperty = playerApiType.GetProperty("Health");

            using LuaEngine engine = LuaEngine.Create(
                new LuaEngineOptions { Version = LuaVersionData.ToFacadeVersion(version) }
            );
            engine.Globals.Set("player", engine.CreateObject(player));
            engine.Globals.Set("other", engine.CreateObject(other));
            LuaFixtureHelper fixture = new LuaFixtureHelper(
                nameof(LuaInteropGeneratorTUnitTests),
                nameof(GeneratedMethodsTakeTheBoundValueAsSelf)
            );

            LuaValue health = await engine
                .RunAsync(fixture.LoadFixtureContent())
                .ConfigureAwait(false);

            await Assert.That(health.AsInteger()).IsEqualTo(10).ConfigureAwait(false);
            await Assert
                .That((int)healthProperty.GetValue(player))
                .IsEqualTo(10)
                .ConfigureAwait(false);
            await Assert
                .That((int)healthProperty.GetValue(other))
                .IsEqualTo(2)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        // Shared runtime state touched by tests running in parallel can charge a one-off
        // allocation (664 B on Linux) to the measuring thread; serial runs measure 0 B.
        [global::TUnit.Core.NotInParallel]
        public async Task GeneratedMethodCallsAndReadsDoNotAllocate(LuaCompatibilityVersion version)
        {
            GeneratorOutput output = RunGeneratorWithCompilation(PlayerApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type playerApiType = assembly.GetType("Fixtures.PlayerApi", throwOnError: true);
            ILuaObject player = (ILuaObject)Activator.CreateInstance(playerApiType);

            using LuaEngine engine = LuaEngine.Create(
                new LuaEngineOptions { Version = LuaVersionData.ToFacadeVersion(version) }
            );
            LuaValue playerValue = engine.CreateObject(player);
            LuaFixtureHelper fixture = new LuaFixtureHelper(
                nameof(LuaInteropGeneratorTUnitTests),
                nameof(GeneratedMethodCallsAndReadsDoNotAllocate)
            );
            LuaFunction loop = (
                await engine.RunAsync(fixture.LoadFixtureContent()).ConfigureAwait(false)
            ).AsFunction();

            // Warm up method creation and the call paths before measuring.
            engine.Call(loop, playerValue, LuaValue.FromInteger(100));
            long before = GC.GetAllocatedBytesForCurrentThread();
            LuaValue result = engine.Call(loop, playerValue, LuaValue.FromInteger(10_000));
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            await Assert.That(result.AsInteger()).IsEqualTo(0).ConfigureAwait(false);
            await Assert
                .That(allocated)
                .IsLessThan(1_000)
                .Because("method lookup, calls, and property reads must not allocate per call")
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task GeneratedMethodsAreFunctionsOfTheEngine(LuaCompatibilityVersion version)
        {
            GeneratorOutput output = RunGeneratorWithCompilation(PlayerApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type playerApiType = assembly.GetType("Fixtures.PlayerApi", throwOnError: true);
            ILuaObject player = (ILuaObject)Activator.CreateInstance(playerApiType);
            PropertyInfo healthProperty = playerApiType.GetProperty("Health");
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
            };

            using LuaEngine engine = LuaEngine.Create(options);
            LuaValue playerValue = engine.CreateObject(player);
            engine.Globals.Set("player", playerValue);
            engine.Globals.Set(
                "apply",
                engine.CreateCallback(
                    static (context, args) =>
                        context.Engine.Call(args[0].AsFunction(), args.Slice(1))
                )
            );
            LuaFixtureHelper fixture = new LuaFixtureHelper(
                nameof(LuaInteropGeneratorTUnitTests),
                nameof(GeneratedMethodsAreFunctionsOfTheEngine)
            );

            LuaValue applied = await engine
                .RunAsync(fixture.LoadFixtureContent())
                .ConfigureAwait(false);
            LuaValue move = await engine.RunAsync("return player.move").ConfigureAwait(false);
            LuaValue called = engine.Call(
                move.AsFunction(),
                playerValue,
                LuaValue.FromInteger(1),
                LuaValue.FromInteger(1)
            );

            // Each engine creates its own method values, so a second engine's are its functions.
            using LuaEngine second = LuaEngine.Create(options);
            second.Globals.Set("player", second.CreateObject(player));
            LuaValue secondMove = await second.RunAsync("return player.move").ConfigureAwait(false);
            LuaValue secondCalled = second.Call(
                secondMove.AsFunction(),
                second.Globals.Get("player"),
                LuaValue.FromInteger(1),
                LuaValue.FromInteger(1)
            );

            await Assert.That(applied.AsInteger()).IsEqualTo(7).ConfigureAwait(false);
            await Assert.That(called.AsInteger()).IsEqualTo(9).ConfigureAwait(false);
            await Assert.That(secondCalled.AsInteger()).IsEqualTo(11).ConfigureAwait(false);
            await Assert
                .That((int)healthProperty.GetValue(player))
                .IsEqualTo(11)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task GeneratedBindingsIncludeInheritedMembers(LuaCompatibilityVersion version)
        {
            GeneratorOutput output = RunGeneratorWithCompilation(HierarchyApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type unitApiType = assembly.GetType("Fixtures.UnitApi", throwOnError: true);
            Type bossApiType = assembly.GetType("Fixtures.BossApi", throwOnError: true);
            ILuaObject boss = (ILuaObject)Activator.CreateInstance(bossApiType);
            ILuaObject unit = (ILuaObject)Activator.CreateInstance(unitApiType);
            MethodInfo createObject = typeof(LuaEngine)
                .GetMethod(nameof(LuaEngine.CreateObject))
                .MakeGenericMethod(unitApiType);

            using LuaEngine engine = LuaEngine.Create(
                new LuaEngineOptions { Version = LuaVersionData.ToFacadeVersion(version) }
            );
            engine.Globals.Set("boss", engine.CreateObject(boss));
            engine.Globals.Set("unit", engine.CreateObject(unit));
            engine.Globals.Set(
                "asUnit",
                (LuaValue)createObject.Invoke(engine, new object[] { boss })
            );
            LuaFixtureHelper fixture = new LuaFixtureHelper(
                nameof(LuaInteropGeneratorTUnitTests),
                nameof(GeneratedBindingsIncludeInheritedMembers)
            );

            LuaValue health = await engine
                .RunAsync(fixture.LoadFixtureContent())
                .ConfigureAwait(false);

            await Assert.That(health.AsInteger()).IsEqualTo(90).ConfigureAwait(false);
            await Assert
                .That((int)unitApiType.GetField("Count").GetValue(null))
                .IsEqualTo(7)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task CreateObjectValuesForOneInstanceAreEqual(LuaCompatibilityVersion version)
        {
            GeneratorOutput output = RunGeneratorWithCompilation(PlayerApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type playerApiType = assembly.GetType("Fixtures.PlayerApi", throwOnError: true);
            ILuaObject player = (ILuaObject)Activator.CreateInstance(playerApiType);
            PropertyInfo healthProperty = playerApiType.GetProperty("Health");

            using LuaEngine engine = LuaEngine.Create(
                new LuaEngineOptions { Version = LuaVersionData.ToFacadeVersion(version) }
            );
            healthProperty.SetValue(player, 40);
            engine.Globals.Set("first", engine.CreateObject(player));
            engine.Globals.Set("second", engine.CreateObject(player));
            LuaFixtureHelper fixture = new LuaFixtureHelper(
                nameof(LuaInteropGeneratorTUnitTests),
                nameof(CreateObjectValuesForOneInstanceAreEqual)
            );

            LuaValue secondHealth = await engine
                .RunAsync(fixture.LoadFixtureContent())
                .ConfigureAwait(false);

            await Assert.That(secondHealth.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
            await Assert
                .That((int)healthProperty.GetValue(player))
                .IsEqualTo(42)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task GeneratedOptionalParametersUseCSharpDefaults(
            LuaCompatibilityVersion version
        )
        {
            GeneratorOutput output = RunGeneratorWithCompilation(OptionsApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type optionsApiType = assembly.GetType("Fixtures.OptionsApi", throwOnError: true);
            ILuaObject options = (ILuaObject)Activator.CreateInstance(optionsApiType);

            using LuaEngine engine = LuaEngine.Create(
                new LuaEngineOptions { Version = LuaVersionData.ToFacadeVersion(version) }
            );
            engine.Globals.Set("options", engine.CreateObject(options));
            LuaFixtureHelper fixture = new LuaFixtureHelper(
                nameof(LuaInteropGeneratorTUnitTests),
                nameof(GeneratedOptionalParametersUseCSharpDefaults)
            );

            LuaValue result = await engine
                .RunAsync(fixture.LoadFixtureContent())
                .ConfigureAwait(false);

            await Assert.That(result.AsBoolean()).IsTrue().ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task GeneratedOverloadsDispatchByArgumentCount(LuaCompatibilityVersion version)
        {
            GeneratorOutput output = RunGeneratorWithCompilation(OptionsApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type optionsApiType = assembly.GetType("Fixtures.OptionsApi", throwOnError: true);
            ILuaObject options = (ILuaObject)Activator.CreateInstance(optionsApiType);

            using LuaEngine engine = LuaEngine.Create(
                new LuaEngineOptions { Version = LuaVersionData.ToFacadeVersion(version) }
            );
            engine.Globals.Set("options", engine.CreateObject(options));
            LuaFixtureHelper fixture = new LuaFixtureHelper(
                nameof(LuaInteropGeneratorTUnitTests),
                nameof(GeneratedOverloadsDispatchByArgumentCount)
            );

            LuaValue result = await engine
                .RunAsync(fixture.LoadFixtureContent())
                .ConfigureAwait(false);

            await Assert.That(result.AsBoolean()).IsTrue().ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task GeneratedMetamethodsRunFromTheTypeMetatable(
            LuaCompatibilityVersion version
        )
        {
            GeneratorOutput output = RunGeneratorWithCompilation(VectorApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type vectorApiType = assembly.GetType("Fixtures.VectorApi", throwOnError: true);
            object closable = Activator.CreateInstance(vectorApiType, 1d, 2d);
            ILuaObject first = (ILuaObject)Activator.CreateInstance(vectorApiType, 1d, 2d);

            using LuaEngine engine = LuaEngine.Create(
                new LuaEngineOptions { Version = LuaVersionData.ToFacadeVersion(version) }
            );
            engine.Globals.Set("a", engine.CreateObject(first));
            engine.Globals.Set("again", engine.CreateObject(first));
            engine.Globals.Set(
                "b",
                engine.CreateObject((ILuaObject)Activator.CreateInstance(vectorApiType, 3d, 4d))
            );
            engine.Globals.Set("closable", engine.CreateObject((ILuaObject)closable));
            engine.Globals.Set(
                "point",
                engine.CreateObject(
                    (ILuaObject)
                        Activator.CreateInstance(
                            assembly.GetType("Fixtures.PointApi", throwOnError: true)
                        )
                )
            );
            LuaFixtureHelper fixture = new LuaFixtureHelper(
                nameof(LuaInteropGeneratorTUnitTests),
                nameof(GeneratedMetamethodsRunFromTheTypeMetatable)
            );

            LuaValue result = await engine
                .RunAsync(fixture.LoadFixtureContent())
                .ConfigureAwait(false);

            await Assert.That(result.AsBoolean()).IsTrue().ConfigureAwait(false);
            await Assert
                .That((bool)vectorApiType.GetProperty("Closed").GetValue(closable))
                .IsEqualTo(version >= LuaCompatibilityVersion.Lua54)
                .ConfigureAwait(false);

            // Only the three comparisons of distinct vectors reach __eq.
            await Assert
                .That((int)vectorApiType.GetField("EqualCalls").GetValue(null))
                .IsEqualTo(3)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task GeneratedStaticMembersAreSharedByBoundValues(
            LuaCompatibilityVersion version
        )
        {
            GeneratorOutput output = RunGeneratorWithCompilation(OptionsApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type optionsApiType = assembly.GetType("Fixtures.OptionsApi", throwOnError: true);
            FieldInfo spawnedField = optionsApiType.GetField("Spawned");

            using LuaEngine engine = LuaEngine.Create(
                new LuaEngineOptions { Version = LuaVersionData.ToFacadeVersion(version) }
            );
            engine.Globals.Set(
                "a",
                engine.CreateObject((ILuaObject)Activator.CreateInstance(optionsApiType))
            );
            engine.Globals.Set(
                "b",
                engine.CreateObject((ILuaObject)Activator.CreateInstance(optionsApiType))
            );
            LuaFixtureHelper fixture = new LuaFixtureHelper(
                nameof(LuaInteropGeneratorTUnitTests),
                nameof(GeneratedStaticMembersAreSharedByBoundValues)
            );

            LuaValue result = await engine
                .RunAsync(fixture.LoadFixtureContent())
                .ConfigureAwait(false);

            await Assert.That(result.AsBoolean()).IsTrue().ConfigureAwait(false);
            await Assert.That((int)spawnedField.GetValue(null)).IsEqualTo(4).ConfigureAwait(false);
        }

        [Test]
        public async Task GeneratedBindingsAddNoPublicStaticMembers()
        {
            GeneratorOutput output = RunGeneratorWithCompilation(PlayerApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type playerApiType = assembly.GetType("Fixtures.PlayerApi", throwOnError: true);
            MethodInfo[] publicStatics = playerApiType.GetMethods(
                BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly
            );

            await Assert.That(publicStatics.Length).IsEqualTo(0).ConfigureAwait(false);
            await Assert
                .That(typeof(ILuaObject).IsAssignableFrom(playerApiType))
                .IsTrue()
                .ConfigureAwait(false);
        }

        [Test]
        public async Task GeneratedRegistrationBindsFieldsWithLiveTableAccess()
        {
            GeneratorOutput output = RunGeneratorWithCompilation(FieldApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type fieldApiType = assembly.GetType("Fixtures.FieldApi", throwOnError: true);
            object fieldApi = Activator.CreateInstance(fieldApiType);
            FieldInfo countField = fieldApiType.GetField("count");

            await Assert.That(countField).IsNotNull().ConfigureAwait(false);

            using LuaEngine engine = LuaEngine.Create();
            engine.Globals.Set("fields", engine.CreateObject((ILuaObject)fieldApi));

            LuaValue countResult = await engine
                .RunAsync("fields.Count = 12; return fields.Count")
                .ConfigureAwait(false);
            LuaValue readonlyResult = await engine
                .RunAsync("return fields.ReadOnlyCount")
                .ConfigureAwait(false);
            LuaValue readonlySetterCaught = await engine
                .RunAsync("return pcall(function() fields.ReadOnlyCount = 1 end)")
                .ConfigureAwait(false);

            await Assert.That(countResult.AsInteger()).IsEqualTo(12).ConfigureAwait(false);
            await Assert.That(readonlyResult.AsInteger()).IsEqualTo(7).ConfigureAwait(false);
            await Assert.That(readonlySetterCaught.AsBoolean()).IsFalse().ConfigureAwait(false);
            await Assert
                .That((int)countField.GetValue(fieldApi))
                .IsEqualTo(12)
                .ConfigureAwait(false);
        }

        [Test]
        public async Task GeneratedRegistrationEscapesCSharpKeywordMemberNames()
        {
            GeneratorOutput output = RunGeneratorWithCompilation(KeywordMemberApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type keywordApiType = assembly.GetType("Fixtures.KeywordApi", throwOnError: true);
            object keywordApi = Activator.CreateInstance(keywordApiType);

            using LuaEngine engine = LuaEngine.Create();
            engine.Globals.Set("keyword", engine.CreateObject((ILuaObject)keywordApi));

            LuaValue result = await engine.RunAsync("return keyword:event()").ConfigureAwait(false);

            await Assert.That(result.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
        }

        [Test]
        public async Task GeneratedRegistrationPreservesUnsignedIntegerReturnsWhenPossible()
        {
            GeneratorOutput output = RunGeneratorWithCompilation(UnsignedReturnApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type numberApiType = assembly.GetType("Fixtures.NumberApi", throwOnError: true);
            object numberApi = Activator.CreateInstance(numberApiType);

            using LuaEngine engine = LuaEngine.Create();
            engine.Globals.Set("numbers", engine.CreateObject((ILuaObject)numberApi));

            LuaValue u32 = await engine.RunAsync("return numbers:u32()").ConfigureAwait(false);
            LuaValue u64Low = await engine
                .RunAsync("return numbers:u64low()")
                .ConfigureAwait(false);
            LuaValue u64High = await engine
                .RunAsync("return numbers:u64high()")
                .ConfigureAwait(false);

            await Assert.That(u32.AsInteger()).IsEqualTo(4000000000L).ConfigureAwait(false);
            await Assert.That(u64Low.AsInteger()).IsEqualTo(42L).ConfigureAwait(false);
            await Assert
                .That(u64High.AsNumber())
                .IsEqualTo(9223372036854775808d)
                .ConfigureAwait(false);
        }

        [Test]
        public async Task GeneratedRegistrationPassesAndReturnsFacadeValues()
        {
            GeneratorOutput output = RunGeneratorWithCompilation(FacadeValueApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type callableApiType = assembly.GetType("Fixtures.CallableApi", throwOnError: true);
            object callableApi = Activator.CreateInstance(callableApiType);

            using LuaEngine engine = LuaEngine.Create();
            engine.Globals.Set("callable", engine.CreateObject((ILuaObject)callableApi));

            LuaValue invokeResult = await engine
                .RunAsync("return callable:invoke(function() return 42 end)")
                .ConfigureAwait(false);
            LuaValue echoFunctionResult = await engine
                .RunAsync("return callable:echoFunction(function() return 42 end)()")
                .ConfigureAwait(false);
            LuaValue echoTableResult = await engine
                .RunAsync("local t = { x = 42 }; return callable:echoTable(t).x")
                .ConfigureAwait(false);
            LuaValue echoCoroutineResult = await engine
                .RunAsync(
                    "local co = coroutine.create(function() return 42 end); return type(callable:echoCoroutine(co))"
                )
                .ConfigureAwait(false);

            await Assert.That(invokeResult.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
            await Assert.That(echoFunctionResult.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
            await Assert.That(echoTableResult.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
            await Assert
                .That(echoCoroutineResult.AsString())
                .IsEqualTo("thread")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task GeneratedRegistrationEmitsReadonlyStructMethodCallbacks()
        {
            GeneratorOutput output = RunGeneratorWithCompilation(ReadonlyStructApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type counterApiType = assembly.GetType(
                "Fixtures.ReadonlyCounterApi",
                throwOnError: true
            );
            object counterApi = Activator.CreateInstance(counterApiType, new object[] { 42 });

            using LuaEngine engine = LuaEngine.Create();
            LuaValue counter = engine.CreateObject((ILuaObject)counterApi);
            engine.Globals.Set("counter", counter);

            LuaValue result = await engine.RunAsync("return counter:count()").ConfigureAwait(false);

            // Reading the value back returns a copy of the bound struct, not its storage.
            bool read = TryGetBoundObject(counter, counterApiType, out object readObject);

            await Assert.That(result.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
            await Assert.That(read).IsTrue().ConfigureAwait(false);
            await Assert.That(readObject).IsEqualTo(counterApi).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task GeneratedMutableStructMembersChangeOnlyTheBoundCopy(
            LuaCompatibilityVersion version
        )
        {
            GeneratorOutput output = RunGeneratorWithCompilation(MutableStructApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type counterApiType = assembly.GetType(
                "Fixtures.MutableCounterApi",
                throwOnError: true
            );
            object counterApi = Activator.CreateInstance(counterApiType, new object[] { 0 });
            object otherApi = Activator.CreateInstance(counterApiType, new object[] { 10 });
            PropertyInfo countProperty = counterApiType.GetProperty("Count");

            using LuaEngine engine = LuaEngine.Create(
                new LuaEngineOptions { Version = LuaVersionData.ToFacadeVersion(version) }
            );
            engine.Globals.Set("counter", engine.CreateObject((ILuaObject)counterApi));
            engine.Globals.Set("other", engine.CreateObject((ILuaObject)otherApi));
            LuaFixtureHelper fixture = new LuaFixtureHelper(
                nameof(LuaInteropGeneratorTUnitTests),
                nameof(GeneratedMutableStructMembersChangeOnlyTheBoundCopy)
            );

            LuaValue result = await engine
                .RunAsync(fixture.LoadFixtureContent())
                .ConfigureAwait(false);

            await Assert.That(result.AsInteger()).IsEqualTo(11).ConfigureAwait(false);
            await Assert
                .That((int)countProperty.GetValue(counterApi))
                .IsEqualTo(0)
                .ConfigureAwait(false);
            await Assert
                .That((int)countProperty.GetValue(otherApi))
                .IsEqualTo(10)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task GeneratedHostCallbacksReadBoundObjects(LuaCompatibilityVersion version)
        {
            GeneratorOutput output = RunGeneratorWithCompilation(PlayerApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type playerApiType = assembly.GetType("Fixtures.PlayerApi", throwOnError: true);
            ILuaObject player = (ILuaObject)Activator.CreateInstance(playerApiType);
            PropertyInfo healthProperty = playerApiType.GetProperty("Health");
            healthProperty.SetValue(player, 42);

            using LuaEngine engine = LuaEngine.Create(
                new LuaEngineOptions { Version = LuaVersionData.ToFacadeVersion(version) }
            );
            engine.Globals.Set("player", engine.CreateObject(player));
            engine.Globals.Set(
                "readHealth",
                engine.CreateCallback(
                    (context, args) =>
                    {
                        if (
                            args.Length == 0
                            || !TryGetBoundObject(args[0], playerApiType, out object bound)
                        )
                        {
                            throw new LuaRuntimeException("expected a bound player");
                        }

                        return LuaValue.FromInteger((int)healthProperty.GetValue(bound));
                    },
                    "readHealth"
                )
            );
            LuaFixtureHelper fixture = new LuaFixtureHelper(
                nameof(LuaInteropGeneratorTUnitTests),
                nameof(GeneratedHostCallbacksReadBoundObjects)
            );

            LuaValue result = await engine
                .RunAsync(fixture.LoadFixtureContent())
                .ConfigureAwait(false);

            await Assert.That(result.AsInteger()).IsEqualTo(77).ConfigureAwait(false);
            await Assert
                .That((int)healthProperty.GetValue(player))
                .IsEqualTo(77)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task GeneratedObjectReadsRecoverBoundInstances(LuaCompatibilityVersion version)
        {
            GeneratorOutput output = RunGeneratorWithCompilation(HierarchyApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type unitApiType = assembly.GetType("Fixtures.UnitApi", throwOnError: true);
            Type bossApiType = assembly.GetType("Fixtures.BossApi", throwOnError: true);
            ILuaObject boss = (ILuaObject)Activator.CreateInstance(bossApiType);
            ILuaObject unit = (ILuaObject)Activator.CreateInstance(unitApiType);

            using LuaEngine engine = LuaEngine.Create(
                new LuaEngineOptions { Version = LuaVersionData.ToFacadeVersion(version) }
            );
            LuaValue bossValue = engine.CreateObject(boss);
            LuaValue unitValue = engine.CreateObject(unit);
            LuaValue reflected = UserData.Create(boss, new CustomHostDescriptor());

            bool readBase = TryGetBoundObject(bossValue, unitApiType, out object baseInstance);
            bool readWrong = TryGetBoundObject(unitValue, bossApiType, out object wrongInstance);
            bool readScalar = TryGetBoundObject(
                LuaValue.FromInteger(1),
                unitApiType,
                out object scalarInstance
            );
            bool readReflected = TryGetBoundObject(
                reflected,
                bossApiType,
                out object reflectedInstance
            );

            await Assert.That(readBase).IsTrue().ConfigureAwait(false);
            await Assert.That(ReferenceEquals(baseInstance, boss)).IsTrue().ConfigureAwait(false);
            await Assert.That(readWrong).IsFalse().ConfigureAwait(false);
            await Assert.That(wrongInstance).IsNull().ConfigureAwait(false);
            await Assert.That(readScalar).IsFalse().ConfigureAwait(false);
            await Assert.That(scalarInstance).IsNull().ConfigureAwait(false);
            await Assert.That(readReflected).IsFalse().ConfigureAwait(false);
            await Assert.That(reflectedInstance).IsNull().ConfigureAwait(false);

            using LuaEngine foreign = LuaEngine.Create();
            await Assert
                .That(() => foreign.Globals.Set("foreign", bossValue))
                .Throws<InvalidOperationException>()
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task GeneratedValueTypeObjectReadsReturnCopies(LuaCompatibilityVersion version)
        {
            GeneratorOutput output = RunGeneratorWithCompilation(MutableStructApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type counterApiType = assembly.GetType(
                "Fixtures.MutableCounterApi",
                throwOnError: true
            );
            object counterApi = Activator.CreateInstance(counterApiType, new object[] { 0 });
            PropertyInfo countProperty = counterApiType.GetProperty("Count");

            using LuaEngine engine = LuaEngine.Create(
                new LuaEngineOptions { Version = LuaVersionData.ToFacadeVersion(version) }
            );
            LuaValue counter = engine.CreateObject((ILuaObject)counterApi);
            engine.Globals.Set("counter", counter);
            await engine.RunAsync("counter:increment(); counter:increment()").ConfigureAwait(false);

            bool firstRead = TryGetBoundObject(counter, counterApiType, out object first);
            await engine.RunAsync("counter.count = 9").ConfigureAwait(false);
            bool secondRead = TryGetBoundObject(counter, counterApiType, out object second);

            await Assert.That(firstRead).IsTrue().ConfigureAwait(false);
            await Assert.That(secondRead).IsTrue().ConfigureAwait(false);
            await Assert
                .That((int)countProperty.GetValue(first))
                .IsEqualTo(2)
                .ConfigureAwait(false);
            await Assert
                .That((int)countProperty.GetValue(second))
                .IsEqualTo(9)
                .ConfigureAwait(false);
            await Assert
                .That((int)countProperty.GetValue(counterApi))
                .IsEqualTo(0)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task GeneratedBindingsRejectUserDataFromOtherDescriptors(
            LuaCompatibilityVersion version
        )
        {
            GeneratorOutput output = RunGeneratorWithCompilation(HierarchyApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type unitApiType = assembly.GetType("Fixtures.UnitApi", throwOnError: true);
            Type bossApiType = assembly.GetType("Fixtures.BossApi", throwOnError: true);
            ILuaObject boss = (ILuaObject)Activator.CreateInstance(bossApiType);
            ILuaObject unit = (ILuaObject)Activator.CreateInstance(unitApiType);

            using LuaEngine engine = LuaEngine.Create(
                new LuaEngineOptions { Version = LuaVersionData.ToFacadeVersion(version) }
            );
            engine.Globals.Set("boss", engine.CreateObject(boss));
            engine.Globals.Set("unit", engine.CreateObject(unit));
            engine.Globals.Set("reflected", UserData.Create(boss, new CustomHostDescriptor()));
            LuaFixtureHelper fixture = new LuaFixtureHelper(
                nameof(LuaInteropGeneratorTUnitTests),
                nameof(GeneratedBindingsRejectUserDataFromOtherDescriptors)
            );

            LuaValue result = await engine
                .RunAsync(fixture.LoadFixtureContent())
                .ConfigureAwait(false);

            await Assert.That(result.AsBoolean()).IsTrue().ConfigureAwait(false);
        }

        [Test]
        public async Task GeneratedRegistrationPrefersDispatchableDuplicateLuaMember()
        {
            GeneratorOutput output = RunGeneratorWithCompilation(DuplicateLuaNameApiSource);
            Assembly assembly = EmitAssembly(output.Compilation);
            Type duplicateApiType = assembly.GetType("Fixtures.DuplicateApi", throwOnError: true);
            object duplicateApi = Activator.CreateInstance(duplicateApiType);

            using LuaEngine engine = LuaEngine.Create();
            engine.Globals.Set("duplicates", engine.CreateObject((ILuaObject)duplicateApi));

            LuaValue result = await engine
                .RunAsync("return duplicates:value()")
                .ConfigureAwait(false);

            await Assert.That(result.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
        }

        [Test]
        public async Task GeneratedSourceUsesDirectDispatchWithoutReflection()
        {
            GeneratedSourceResult[] generatedSources = RunGenerator(PlayerApiSource);

            await Assert.That(generatedSources.Length).IsEqualTo(1).ConfigureAwait(false);

            string generated = generatedSources[0].SourceText.ToString();
            await Assert.That(generated).DoesNotContain("Dictionary").ConfigureAwait(false);
            await Assert.That(generated).DoesNotContain("MethodInfo").ConfigureAwait(false);
            await Assert.That(generated).DoesNotContain("System.Reflection").ConfigureAwait(false);
            await Assert.That(generated).DoesNotContain("BindingFlags").ConfigureAwait(false);
        }

        /// <summary>
        /// Reads the members of one bound instance through Lua, as scripts see them.
        /// </summary>
        private sealed class BoundMembers
        {
            private readonly LuaEngine _engine;

            public BoundMembers(LuaEngine engine, Type boundType)
            {
                _engine = engine;
                engine.Globals.Set(
                    "bound",
                    engine.CreateObject((ILuaObject)Activator.CreateInstance(boundType))
                );
            }

            public LuaValue Get(string name)
            {
                _engine.Globals.Set("memberName", name);
                return _engine.Run("return bound[memberName]");
            }
        }

        private static bool TryGetBoundObject(LuaValue value, Type boundType, out object instance)
        {
            MethodInfo method = typeof(LuaValue).GetMethod("TryGetObject");
            if (method == null)
            {
                instance = null;
                return false;
            }

            object[] arguments = { null };
            bool found = (bool)method.MakeGenericMethod(boundType).Invoke(value, arguments);
            instance = arguments[0];
            return found;
        }

        private static async Task AssertGeneratedSourceMatchesGolden(
            string source,
            string expectedHintName,
            string goldenFileName
        )
        {
            GeneratedSourceResult[] generatedSources = RunGenerator(source);

            await Assert.That(generatedSources.Length).IsEqualTo(1).ConfigureAwait(false);
            await Assert
                .That(generatedSources[0].HintName)
                .IsEqualTo(expectedHintName)
                .ConfigureAwait(false);

            string actual = NormalizeLineEndings(generatedSources[0].SourceText.ToString());
            string expected = LoadGoldenSource(goldenFileName);
            await Assert.That(actual).IsEqualTo(expected).ConfigureAwait(false);
        }

        private static GeneratedSourceResult[] RunGenerator(string source)
        {
            return RunGeneratorWithCompilation(source).GeneratedSources;
        }

        private static GeneratorOutput RunGeneratorWithCompilation(string source)
        {
            CSharpParseOptions parseOptions = CSharpParseOptions.Default.WithLanguageVersion(
                LanguageVersion.CSharp10
            );
            CSharpCompilation compilation = CreateCompilation(source, parseOptions);
            ThrowIfCompilationHasErrors(compilation.GetDiagnostics());

            ISourceGenerator generator = new LuaInteropSourceGenerator().AsSourceGenerator();
            GeneratorDriver driver = CSharpGeneratorDriver.Create(
                new[] { generator },
                parseOptions: parseOptions
            );
            driver = driver.RunGeneratorsAndUpdateCompilation(
                compilation,
                out Compilation outputCompilation,
                out ImmutableArray<Diagnostic> generatorDiagnostics
            );
            ThrowIfCompilationHasErrors(generatorDiagnostics);
            ThrowIfCompilationHasErrors(outputCompilation.GetDiagnostics());

            GeneratorDriverRunResult runResult = driver.GetRunResult();
            if (runResult.Results.Length == 0)
            {
                return new GeneratorOutput(Array.Empty<GeneratedSourceResult>(), outputCompilation);
            }

            ImmutableArray<GeneratedSourceResult> generatedSources = runResult
                .Results[0]
                .GeneratedSources;
            GeneratedSourceResult[] results = new GeneratedSourceResult[generatedSources.Length];
            generatedSources.CopyTo(results);
            return new GeneratorOutput(results, outputCompilation);
        }

        private static CSharpCompilation CreateCompilation(
            string source,
            CSharpParseOptions parseOptions
        )
        {
            CSharpCompilationOptions compilationOptions = new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                allowUnsafe: true
            );
            return CSharpCompilation.Create(
                "LuaInteropGeneratorFixture",
                new[] { CSharpSyntaxTree.ParseText(source, parseOptions) },
                GetMetadataReferences(),
                compilationOptions
            );
        }

        private static void ThrowIfCompilationHasErrors(ImmutableArray<Diagnostic> diagnostics)
        {
            List<Diagnostic> compilerErrors = new List<Diagnostic>();
            foreach (Diagnostic diagnostic in diagnostics)
            {
                if (diagnostic.Severity == DiagnosticSeverity.Error)
                {
                    compilerErrors.Add(diagnostic);
                }
            }

            if (compilerErrors.Count == 0)
            {
                return;
            }

            throw new InvalidOperationException(
                "Generator fixture failed to compile:"
                    + Environment.NewLine
                    + string.Join(Environment.NewLine, compilerErrors)
            );
        }

        private static Assembly EmitAssembly(Compilation compilation)
        {
            using MemoryStream stream = new MemoryStream();
            EmitResult result = compilation.Emit(stream);
            ThrowIfCompilationHasErrors(result.Diagnostics);
            stream.Position = 0;
            return Assembly.Load(stream.ToArray());
        }

        private static MetadataReference[] GetMetadataReferences()
        {
            return CachedMetadataReferences.Value;
        }

        private static MetadataReference[] CreateMetadataReferences()
        {
            List<MetadataReference> references = new List<MetadataReference>();
            string trustedPlatformAssemblies = GetTrustedPlatformAssemblies();
            foreach (string path in trustedPlatformAssemblies.Split(Path.PathSeparator))
            {
                references.Add(MetadataReference.CreateFromFile(path));
            }

            references.Add(
                MetadataReference.CreateFromFile(typeof(LuaObjectAttribute).Assembly.Location)
            );
            return references.ToArray();
        }

        private static string GetTrustedPlatformAssemblies()
        {
            string trustedPlatformAssemblies =
                AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;
            if (string.IsNullOrEmpty(trustedPlatformAssemblies))
            {
                throw new InvalidOperationException(
                    "Generator tests require a .NET test host that exposes TRUSTED_PLATFORM_ASSEMBLIES."
                );
            }

            return trustedPlatformAssemblies;
        }

        private static string LoadGoldenSource(string fileName)
        {
            string relativePath = Path.Combine("GoldenSources", "LuaInteropGenerator", fileName);
            string path = Path.Combine(AppContext.BaseDirectory, relativePath);
            if (!File.Exists(path))
            {
                throw new FileNotFoundException(
                    string.Concat("Missing Lua interop generator golden source: ", relativePath)
                );
            }

            return NormalizeLineEndings(File.ReadAllText(path));
        }

        private static string NormalizeLineEndings(string value)
        {
            return value
                .Replace("\r\n", "\n", StringComparison.Ordinal)
                .Replace("\r", "\n", StringComparison.Ordinal);
        }

        private const string HierarchyApiSource =
            @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject(""unit"")]
    internal partial class UnitApi
    {
        [LuaMember(""count"")]
        public static int Count;

        [LuaMember(""alias"")]
        internal string _alias = ""u"";

        [LuaMember(""health"")]
        public int Health { get; set; } = 100;

        [LuaMember(""kind"")]
        public Kind Kind { get; set; } = Kind.Melee;

        [LuaMember(""armor"")]
        protected int Armor { get; set; } = 3;

        [LuaMember(""shield"")]
        public virtual int Shield { get; set; } = 2;

        [LuaMember(""damage"")]
        public virtual int Damage(int amount)
        {
            Health -= amount;
            return Health;
        }

        [LuaMember(""describe"")]
        public string Describe()
        {
            return ""unit"";
        }

        [LuaMember(""hit"")]
        public virtual int Hit(int a)
        {
            return a;
        }

        [LuaMember(""hit"")]
        public int Hit(int a, int b)
        {
            return a + b;
        }

        [LuaMember(""taunt"")]
        public virtual string Taunt()
        {
            return ""unit"";
        }

        [LuaMember(""strike"")]
        protected int Strike(int a)
        {
            return a;
        }

        [LuaMember(""rally"")]
        public int Rally(int a)
        {
            return a + 1;
        }

        [LuaMember(""echo"")]
        public UnitApi Echo(UnitApi other)
        {
            return other;
        }
    }

    internal enum Kind
    {
        Melee = 1,
        Ranged = 2,
    }

    [LuaObject(""enemy"")]
    internal partial class EnemyApi : UnitApi
    {
        [LuaMember(""loot"")]
        public int Loot { get; set; } = 5;

        [LuaMember(""shield"")]
        public override int Shield => base.Shield * 10;

        [LuaMember(""damage"")]
        public override int Damage(int amount)
        {
            return base.Damage(amount * 2);
        }

        [LuaMember(""describe"")]
        public new string Describe()
        {
            return ""enemy"";
        }

        [LuaMember(""hit"")]
        public override int Hit(int a)
        {
            return a * 10;
        }

        [LuaIgnore]
        public override string Taunt()
        {
            return ""hidden"";
        }

        [LuaIgnore]
        public int Rally<T>(int a)
        {
            return -1;
        }
    }

    internal class EliteEnemy : EnemyApi
    {
        public new string Describe()
        {
            return ""elite"";
        }
    }

    [LuaObject(""boss"")]
    internal partial class BossApi : EliteEnemy
    {
        [LuaMember(""phase"")]
        public int Phase { get; set; } = 1;

        [LuaMember(""hit"")]
        public int Hit(int a, int b, int c)
        {
            return a + b + c;
        }

        [LuaMember(""strike"")]
        public int Strike(int a, int b)
        {
            return a * b;
        }
    }
}
";

        private const string VectorApiSource =
            @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject(""vector"")]
    internal partial class VectorApi
    {
        public VectorApi(double x, double y)
        {
            X = x;
            Y = y;
        }

        [LuaMember(""x"")]
        public double X { get; set; }

        [LuaMember(""y"")]
        public double Y { get; set; }

        public bool Closed { get; private set; }

        public static int EqualCalls;

        [LuaMember(""new"")]
        public static VectorApi Create(double x, double y)
        {
            return new VectorApi(x, y);
        }

        [LuaMetamethod(LuaMetamethodKind.ToString)]
        public string Describe()
        {
            return ""("" + X + "", "" + Y + "")"";
        }

        [LuaMetamethod(LuaMetamethodKind.Add)]
        public static VectorApi Add(VectorApi left, VectorApi right)
        {
            return new VectorApi(left.X + right.X, left.Y + right.Y);
        }

        [LuaMetamethod(LuaMetamethodKind.Multiply)]
        public static VectorApi Scale(VectorApi vector, double factor)
        {
            return new VectorApi(vector.X * factor, vector.Y * factor);
        }

        [LuaMetamethod(LuaMetamethodKind.Subtract)]
        public static LuaValue Subtract(LuaValue left, LuaValue right)
        {
            return left.IsNumber ? ""number - vector"" : ""vector - number"";
        }

        [LuaMetamethod(LuaMetamethodKind.Concat)]
        public static string Concat(LuaValue left, LuaValue right)
        {
            return left.IsString ? left.AsString() + ""<vector>"" : ""<vector>"" + right.AsString();
        }

        [LuaMetamethod(LuaMetamethodKind.UnaryMinus)]
        public VectorApi Negate()
        {
            return new VectorApi(-X, -Y);
        }

        // Lua 5.2+ passes the operand twice; the optional parameter keeps its default.
        [LuaMetamethod(LuaMetamethodKind.Length)]
        public int Length(int extra = 0)
        {
            return 2 + extra;
        }

        // A required parameter never takes Lua's duplicate unary operand.
        [LuaMetamethod(LuaMetamethodKind.BitwiseNot)]
        public int Flip(int required)
        {
            return required;
        }

        [LuaMetamethod(LuaMetamethodKind.Equal)]
        public bool IsSame(VectorApi other)
        {
            EqualCalls++;
            return X == other.X && Y == other.Y;
        }

        [LuaMetamethod(LuaMetamethodKind.LessThan)]
        public bool IsShorter(VectorApi other)
        {
            return X * X + Y * Y < other.X * other.X + other.Y * other.Y;
        }

        [LuaMetamethod(LuaMetamethodKind.LessThanOrEqual)]
        public bool IsNotLonger(VectorApi other)
        {
            return X * X + Y * Y <= other.X * other.X + other.Y * other.Y;
        }

        [LuaMetamethod(LuaMetamethodKind.Call)]
        public double Dot(VectorApi other)
        {
            return X * other.X + Y * other.Y;
        }

        [LuaMetamethod(LuaMetamethodKind.Close)]
        public void Close()
        {
            Closed = true;
        }
    }

    [LuaObject(""point"")]
    internal partial class PointApi
    {
        [LuaMember(""x"")]
        public double X { get; set; }

        [LuaMetamethod(LuaMetamethodKind.Equal)]
        public bool IsSame(PointApi other)
        {
            return X == other.X;
        }
    }
}
";

        private const string PlayerApiSource =
            @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject(""player"")]
    internal partial class PlayerApi
    {
        [LuaMember]
        public int Health { get; set; }

        [LuaMember(""move"")]
        public int Move(int x, int y)
        {
            Health += x + y;
            return Health;
        }

        [LuaMember]
        public Team Team { get; set; }

        [LuaIgnore]
        [LuaMember(""hidden"")]
        public int Hidden { get; set; }

        [LuaMetamethod(LuaMetamethodKind.ToString)]
        public string Describe()
        {
            return ""player"";
        }
    }

    internal enum Team
    {
        Red = 1,
        Blue = 2,
    }
}
";

        private const string OptionsApiSource =
            @"
using System.Globalization;
using System.Runtime.InteropServices;
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject(""options"")]
    internal partial class OptionsApi
    {
        [LuaMember(""spawn"")]
        public string Spawn(
            string name,
            int count = -3,
            string tag = null,
            Team team = Team.Blue,
            bool elite = true
        )
        {
            return string.Join(
                ""|"",
                name,
                count.ToString(CultureInfo.InvariantCulture),
                tag ?? ""<null>"",
                team.ToString(),
                elite ? ""elite"" : ""plain""
            );
        }

        [LuaMember(""scale"")]
        public string Scale(
            double factor = double.NaN,
            float bias = 0.1f,
            ulong mask = ulong.MaxValue,
            long floor = long.MinValue,
            string label = ""a\""b"",
            double offset = -0.0
        )
        {
            return string.Join(
                ""|"",
                factor.ToString(CultureInfo.InvariantCulture),
                bias.ToString(""R"", CultureInfo.InvariantCulture),
                mask.ToString(CultureInfo.InvariantCulture),
                floor.ToString(CultureInfo.InvariantCulture),
                label,
                offset.ToString(""R"", CultureInfo.InvariantCulture)
            );
        }

        [LuaMember(""lastReason"")]
        public string lastReason;

        [LuaMember(""maxCount"")]
        public const int MaxCount = 9;

        [LuaMember(""spawned"")]
        public static int Spawned;

        [LuaMember(""version"")]
        public static string Version { get; set; } = ""1"";

        [LuaMember(""level"")]
        public static int Level { get; private set; } = 3;

        [LuaMember(""clamp"")]
        public static int Clamp(int value, int max = MaxCount)
        {
            return value > max ? max : value;
        }

        [LuaMember(""move"")]
        public string Move(int x)
        {
            return ""x="" + x.ToString(CultureInfo.InvariantCulture);
        }

        [LuaMember(""move"")]
        public string Move(int x, int y, int z = 7)
        {
            return string.Join(
                "","",
                x.ToString(CultureInfo.InvariantCulture),
                y.ToString(CultureInfo.InvariantCulture),
                z.ToString(CultureInfo.InvariantCulture)
            );
        }

        [LuaMember(""move"")]
        public void Move(int x, int y, int z, string reason)
        {
            lastReason = reason;
        }

        [LuaMember(""pick"")]
        public string Pick(
            [Optional] int first,
            int second,
            [Optional] Team third,
            LuaValue fourth = default
        )
        {
            return string.Join(
                ""|"",
                first.ToString(CultureInfo.InvariantCulture),
                second.ToString(CultureInfo.InvariantCulture),
                third.ToString(),
                fourth.IsNil ? ""nil"" : ""set""
            );
        }
    }

    internal enum Team
    {
        None = 0,
        Red = 1,
        Blue = 2,
    }
}
";

        private const string EnumApiSource =
            @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class EnumApi
    {
        [LuaMember]
        public SignedMode Mode { get; set; }

        [LuaMember]
        public UnsignedMask Mask { get; set; }

        [LuaMember]
        public SmallUnsignedMask SmallMask { get; set; }
    }

    internal enum SignedMode : long
    {
        Negative = -1,
        Min = long.MinValue,
    }

    internal enum UnsignedMask : ulong
    {
        Low = 4UL,
        High = 9223372036854775808UL,
    }

    internal enum SmallUnsignedMask : byte
    {
        Low = 1,
        High = 255,
    }
}
";

        private const string DuplicateEnumApiSource =
            @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class CollisionApi
    {
        [LuaMember]
        public First.Team FirstTeam { get; set; }

        [LuaMember]
        public Second.Team SecondTeam { get; set; }
    }
}

namespace Fixtures.First
{
    internal enum Team
    {
        Red = 1,
    }
}

namespace Fixtures.Second
{
    internal enum Team
    {
        Blue = 2,
    }
}
";

        private const string MemberCollisionEnumApiSource =
            @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class MemberCollisionApi
    {
        [LuaMember]
        public int Team { get; set; }

        [LuaMember]
        public Team Affiliation { get; set; }
    }

    internal enum Team
    {
        Red = 1,
    }
}
";

        private const string IgnoredEnumApiSource =
            @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class IgnoreApi
    {
        [LuaMember]
        public IgnoredMode Ignored { get; set; }

        [LuaMember]
        public VisibleMode Visible { get; set; }
    }

    [LuaIgnore]
    internal enum IgnoredMode
    {
        Hidden = 1,
    }

    internal enum VisibleMode
    {
        Shown = 1,

        [LuaIgnore]
        Hidden = 2,
    }
}
";

        private const string KeywordMemberApiSource =
            @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject(""keyword"")]
    internal partial class KeywordApi
    {
        [LuaMember(""event"")]
        public int @event()
        {
            return 42;
        }
    }
}
";

        private const string UnsignedReturnApiSource =
            @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject(""numbers"")]
    internal partial class NumberApi
    {
        [LuaMember(""u32"")]
        public uint U32()
        {
            return 4000000000U;
        }

        [LuaMember(""u64low"")]
        public ulong U64Low()
        {
            return 42UL;
        }

        [LuaMember(""u64high"")]
        public ulong U64High()
        {
            return 9223372036854775808UL;
        }
    }
}
";

        private const string FacadeValueApiSource =
            @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject(""callable"")]
    internal partial class CallableApi
    {
        [LuaMember(""invoke"")]
        public LuaValue Invoke(LuaFunction function)
        {
            return function.Call();
        }

        [LuaMember(""echoFunction"")]
        public LuaFunction EchoFunction(LuaFunction function)
        {
            return function;
        }

        [LuaMember(""echoTable"")]
        public LuaTable EchoTable(LuaTable table)
        {
            return table;
        }

        [LuaMember(""echoCoroutine"")]
        public LuaCoroutine EchoCoroutine(LuaCoroutine coroutine)
        {
            return coroutine;
        }
    }
}
";

        private const string MutableStructApiSource =
            @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject(""counter"")]
    internal partial struct MutableCounterApi
    {
        private int _count;

        public MutableCounterApi(int count)
        {
            _count = count;
            bonus = 0;
        }

        [LuaMember(""count"")]
        public int Count
        {
            get { return _count; }
            set { _count = value; }
        }

        [LuaMember(""value"")]
        public int Value
        {
            set { _count = value; }
        }

        [LuaMember(""bonus"")]
        public int bonus;

        [LuaMember(""increment"")]
        public int Increment()
        {
            _count++;
            return _count;
        }
    }
}
";

        private const string ReadonlyStructApiSource =
            @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject(""counter"")]
    internal partial struct ReadonlyCounterApi
    {
        private int _count;

        public ReadonlyCounterApi(int count)
        {
            _count = count;
        }

        [LuaMember(""count"")]
        public readonly int Count()
        {
            return _count;
        }
    }
}
";

        private const string DuplicateLuaNameApiSource =
            @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject(""duplicates"")]
    internal partial class DuplicateApi
    {
        [LuaMember(""value"")]
        public int Value { get; set; }

        [LuaMember(""value"")]
        public int GetValue()
        {
            return 42;
        }
    }
}
";

        private const string FieldApiSource =
            @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject(""fields"")]
    internal partial class FieldApi
    {
        [LuaMember(""Count"")]
        public int count;

        [LuaMember(""ReadOnlyCount"")]
        public readonly int readOnlyCount = 7;
    }
}
";

        private sealed class GeneratorOutput
        {
            public GeneratorOutput(
                GeneratedSourceResult[] generatedSources,
                Compilation compilation
            )
            {
                GeneratedSources = generatedSources;
                Compilation = compilation;
            }

            public GeneratedSourceResult[] GeneratedSources { get; }

            public Compilation Compilation { get; }
        }
    }
}
