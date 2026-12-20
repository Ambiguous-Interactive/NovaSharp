namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Interop
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Globalization;
    using System.IO;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Core;
    using Microsoft.CodeAnalysis;
    using Microsoft.CodeAnalysis.CSharp;
    using Microsoft.CodeAnalysis.Diagnostics;
    using Microsoft.CodeAnalysis.Emit;
    using WallstopStudios.NovaSharp.Interop.Generator;

    internal sealed class LuaInteropAnalyzerTUnitTests
    {
        private static readonly Lazy<MetadataReference[]> CachedMetadataReferences =
            new Lazy<MetadataReference[]>(CreateMetadataReferences);

        [Test]
        public async Task AnalyzerAcceptsValidPartialLuaObjectContract()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMember]
        public int Health { get; set; }

        [LuaMember(""move"")]
        public void Move(float x, float y) { }

        [LuaMember]
        public Team Team { get; set; }

        [LuaMetamethod(LuaMetamethodKind.ToString)]
        public string Describe()
        {
            return ""player"";
        }

        [LuaIgnore]
        public string Hidden { get; set; }
    }

    internal enum Team
    {
        Red,
        Blue,
    }
}
"
                )
                .ConfigureAwait(false);

            await Assert.That(diagnostics.Length).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsLuaObjectTypesThatAreNotPartial()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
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
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "NS0001").ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsLuaMemberAttributesOutsideLuaObjectTypes()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    internal class PlayerApi
    {
        [LuaMember]
        public int Health { get; set; }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "NS0006").ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsAliasedLuaMemberAttributesOutsideLuaObjectTypes()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using LuaExpose = NovaSharp.LuaMemberAttribute;

