namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Sandbox
{
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Core;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.Sandboxing;

    internal sealed class SandboxTableSortInstructionLimitTUnitTests
    {
        private const long Limit = 64;

        [Test]
        [Arguments(LuaCompatibilityVersion.Lua53)]
        [Arguments(LuaCompatibilityVersion.Lua54)]
        [Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task PlainNumericSortConsumesInstructionBudget(LuaCompatibilityVersion version)
        {
            Script script = new(new ScriptOptions { CompatibilityVersion = version });
            script.DoString(
                """
                values = {}
                for i = 1, 64 do
                    values[i] = 65 - i
                end
                """
            );
            script.Options.Sandbox = new SandboxOptions { MaxInstructions = Limit };

            SandboxViolationException error = await Assert
                .That(() => script.DoString("""table.sort(values)"""))
                .Throws<SandboxViolationException>()
                .ConfigureAwait(false);

            await Assert
                .That(error.ViolationType)
                .IsEqualTo(SandboxViolationType.InstructionLimitExceeded)
                .ConfigureAwait(false);
            await Assert.That(error.ConfiguredLimit).IsEqualTo(Limit).ConfigureAwait(false);
        }
    }
}
