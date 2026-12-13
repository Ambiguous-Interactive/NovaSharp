namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Execution.ProcessorExecution
{
    using System;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using global::TUnit.Core;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.Debugging;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution.VM;
    using WallstopStudios.NovaSharp.Interpreter.Modules;

    /// <summary>
    /// Guards the value-stack shape when integer arithmetic raises Lua 5.3+ divide-by-zero errors.
    /// </summary>
    /// <remarks>
    /// A failing binary opcode must consume both operands before it throws. Retaining the left
    /// operand leaves a stale slot that debugger value-stack snapshots see, and that can deny the
    /// error message handler the room it needs under a tight stack ceiling.
    /// </remarks>
    internal sealed class IntegerArithmeticErrorStackTUnitTests
    {
        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task FloorDivisionByZeroReleasesBothOperands(LuaCompatibilityVersion version)
        {
            await AssertFailedOperationReleasesOperands(version, OpCode.FloorDiv)
                .ConfigureAwait(false);
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task ModuloByZeroReleasesBothOperands(LuaCompatibilityVersion version)
        {
            await AssertFailedOperationReleasesOperands(version, OpCode.Mod).ConfigureAwait(false);
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task IntegerArithmeticErrorsRemainCatchable(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"local okDivision, divisionError = pcall(function()
                    return 1 // 0
                end)
                local okModulo, moduloError = pcall(function()
                    return 1 % 0
                end)
                local summary = tostring(okDivision)
                    .. ':' .. tostring(okModulo)
                    .. ':' .. tostring(divisionError:find('divide by zero') ~= nil)
                    .. ':' .. tostring(moduloError:find('n%%0') ~= nil)
                print(summary)
                return summary"
            );

            await Assert
                .That(result.String)
                .IsEqualTo("false:false:true:true")
                .ConfigureAwait(false);
        }

        private static async Task AssertFailedOperationReleasesOperands(
            LuaCompatibilityVersion version,
            OpCode opCode
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            Processor processor = script.GetMainProcessorForTests();
            FastStack<LuaValue> stack = processor.GetValueStackForTests();
            stack.Clear();
            stack.Push(LuaValue.NewInteger(1));
            stack.Push(LuaValue.NewInteger(0));

            Instruction instruction = new(SourceRef.GetClrLocation());
            Action operation =
                opCode == OpCode.FloorDiv
                    ? () => processor.ExecFloorDivForTests(instruction, instructionPtr: 0)
                    : () => processor.ExecModForTests(instruction, instructionPtr: 0);

            ExpectException<ScriptRuntimeException>(operation);

            await Assert.That(stack.Count).IsEqualTo(0).ConfigureAwait(false);
        }

        private static TException ExpectException<TException>(Action action)
            where TException : Exception
        {
            try
            {
                action();
            }
            catch (TException exception)
            {
                return exception;
            }

            throw new InvalidOperationException(
                $"Expected {typeof(TException).Name} to be thrown."
            );
        }
    }
}