/*fixture*/ namespace Fixtures
{
    internal class PlayerApi
    {
        [LuaExpose]
        public int Health { get; set; }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "NS0006").ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsLuaMemberAccessorAttributesOutsideLuaObjectTypes()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;
using LuaExpose = NovaSharp.LuaMemberAttribute;

/*fixture*/ namespace Fixtures
{
    internal class PlayerApi
    {
        public int Health
        {
            [LuaMember]
            get { return 0; }
        }

        public int Score
        {
            [LuaExpose]
            get { return 0; }
        }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertDiagnosticCountAsync(diagnostics, "NS0006", 2).ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerDoesNotReportStandaloneLuaIgnoreOutsideLuaObjectTypes()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;
using LuaSkip = NovaSharp.LuaIgnoreAttribute;

/*fixture*/ namespace Fixtures
{
    internal class PlayerApi
    {
        [LuaIgnore]
        public int Hidden { get; set; }

        [LuaSkip]
        public int AlsoHidden { get; set; }
    }
}
"
                )
                .ConfigureAwait(false);

            await Assert.That(diagnostics.Length).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerDoesNotReportIgnoredLuaMembersOutsideLuaObjectTypes()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;
using LuaExpose = NovaSharp.LuaMemberAttribute;
using LuaSkip = NovaSharp.LuaIgnoreAttribute;

/*fixture*/ namespace Fixtures
{
    internal class PlayerApi
    {
        [LuaIgnore]
        [LuaMember]
        public int Hidden { get; set; }

        [LuaSkip]
        [LuaExpose]
        public int AlsoHidden { get; set; }
    }
}
"
                )
                .ConfigureAwait(false);

            await Assert.That(diagnostics.Length).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsLuaMemberOperatorsOutsideLuaObjectTypes()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    internal sealed class NumberBox
    {
        public NumberBox(int value)
        {
            Value = value;
        }

        public int Value { get; }

        [LuaMember]
        public static NumberBox operator +(NumberBox left, NumberBox right)
        {
            return left;
        }

        [LuaMember]
        public static explicit operator int(NumberBox value)
        {
            return value.Value;
        }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertDiagnosticCountAsync(diagnostics, "NS0006", 2).ConfigureAwait(false);
            string combinedMessage =
                diagnostics[0].GetMessage(CultureInfo.InvariantCulture)
                + Environment.NewLine
                + diagnostics[1].GetMessage(CultureInfo.InvariantCulture);
            await Assert.That(combinedMessage).Contains("operator +").ConfigureAwait(false);
            await Assert.That(combinedMessage).Contains("operator int").ConfigureAwait(false);
            await Assert.That(combinedMessage).Contains("Fixtures.NumberBox").ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsDuplicateLuaVisibleNames()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMember(""value"")]
        public int Health { get; set; }

        [LuaMember(""value"")]
        public int Score { get; set; }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "NS0004").ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerAcceptsOverloadsWithDisjointArgumentCounts()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMember(""move"")]
        public int Move(int x) { return x; }

        [LuaMember(""move"")]
        public int Move(int x, int y, int z = 0) { return x + y + z; }

        [LuaMember(""move"")]
        public void Move(int x, int y, int z, string reason) { }
    }
}
"
                )
                .ConfigureAwait(false);

            await Assert.That(diagnostics.Length).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsOverloadsWithOverlappingArgumentCounts()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMember(""hit"")]
        public int Hit(int amount) { return amount; }

        [LuaMember(""hit"")]
        public int Hit(string reason) { return 0; }

        [LuaMember(""heal"")]
        public int Heal(int amount) { return amount; }

        [LuaMember(""heal"")]
        public int Heal(int amount, int bonus = 1) { return amount + bonus; }

        [LuaMember(""score"")]
        public int Score { get; set; }

        [LuaMember(""score"")]
        public int AddScore(int amount) { return amount; }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertDiagnosticCountAsync(diagnostics, "NS0004", 3).ConfigureAwait(false);
            string messages = CombineMessages(diagnostics);
            await Assert.That(messages).Contains("'hit'").ConfigureAwait(false);
            await Assert.That(messages).Contains("'heal'").ConfigureAwait(false);
            await Assert.That(messages).Contains("'score'").ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsStaticAndDerivedLuaObjectTypes()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal static partial class MathApi
    {
        [LuaMember(""add"")]
        public static int Add(int left, int right) { return left + right; }
    }

    [LuaObject]
    internal partial class UnitApi
    {
        [LuaMember(""hp"")]
        public int Health { get; set; }
    }

    [LuaObject]
    internal partial class HeroApi : UnitApi
    {
        [LuaMember(""mp"")]
        public int Mana { get; set; }
    }

    internal partial class PlainHero : UnitApi
    {
    }

    internal class ManualApi : ILuaObject
    {
        public LuaValue CreateLuaValue(LuaEngine engine) { return default; }
    }

    [LuaObject]
    internal partial class FromManualApi : ManualApi
    {
        [LuaMember(""speed"")]
        public int Speed { get; set; }
    }

    internal interface IScripted : ILuaObject
    {
    }

    internal class IndirectManualApi : IScripted
    {
        public LuaValue CreateLuaValue(LuaEngine engine) { return default; }
    }

    [LuaObject]
    internal partial class FromIndirectApi : IndirectManualApi
    {
        [LuaMember(""mana"")]
        public int Mana { get; set; }
    }
}
"
                )
                .ConfigureAwait(false);

            // HeroApi inherits UnitApi's generated binding (#347); only the hand-written
            // bindings, including one through a derived interface, would be hidden.
            await AssertDiagnosticCountAsync(diagnostics, "NS0003", 3).ConfigureAwait(false);
            string messages = CombineMessages(diagnostics);
            await Assert.That(messages).Contains("a static LuaObject type").ConfigureAwait(false);
            await Assert
                .That(messages)
                .Contains("a base type 'Fixtures.ManualApi' that implements ILuaObject by hand")
                .ConfigureAwait(false);
            await Assert
                .That(messages)
                .Contains(
                    "a base type 'Fixtures.IndirectManualApi' that implements ILuaObject by hand"
                )
                .ConfigureAwait(false);
            await Assert.That(messages).DoesNotContain("Fixtures.UnitApi").ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsUnreachableAndCollidingInheritedMembers()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class UnitApi
    {
        [LuaMember(""hp"")]
        public int Health { get; set; }

        [LuaMember(""hit"")]
        public virtual int Hit(int amount) { return amount; }

        [LuaMember(""tag"")]
        public string Tag() { return ""unit""; }

        [LuaMember(""armor"")]
        protected int Armor { get; set; }

        [LuaMember(""secret"")]
        private int Secret() { return 1; }

        [LuaMember(""shield"")]
        protected int Shield() { return 1; }

        [LuaMember(""speed"")]
        public int Speed { get; set; }
    }

    [LuaObject]
    internal partial class HeroApi : UnitApi
    {
        [LuaMember(""hit"")]
        public override int Hit(int amount) { return amount * 2; }

        [LuaMember(""tag"")]
        public new string Tag() { return ""hero""; }

        [LuaMember(""speed"")]
        public int Velocity { get; set; }

        private new int Shield() { return 2; }
    }
}
"
                )
                .ConfigureAwait(false);

            // Overriding 'hit' and hiding 'tag' under the same C# name are the binding; the
            // protected 'armor' is reachable through the bound instance.
            await AssertDiagnosticCountByIdAsync(diagnostics, "NS0003", 2).ConfigureAwait(false);
            await AssertDiagnosticCountByIdAsync(diagnostics, "NS0004", 1).ConfigureAwait(false);
            await Assert.That(diagnostics.Length).IsEqualTo(3).ConfigureAwait(false);
            string messages = CombineMessages(diagnostics);
            await Assert
                .That(messages)
                .Contains("inherited member 'UnitApi.Secret'")
                .ConfigureAwait(false);
            await Assert
                .That(messages)
                .Contains("inherited member 'UnitApi.Shield'")
                .ConfigureAwait(false);
            await Assert.That(messages).Contains("'speed'").ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerJoinsInheritedOverloadsAndIgnoresInaccessibleShadows()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class UnitApi
    {
        [LuaMember(""hit"")]
        public virtual int Hit(int amount) { return amount; }

        [LuaMember(""hit"")]
        public int Hit(int amount, int times) { return amount * times; }

        [LuaMember(""zap"")]
        public int Zap(int amount) { return amount; }

        [LuaMember(""armor"")]
        protected int Armor { get; set; }
    }

    internal class SquadMember : UnitApi
    {
        private new int Armor() { return 0; }
    }

    [LuaObject]
    internal partial class HeroApi : SquadMember
    {
        [LuaMember(""hit"")]
        public override int Hit(int amount) { return amount * 2; }

        [LuaMember(""hit"")]
        public int Hit(int amount, int times, int bonus) { return amount * times + bonus; }

        [LuaMember(""zap"")]
        public int Zap(int amount, int bonus = 1) { return amount + bonus; }
    }
}
"
                )
                .ConfigureAwait(false);

            // UnitApi's Hit(int, int) joins HeroApi's overloads and its Hit(int) is overridden;
            // SquadMember's private Armor does not shadow the protected property for HeroApi.
            // Only Zap(int) collides, because HeroApi's Zap accepts one argument too.
            await AssertDiagnosticCountByIdAsync(diagnostics, "NS0004", 1).ConfigureAwait(false);
            await Assert.That(diagnostics.Length).IsEqualTo(1).ConfigureAwait(false);
            await Assert.That(CombineMessages(diagnostics)).Contains("'zap'").ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsUnsupportedMembersInheritedFromReferencedAssemblies()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class HeroApi : Library.UnitBase
    {
        [LuaMember(""mana"")]
        public int Mana { get; set; }
    }
}
",
                    @"
