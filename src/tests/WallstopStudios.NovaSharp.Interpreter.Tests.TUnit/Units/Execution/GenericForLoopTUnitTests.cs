namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Execution
{
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.LuaFixtures;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    /// <summary>
    /// Generic <c>for</c> loop semantics verified against reference Lua 5.1-5.5: fresh loop
    /// variables per iteration, result adjustment, nil termination, callable and yielding
    /// iterators, and to-be-closed bodies.
    /// </summary>
    internal sealed class GenericForLoopTUnitTests
    {
        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public void IterationAssignsFreshVariablesFromEachCall(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaFixtureHelper.ForCallingTest<GenericForLoopTUnitTests>().RunFixture(script);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public void IteratorMayYieldInsideCoroutine(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaFixtureHelper.ForCallingTest<GenericForLoopTUnitTests>().RunFixture(script);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public void ToBeClosedBodyClosesOnEveryIteration(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaFixtureHelper.ForCallingTest<GenericForLoopTUnitTests>().RunFixture(script);
        }
    }
}
