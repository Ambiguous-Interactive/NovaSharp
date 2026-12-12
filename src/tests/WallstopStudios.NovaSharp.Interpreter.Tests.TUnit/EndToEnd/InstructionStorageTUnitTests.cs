namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.EndToEnd
{
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.LuaFixtures;

    /// <summary>
    /// Verifies that pooled literal operands and paged instruction storage keep Lua-visible
    /// behavior identical to the in-object layout.
    /// </summary>
    internal sealed class InstructionStorageTUnitTests
    {
        /// <summary>
        /// Exercises numeric, string, boolean, and nil literals plus table index keys, calls, and
        /// both for-loop forms. The fixture compares against reference Lua 5.1 through 5.5.
        /// </summary>
        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task LiteralAndIndexOperandsSurviveCompilation(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = LuaFixtureHelper
                .ForCallingTest<InstructionStorageTUnitTests>()
                .RunFixture(script);

            await Assert
                .That(result.String)
                .IsEqualTo("60|nova|nova|4|abc|28|nil:true:1.5|1640")
                .ConfigureAwait(false);
        }
    }
}