using NovaSharp;

namespace Library
{
    public class UnitBase
    {
        [LuaMember(""ok"")]
        public int Ok() { return 1; }

        [LuaMember(""items"")]
        public int[] Items { get; set; }

        [LuaMember(""swap"")]
        public void Swap(ref int value) { }

        [LuaMember(""hit"")]
        public int Hit(int amount) { return amount; }

        [LuaMember(""hit"")]
        public int Hit(long amount) { return (int)amount; }

        [LuaMember(""heal"")]
        public int Heal(int amount) { return amount; }

        [LuaMember(""heal"")]
        public int Heal(int amount, int bonus) { return amount + bonus; }

        [LuaMember(""tick"")]
        public async void Tick() { await System.Threading.Tasks.Task.Yield(); }
    }
}
"
                )
                .ConfigureAwait(false);

            // The library was compiled without the analyzer, so HeroApi reports the members
            // its generated code would drop or misbind: two shapes it cannot bind, an async void
            // method, and a second 'hit' overload Lua cannot tell apart by argument count. Ok()
            // and both heal overloads bind.
            await AssertDiagnosticCountByIdAsync(diagnostics, "NS0003", 3).ConfigureAwait(false);
            await AssertDiagnosticCountByIdAsync(diagnostics, "NS0004", 1).ConfigureAwait(false);
            await Assert.That(diagnostics.Length).IsEqualTo(4).ConfigureAwait(false);
            string messages = CombineMessages(diagnostics);
            await Assert.That(messages).Contains("'hit'").ConfigureAwait(false);
            await Assert
                .That(messages)
                .Contains("inherited member 'UnitBase.Items' from a referenced assembly")
                .ConfigureAwait(false);
            await Assert
                .That(messages)
                .Contains("inherited member 'UnitBase.Swap' from a referenced assembly")
                .ConfigureAwait(false);
            await Assert
                .That(messages)
                .Contains("inherited member 'UnitBase.Tick' from a referenced assembly")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsUnreachableMetamethodsInheritedFromReferencedAssemblies()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class HeroApi : Library.UnitBase
    {
    }
}
",
                    @"
using NovaSharp;

namespace Library
{
    public class UnitBase
    {
        [LuaMetamethod(LuaMetamethodKind.Index)]
        public LuaValue Lookup(LuaValue key) { return key; }

        [LuaMetamethod(LuaMetamethodKind.ToString)]
        public string Describe() { return ""unit""; }
    }
}
"
                )
                .ConfigureAwait(false);

            // The library was compiled without the analyzer; __index is unreachable, and
            // __tostring binds.
            await AssertSingleDiagnosticAsync(diagnostics, "NS0003").ConfigureAwait(false);
            await Assert
                .That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture))
                .Contains("'UnitBase.Lookup' from a referenced assembly, which binds the __index")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsPropertiesWithoutLuaUsableAccessors()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMember(""secret"")]
        public int Secret { private get; init; }
    }

    [LuaObject]
    internal partial struct PointApi
    {
        [LuaMember(""x"")]
        public int X { private get; set; }

        [LuaMember(""y"")]
        public int Y { set { } }

        [LuaMember(""hidden"")]
        public int Hidden { private get; init; }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertDiagnosticCountAsync(diagnostics, "NS0003", 2).ConfigureAwait(false);
            string messages = CombineMessages(diagnostics);
            await Assert.That(messages).Contains("'secret'").ConfigureAwait(false);
            await Assert.That(messages).Contains("'hidden'").ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsLuaMembersThatAreNotOrdinaryMethods()
        {
            // The generator binds only ordinary methods, so each of these would be dropped
            // without a diagnostic.
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using System;
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    internal interface IScorer
    {
        int Score(int amount, int bonus = 1);

        int Rank { get; set; }
    }

    [LuaObject]
    internal partial class PlayerApi : IScorer, IDisposable
    {
        [LuaMember(""rank"")]
        int IScorer.Rank { get; set; }

        [LuaMember(""score"")]
        int IScorer.Score(int amount, int bonus) { return amount + bonus; }

        [LuaMember(""dispose"")]
        void IDisposable.Dispose() { }

        [LuaMember(""add"")]
        public static PlayerApi operator +(PlayerApi left, PlayerApi right) { return left; }

        [LuaMember(""toInt"")]
        public static explicit operator int(PlayerApi value) { return 0; }

        public int Health
        {
            [LuaMember(""health"")]
            get { return 0; }
        }

        public event Action Changed
        {
            [LuaMember(""changed"")]
            add { }
            remove { }
        }

        [LuaMember(""level"")]
        public int Level(int bonus = 1) { return bonus; }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertDiagnosticCountAsync(diagnostics, "NS0003", 7).ConfigureAwait(false);
            string messages = CombineMessages(diagnostics);
            await Assert
                .That(messages)
                .Contains("'score' uses an explicit interface implementation")
                .ConfigureAwait(false);
            await Assert
                .That(messages)
                .Contains("'dispose' uses an explicit interface implementation")
                .ConfigureAwait(false);
            await Assert
                .That(messages)
                .Contains("'rank' uses an explicit interface implementation")
                .ConfigureAwait(false);
            await Assert.That(messages).Contains("'add' uses an operator").ConfigureAwait(false);
            await Assert.That(messages).Contains("'toInt' uses an operator").ConfigureAwait(false);
            await Assert
                .That(messages)
                .Contains("'health' uses a property accessor")
                .ConfigureAwait(false);
            await Assert
                .That(messages)
                .Contains("'changed' uses an event accessor")
                .ConfigureAwait(false);
            await Assert.That(messages).DoesNotContain("'level'").ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsHandWrittenLuaObjectImplementations()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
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

    [LuaObject]
    internal partial class ImplicitApi : ILuaObject
    {
        [LuaMember(""hp"")]
        public int Health { get; set; }

        public LuaValue CreateLuaValue(LuaEngine engine) { return default; }
    }

    [LuaObject]
    internal partial class FactoryApi
    {
        [LuaMember(""hp"")]
        public int Health { get; set; }

        public static LuaValue CreateLuaValue(LuaEngine engine) { return default; }
    }

    [LuaObject]
    internal partial class HelperApi
    {
        [LuaMember(""hp"")]
        public int Health { get; set; }

        private int CreateLuaValue(LuaEngine engine) { return 0; }

        public void CreateLuaValue(LuaEngine engine, int depth) { }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertDiagnosticCountAsync(diagnostics, "NS0003", 2).ConfigureAwait(false);
            string messages = CombineMessages(diagnostics);
            await Assert.That(messages).Contains("'Fixtures.ExplicitApi'").ConfigureAwait(false);
            await Assert.That(messages).Contains("'Fixtures.ImplicitApi'").ConfigureAwait(false);
            await Assert
                .That(messages)
                .Contains("a hand-written CreateLuaValue")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsInvalidLuaObjectNames()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject("""")]
    internal partial class PlayerApi
    {
        [LuaMember]
        public int Health { get; set; }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "NS0007").ConfigureAwait(false);
            await Assert
                .That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture))
                .Contains("LuaObjectAttribute")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsInvalidLuaMemberNames()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMember(""   "")]
        public int Health { get; set; }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "NS0007").ConfigureAwait(false);
            await Assert
                .That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture))
                .Contains("LuaMemberAttribute")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsCollisionsUsingInvalidMemberNameFallbacks()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMember("""")]
        public int Health { get; set; }

        [LuaMember(""Health"")]
        public int Score { get; set; }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertDiagnosticIdsAsync(diagnostics, "NS0004", "NS0007").ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsSignatureDiagnosticsWhenLuaNameIsInvalid()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using System;
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMember("""")]
        public DateTime Timestamp { get; set; }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertDiagnosticIdsAsync(diagnostics, "NS0007", "NS0002").ConfigureAwait(false);
            string unsupportedTypeMessage = null;
            foreach (Diagnostic diagnostic in diagnostics)
            {
                if (diagnostic.Id == "NS0002")
                {
                    unsupportedTypeMessage = diagnostic.GetMessage(CultureInfo.InvariantCulture);
                }
            }

            await Assert
                .That(unsupportedTypeMessage)
                .Contains("Lua binding 'Timestamp'")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsInvalidLuaMetamethodNames()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMetamethod("""")]
        public string Describe()
        {
            return ""player"";
        }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "NS0007").ConfigureAwait(false);
            await Assert
                .That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture))
                .Contains("LuaMetamethodAttribute")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsInvalidLuaMetamethodKinds()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMetamethod(LuaMetamethodKind.Custom)]
        public string Describe()
        {
            return ""player"";
        }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "NS0007").ConfigureAwait(false);
            await Assert
                .That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture))
                .Contains("Custom")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerIgnoresMembersMarkedLuaIgnoreEvenWithLuaMember()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using System;
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaIgnore]
        [LuaMember(""timestamp"")]
        public DateTime Timestamp { get; set; }

        [LuaIgnore]
        [LuaMember("""")]
        public DateTime IgnoredInvalidName { get; set; }

        [LuaIgnore]
        [LuaMetamethod("""")]
        public DateTime IgnoredInvalidMetamethod()
        {
            return DateTime.UtcNow;
        }
    }
}
"
                )
                .ConfigureAwait(false);

            await Assert.That(diagnostics.Length).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsUnsupportedExposedTypes()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using System;
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMember(""timestamp"")]
        public DateTime Timestamp { get; set; }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "NS0002").ConfigureAwait(false);
            await Assert
                .That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture))
                .Contains("Lua binding 'timestamp'")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerAcceptsLuaObjectTypedMembers()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMember(""attach"")]
        public void Attach(ChildApi child) { }

        [LuaMember(""spawn"")]
        public ChildApi Spawn() { return new ChildApi(); }

        [LuaMember(""pet"")]
        public ChildApi Pet { get; set; }

        [LuaMetamethod(LuaMetamethodKind.Add)]
        public static PlayerApi Add(PlayerApi left, LuaValue right) { return left; }
    }

    [LuaObject]
    internal partial struct ChildApi
    {
        [LuaMember]
        public int Value
        {
            get { return 1; }
        }
    }
}
"
                )
                .ConfigureAwait(false);

            await Assert.That(diagnostics.Length).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsLuaObjectTypesWithoutGeneratedBindings()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMember(""attach"")]
        public void Attach(ChildApi child) { }
    }

    [LuaObject]
    internal class ChildApi
    {
    }
}
"
                )
                .ConfigureAwait(false);

            // The non-partial type gets no ILuaObject, so a member cannot take it (NS0002).
            await AssertDiagnosticIdsAsync(diagnostics, "NS0001", "NS0002").ConfigureAwait(false);
            await Assert
                .That(CombineMessages(diagnostics))
                .Contains("Lua binding 'attach'")
                .ConfigureAwait(false);
        }

        [Test]
        [Arguments("LuaMetamethodKind.Index", "__index")]
        [Arguments("LuaMetamethodKind.NewIndex", "__newindex")]
        [Arguments("LuaMetamethodKind.GarbageCollect", "__gc")]
        [Arguments("LuaMetamethodKind.Mode", "__mode")]
        [Arguments("LuaMetamethodKind.Name", "__name")]
        [Arguments("\"__gc\"", "__gc")]
        [Arguments("\"describe\"", "describe")]
        public async Task AnalyzerReportsMetamethodsBoundValuesNeverCall(
            string attributeArgument,
            string metamethodName
        )
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMetamethod(ARGUMENT)]
        public LuaValue Handle(LuaValue key) { return key; }
    }
}
".Replace("ARGUMENT", attributeArgument, StringComparison.Ordinal)
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "NS0003").ConfigureAwait(false);
            await Assert
                .That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture))
                .Contains(metamethodName + " metamethod")
                .ConfigureAwait(false);
        }

        [Test]
        [Arguments(
            "[LuaMetamethod(LuaMetamethodKind.Add)] public VectorApi Plus(VectorApi other) { return this; }",
            "[LuaMetamethod(LuaMetamethodKind.Add)] public static VectorApi Sum(VectorApi left, VectorApi right, int scale) { return left; }"
        )]
        [Arguments(
            "[LuaMetamethod(LuaMetamethodKind.Length)] public int Length() { return 1; }",
            "[LuaMetamethod(LuaMetamethodKind.Length)] public int Length(int a, int b) { return 2; }"
        )]
        [Arguments(
            "[LuaMetamethod(LuaMetamethodKind.Call)] public int Call() { return 1; }",
            "[LuaMetamethod(LuaMetamethodKind.Call)] public static int Call(int a, int b, int c) { return 2; }"
        )]
        [Arguments(
            "[LuaMetamethod(LuaMetamethodKind.Call)] public int Call() { return 1; }",
            "[LuaMember(\"__call\")] public int Member(int a) { return 2; }"
        )]
        public async Task AnalyzerReportsMetamethodOverloadsDispatchCannotSeparate(
            string first,
            string second
        )
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class VectorApi
    {
        FIRST
        SECOND
    }
}
".Replace("FIRST", first, StringComparison.Ordinal).Replace(
                        "SECOND",
                        second,
                        StringComparison.Ordinal
                    )
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "NS0004").ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerAcceptsCallOverloadsWithDisjointArgumentCounts()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class VectorApi
    {
        [LuaMetamethod(LuaMetamethodKind.Call)] public int Call() { return 1; }
        [LuaMetamethod(LuaMetamethodKind.Call)] public int Call(int a) { return a; }
    }
}
"
                )
                .ConfigureAwait(false);

            await Assert.That(diagnostics.Length).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerAcceptsMutableStructMembers()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial struct CounterApi
    {
        private int _count;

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
"
                )
                .ConfigureAwait(false);

            await Assert.That(diagnostics.Length).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsAllMetamethodNamesForSharedMemberDiagnostics()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using System;
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMetamethod(LuaMetamethodKind.Add)]
        [LuaMetamethod(LuaMetamethodKind.Subtract)]
        public DateTime Combine()
        {
            return DateTime.UtcNow;
        }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "NS0002").ConfigureAwait(false);
            await Assert
                .That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture))
                .Contains("__add")
                .ConfigureAwait(false);
            await Assert
                .That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture))
                .Contains("__sub")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsUnsupportedIndexerParameterTypes()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using System;
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMember(""byDate"")]
        public int this[DateTime timestamp]
        {
            get
            {
                return 0;
            }
        }
    }
}
"
                )
                .ConfigureAwait(false);

            await Assert.That(diagnostics.Length).IsEqualTo(2).ConfigureAwait(false);
            await AssertDiagnosticCountByIdAsync(diagnostics, "NS0002", 1).ConfigureAwait(false);
            await AssertDiagnosticCountByIdAsync(diagnostics, "NS0003", 1).ConfigureAwait(false);
            await Assert
                .That(CombineMessages(diagnostics))
                .Contains("Lua binding 'byDate'")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsIndexerShapesAsUnsupported()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMember(""byIndex"")]
        public int this[int index]
        {
            get
            {
                return index;
            }
        }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "NS0003").ConfigureAwait(false);
            await Assert
                .That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture))
                .Contains("an indexer property (bind explicit get and set methods instead)")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerAcceptsStaticMembersAndConstFields()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMember(""staticMethod"")]
        public static int StaticMethod()
        {
            return 1;
        }

        [LuaMember(""staticProperty"")]
        public static int StaticProperty { get; set; }

        [LuaMember(""staticField"")]
        public static int StaticField;

        [LuaMember(""constField"")]
        public const int ConstField = 4;
    }

    [LuaObject]
    internal partial struct PointApi
    {
        // Static members have no copied receiver, so value types need no readonly modifier.
        [LuaMember(""reset"")]
        public static int Reset()
        {
            return 0;
        }
    }
}
"
                )
                .ConfigureAwait(false);

            await Assert.That(diagnostics.Length).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerAcceptsOptionalParameters()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using System.Runtime.InteropServices;
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMember(""damage"")]
        public int Damage(int amount = 5)
        {
            return amount;
        }

        [LuaMember(""heal"")]
        public int Heal([Optional] int amount)
        {
            return amount;
        }
    }
}
"
                )
                .ConfigureAwait(false);

            await Assert.That(diagnostics.Length).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsRefParameters()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMember(""update"")]
        public void Update(ref int value) { }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "NS0003").ConfigureAwait(false);
            await Assert
                .That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture))
                .Contains("Lua binding 'update'")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsRefReturns()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        private static int Value;

        [LuaMember(""current"")]
        public ref int Current()
        {
            return ref Value;
        }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "NS0003").ConfigureAwait(false);
            await Assert
                .That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture))
                .Contains("Lua binding 'current'")
                .ConfigureAwait(false);
            await Assert
                .That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture))
                .Contains("a ref return")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsRefReturnMethodsAndStillChecksParameters()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        private static int Value;

        [LuaMember(""current"")]
        public unsafe ref int Current(int* value)
        {
            return ref Value;
        }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertDiagnosticCountAsync(diagnostics, "NS0003", 2).ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsRefProperties()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        private static int Value;

        [LuaMember(""current"")]
        public ref int Current
        {
            get
            {
                return ref Value;
            }
        }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "NS0003").ConfigureAwait(false);
            await Assert
                .That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture))
                .Contains("Lua binding 'current'")
                .ConfigureAwait(false);
            await Assert
                .That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture))
                .Contains("a ref return")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsRefReturnIndexersAndStillChecksParameters()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using System;
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        private static int Value;

        [LuaMember(""current"")]
        public ref int this[DateTime key]
        {
            get
            {
                return ref Value;
            }
        }
    }
}
"
                )
                .ConfigureAwait(false);

            await Assert.That(diagnostics.Length).IsEqualTo(3).ConfigureAwait(false);
            await AssertDiagnosticCountByIdAsync(diagnostics, "NS0002", 1).ConfigureAwait(false);
            await AssertDiagnosticCountByIdAsync(diagnostics, "NS0003", 2).ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsPointerParameters()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMember]
        public unsafe void Update(int* value) { }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "NS0003").ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsOpenGenericLuaObjectTypes()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi<T>
    {
        [LuaMember]
        public int Health { get; set; }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "NS0003").ConfigureAwait(false);
            await Assert
                .That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture))
                .Contains("PlayerApi<T>")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsAsyncReturnsUntilAdapterPackageExists()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using System.Threading.Tasks;
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMetamethod(LuaMetamethodKind.ToString)]
        public Task<int> LoadAsync()
        {
            return Task.FromResult(42);
        }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "NS0005").ConfigureAwait(false);
            await Assert
                .That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture))
                .Contains("Lua member '__tostring'")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsAsyncVoidUntilAdapterPackageExists()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using System.Threading.Tasks;
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMember(""tick"")]
        public async void Tick()
        {
            await Task.CompletedTask;
        }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "NS0005").ConfigureAwait(false);
            await Assert
                .That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture))
                .Contains("Lua member 'tick'")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsAsyncPropertiesUntilAdapterPackageExists()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using System.Threading.Tasks;
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMember(""load"")]
        public Task<int> Load
        {
            get
            {
                return Task.FromResult(42);
            }
        }
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "NS0005").ConfigureAwait(false);
            await Assert
                .That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture))
                .Contains("Lua member 'load'")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task AnalyzerReportsAsyncFieldsUntilAdapterPackageExists()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using System.Threading.Tasks;
using NovaSharp;

/*fixture*/ namespace Fixtures
{
    [LuaObject]
    internal partial class PlayerApi
    {
        [LuaMember(""pending"")]
        public Task<int> pending;
    }
}
"
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "NS0005").ConfigureAwait(false);
            await Assert
                .That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture))
                .Contains("Lua member 'pending'")
                .ConfigureAwait(false);
        }

        private static Task<Diagnostic[]> AnalyzeAsync(string source)
        {
            return AnalyzeAsync(source, null);
        }

        /// <summary>
        /// Analyzes <paramref name="source"/>, optionally against <paramref name="librarySource"/>
        /// compiled without the analyzer and referenced as metadata.
        /// </summary>
        private static async Task<Diagnostic[]> AnalyzeAsync(string source, string librarySource)
        {
            CSharpParseOptions parseOptions = CSharpParseOptions.Default.WithLanguageVersion(
                LanguageVersion.CSharp9
            );
            CSharpCompilationOptions compilationOptions = new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                allowUnsafe: true
            );
            List<MetadataReference> references = new List<MetadataReference>(
                GetMetadataReferences()
            );
            if (librarySource != null)
            {
                CSharpCompilation library = CSharpCompilation.Create(
                    "LuaInteropAnalyzerLibrary",
                    new[] { CSharpSyntaxTree.ParseText(librarySource, parseOptions) },
                    references,
                    compilationOptions
                );
                using MemoryStream image = new MemoryStream();
                EmitResult emitted = library.Emit(image);
                ThrowIfCompilationHasErrors(emitted.Diagnostics);
                references.Add(MetadataReference.CreateFromImage(image.ToArray()));
            }

            CSharpCompilation compilation = CSharpCompilation.Create(
                "LuaInteropAnalyzerFixture",
                new[] { CSharpSyntaxTree.ParseText(source, parseOptions) },
                references,
                compilationOptions
            );
            ThrowIfCompilationHasErrors(compilation.GetDiagnostics());

            ImmutableArray<DiagnosticAnalyzer> analyzers =
                ImmutableArray.Create<DiagnosticAnalyzer>(new LuaInteropDiagnosticAnalyzer());
            CompilationWithAnalyzers compilationWithAnalyzers = compilation.WithAnalyzers(
                analyzers
            );
            ImmutableArray<Diagnostic> diagnostics = await compilationWithAnalyzers
                .GetAnalyzerDiagnosticsAsync()
                .ConfigureAwait(false);
            List<Diagnostic> novaSharpDiagnostics = new List<Diagnostic>();
            foreach (Diagnostic diagnostic in diagnostics)
            {
                if (diagnostic.Id.StartsWith("NS", StringComparison.Ordinal))
                {
                    novaSharpDiagnostics.Add(diagnostic);
                }
            }

            return novaSharpDiagnostics.ToArray();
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
                "Analyzer fixture failed to compile:"
                    + Environment.NewLine
                    + string.Join(Environment.NewLine, compilerErrors)
            );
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
                    "Analyzer tests require a .NET test host that exposes TRUSTED_PLATFORM_ASSEMBLIES."
                );
            }

            return trustedPlatformAssemblies;
        }

        private static async Task AssertSingleDiagnosticAsync(
            Diagnostic[] diagnostics,
            string expectedId
        )
        {
            await Assert.That(diagnostics.Length).IsEqualTo(1).ConfigureAwait(false);
            await Assert.That(diagnostics[0].Id).IsEqualTo(expectedId).ConfigureAwait(false);
        }

        private static async Task AssertDiagnosticCountAsync(
            Diagnostic[] diagnostics,
            string expectedId,
            int expectedCount
        )
        {
            await Assert.That(diagnostics.Length).IsEqualTo(expectedCount).ConfigureAwait(false);
            foreach (Diagnostic diagnostic in diagnostics)
            {
                await Assert.That(diagnostic.Id).IsEqualTo(expectedId).ConfigureAwait(false);
            }
        }

        private static async Task AssertDiagnosticIdsAsync(
            Diagnostic[] diagnostics,
            params string[] expectedIds
        )
        {
            await Assert
                .That(diagnostics.Length)
                .IsEqualTo(expectedIds.Length)
                .ConfigureAwait(false);
            foreach (string expectedId in expectedIds)
            {
                int count = 0;
                foreach (Diagnostic diagnostic in diagnostics)
                {
                    if (diagnostic.Id == expectedId)
                    {
                        count++;
                    }
                }

                await Assert.That(count).IsEqualTo(1).ConfigureAwait(false);
            }
        }

        private static async Task AssertDiagnosticCountByIdAsync(
            Diagnostic[] diagnostics,
            string expectedId,
            int expectedCount
        )
        {
            int count = 0;
            foreach (Diagnostic diagnostic in diagnostics)
            {
                if (diagnostic.Id == expectedId)
                {
                    count++;
                }
            }

            await Assert.That(count).IsEqualTo(expectedCount).ConfigureAwait(false);
        }

        private static string CombineMessages(Diagnostic[] diagnostics)
        {
            List<string> messages = new List<string>();
            foreach (Diagnostic diagnostic in diagnostics)
            {
                messages.Add(diagnostic.GetMessage(CultureInfo.InvariantCulture));
            }

            return string.Join(Environment.NewLine, messages);
        }
    }
}
