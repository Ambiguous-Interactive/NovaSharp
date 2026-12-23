namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Execution.ProcessorExecution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Debugging;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution.Scopes;
    using WallstopStudios.NovaSharp.Interpreter.Execution.VM;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.LuaFixtures;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    internal sealed class ProcessorStackOperationsTUnitTests
    {
        private static readonly double[] DescendingPair = { 3d, 2d };
        private static readonly double[] AscendingTriple = { 2d, 3d, 4d };

        [global::TUnit.Core.Test]
        public async Task ExecCNotThrowsWhenConditionIsNotBoolean()
        {
            Script script = new();
            Processor processor = script.GetMainProcessorForTests();
            FastStack<LuaValue> valueStack = processor.GetValueStackForTests();
            valueStack.Clear();
            valueStack.Push(LuaValue.NewString("not-bool"));
            valueStack.Push(LuaValue.NewNumber(1));

            InternalErrorException exception = ExpectException<InternalErrorException>(() =>
                processor.ExecCNotForTests(new Instruction(SourceRef.GetClrLocation()))
            );

            await Assert.That(exception.Message).Contains("CNOT had non-bool arg");
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public async Task RootScopeCloseVariablesReleaseOnExit(LuaCompatibilityVersion version)
        {
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<ProcessorStackOperationsTUnitTests>();
            Script script = new(version, CoreModulePresets.Complete);

            LuaValue result = fixtures.RunFixture(script);

            await Assert
                .That(result.String)
                .IsEqualTo("root|nested|root|c,b,a,d,c,b,a,e")
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(0)]
        [global::TUnit.Core.Arguments(-1)]
        public async Task ExecBeginFnClearsExistingScopeTracking(int rootBlockLastIndex)
        {
            Script script = new();
            Processor processor = script.GetMainProcessorForTests();
            processor.ClearCallStackForTests();

            CallStackItem frame = new()
            {
                BlocksToClose = new List<List<SymbolRef>> { new List<SymbolRef>() },
                ToBeClosedIndices = new HashSet<int> { 0 },
                LocalScope = Array.Empty<ValueSlot>(),
                ClosureScope = new ClosureContext(),
            };
            processor.PushCallStackFrameForTests(frame);

            Instruction instruction = new Instruction(SourceRef.GetClrLocation())
            {
                NumVal = 1,
                NumVal2 = rootBlockLastIndex,
                SymbolList = new[] { SymbolRef.Local("tmp", 0) },
            };

            processor.ExecBeginFnForTests(instruction);

            await Assert.That(frame.BlocksToClose).IsNull().ConfigureAwait(false);
            await Assert.That(frame.ToBeClosedIndices).IsNull().ConfigureAwait(false);
            await Assert.That(frame.LocalScope).IsNotNull().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ExecArgsRejectsNegativeArgumentCountForZeroParameters()
        {
            Script script = new();
            Processor processor = script.GetMainProcessorForTests();
            processor.ClearCallStackForTests();

            CallStackItem frame = new()
            {
                ArgumentCount = -1,
                LocalScope = Array.Empty<ValueSlot>(),
                ClosureScope = new ClosureContext(),
            };
            processor.PushCallStackFrameForTests(frame);

            Instruction instruction = new(SourceRef.GetClrLocation())
            {
                SymbolList = Array.Empty<SymbolRef>(),
            };

            InternalErrorException exception = ExpectException<InternalErrorException>(() =>
                processor.ExecArgsForTests(instruction)
            );

            await Assert
                .That(exception.Message)
                .Contains("Invalid function argument stack range")
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task PopExecStackAndCheckVStackReturnsReturnAddressWhenGuardMatches()
        {
            Script script = new();
            Processor processor = script.GetMainProcessorForTests();
            processor.ClearCallStackForTests();
            processor.PushCallStackFrameForTests(
                new CallStackItem() { BasePointer = 3, ReturnAddress = 42 }
            );

            int returnAddress = processor.PopExecStackAndCheckVStackForTests(3);
            await Assert.That(returnAddress).IsEqualTo(42);
        }

        [global::TUnit.Core.Test]
        public void PopExecStackAndCheckVStackThrowsWhenGuardDiffers()
        {
            Script script = new();
            Processor processor = script.GetMainProcessorForTests();
            processor.ClearCallStackForTests();
            processor.PushCallStackFrameForTests(
                new CallStackItem() { BasePointer = 2, ReturnAddress = 7 }
            );

            ExpectException<InternalErrorException>(() =>
                processor.PopExecStackAndCheckVStackForTests(0)
            );
        }

        [global::TUnit.Core.Test]
        public async Task SetGlobalSymbolThrowsWhenEnvIsNotTable()
        {
            InvalidOperationException exception = ExpectException<InvalidOperationException>(() =>
                Processor.SetGlobalSymbolForTests(
                    LuaValue.NewString("not-table"),
                    "value",
                    LuaValue.NewNumber(1)
                )
            );

            await Assert.That(exception.Message).Contains("_ENV is not a table");
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task SetGlobalSymbolStoresValueAndTreatsNullAsNil(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version);
            LuaValue env = LuaValue.NewTable(script.Globals);

            Processor.SetGlobalSymbolForTests(env, "answer", LuaValue.NewNumber(42));
            await Assert.That(env.Table.Get("answer").Number).IsEqualTo(42d);

            Processor.SetGlobalSymbolForTests(env, "cleared", LuaValue.Nil);
            await Assert.That(env.Table.Get("cleared").IsNil).IsTrue();
        }

        [global::TUnit.Core.Test]
        public void AssignGenericSymbolRejectsDefaultEnvSymbol()
        {
            Script script = new();
            Processor processor = script.GetMainProcessorForTests();

            ExpectException<ArgumentException>(() =>
                processor.AssignGenericSymbol(SymbolRef.DefaultEnv, LuaValue.NewNumber(1))
            );
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task AssignGenericSymbolUpdatesGlobalScope(LuaCompatibilityVersion version)
        {
            Script script = new(version);
            Processor processor = script.GetMainProcessorForTests();

            SymbolRef global = SymbolRef.Global("greeting", SymbolRef.DefaultEnv);
            processor.AssignGenericSymbol(global, LuaValue.NewString("hello"));

            await Assert.That(script.Globals.Get("greeting").String).IsEqualTo("hello");
        }

        [global::TUnit.Core.Test]
        public async Task AssignGenericSymbolUpdatesLocalScope()
        {
            Script script = new();
            Processor processor = script.GetMainProcessorForTests();
            processor.ClearCallStackForTests();

            CallStackItem frame = new()
            {
                LocalScope = new[] { new ValueSlot() },
                ClosureScope = new ClosureContext(),
            };
            processor.PushCallStackFrameForTests(frame);

            processor.AssignGenericSymbol(SymbolRef.Local("value", 0), LuaValue.NewNumber(7));
            await Assert.That(frame.LocalScope[0].Value.Number).IsEqualTo(7d);
        }

        [global::TUnit.Core.Test]
        public async Task AssignGenericSymbolUpdatesUpValueScope()
        {
            Script script = new();
            Processor processor = script.GetMainProcessorForTests();
            processor.ClearCallStackForTests();

            ClosureContext closure = new(
                new[] { SymbolRef.UpValue("uv", 0) },
                new[] { new UpvalueCell(LuaValue.Nil) }
            );
            CallStackItem frame = new()
            {
                LocalScope = Array.Empty<ValueSlot>(),
                ClosureScope = closure,
            };
            processor.PushCallStackFrameForTests(frame);

            processor.AssignGenericSymbol(SymbolRef.UpValue("uv", 0), LuaValue.NewNumber(11));
            await Assert.That(frame.ClosureScope[0].Number).IsEqualTo(11d);
        }

        [global::TUnit.Core.Test]
        public void AssignGenericSymbolThrowsForUnexpectedSymbolType()
        {
            Script script = new();
            Processor processor = script.GetMainProcessorForTests();

            SymbolRef invalid = SymbolRef.Local("value", 0);
            invalid.SymbolType = (SymbolRefType)999;

            ExpectException<InternalErrorException>(() =>
                processor.AssignGenericSymbol(invalid, LuaValue.NewNumber(1))
            );
        }

        [global::TUnit.Core.Test]
        public void GetGenericSymbolThrowsForUnexpectedSymbolType()
        {
            Script script = new();
            Processor processor = script.GetMainProcessorForTests();

            SymbolRef invalid = SymbolRef.Local("value", 0);
            invalid.SymbolType = (SymbolRefType)999;

            ExpectException<InternalErrorException>(() => processor.GetGenericSymbol(invalid));
        }

        [global::TUnit.Core.Test]
        public async Task StackTopToArrayReturnsValuesWithoutAlteringStackWhenNotPopping()
        {
            Script script = new();
            Processor processor = script.GetMainProcessorForTests();
            FastStack<LuaValue> stack = processor.GetValueStackForTests();
            stack.Clear();
            stack.Push(LuaValue.NewNumber(1));
            stack.Push(LuaValue.NewNumber(2));
            stack.Push(LuaValue.NewNumber(3));

            LuaValue[] peeked = processor.StackTopToArrayForTests(2, pop: false);
            double[] peekedNumbers = peeked.Select(v => v.Number).ToArray();
            await Assert.That(peekedNumbers.Length).IsEqualTo(DescendingPair.Length);
            await Assert.That(peekedNumbers[0]).IsEqualTo(DescendingPair[0]);
            await Assert.That(peekedNumbers[1]).IsEqualTo(DescendingPair[1]);
            await Assert.That(stack.Count).IsEqualTo(3);

            LuaValue[] popped = processor.StackTopToArrayForTests(2, pop: true);
            double[] poppedNumbers = popped.Select(v => v.Number).ToArray();
            await Assert.That(poppedNumbers.Length).IsEqualTo(DescendingPair.Length);
            await Assert.That(poppedNumbers[0]).IsEqualTo(DescendingPair[0]);
            await Assert.That(poppedNumbers[1]).IsEqualTo(DescendingPair[1]);
            await Assert.That(stack.Count).IsEqualTo(1);
        }

        [global::TUnit.Core.Test]
        public async Task StackTopToArrayReverseReturnsValuesInAscendingOrder()
        {
            Script script = new();
            Processor processor = script.GetMainProcessorForTests();
            FastStack<LuaValue> stack = processor.GetValueStackForTests();
            stack.Clear();
            stack.Push(LuaValue.NewNumber(1));
            stack.Push(LuaValue.NewNumber(2));
            stack.Push(LuaValue.NewNumber(3));
            stack.Push(LuaValue.NewNumber(4));

            LuaValue[] peeked = processor.StackTopToArrayReverseForTests(3, pop: false);
            double[] peekedNumbers = peeked.Select(v => v.Number).ToArray();
            await Assert.That(peekedNumbers.Length).IsEqualTo(AscendingTriple.Length);
            await Assert.That(peekedNumbers[0]).IsEqualTo(AscendingTriple[0]);
            await Assert.That(peekedNumbers[1]).IsEqualTo(AscendingTriple[1]);
            await Assert.That(peekedNumbers[2]).IsEqualTo(AscendingTriple[2]);
            await Assert.That(stack.Count).IsEqualTo(4);

            LuaValue[] popped = processor.StackTopToArrayReverseForTests(3, pop: true);
            double[] poppedNumbers = popped.Select(v => v.Number).ToArray();
            await Assert.That(poppedNumbers.Length).IsEqualTo(AscendingTriple.Length);
            await Assert.That(poppedNumbers[0]).IsEqualTo(AscendingTriple[0]);
            await Assert.That(poppedNumbers[1]).IsEqualTo(AscendingTriple[1]);
            await Assert.That(poppedNumbers[2]).IsEqualTo(AscendingTriple[2]);
            await Assert.That(stack.Count).IsEqualTo(1);
        }

        [global::TUnit.Core.Test]
        public void PushCallStackFrameForTestsRejectsNullFrames()
        {
            Script script = new();
            Processor processor = script.GetMainProcessorForTests();

            ExpectException<ArgumentNullException>(() =>
                processor.PushCallStackFrameForTests(null)
            );
        }

        [global::TUnit.Core.Test]
        public async Task ClearCallStackForTestsEmptiesExistingFrames()
        {
            Script script = new();
            Processor processor = script.GetMainProcessorForTests();

            processor.PushCallStackFrameForTests(new CallStackItem());
            processor.PushCallStackFrameForTests(new CallStackItem());

            processor.ClearCallStackForTests();

            FastStack<CallStackItem> executionStack = processor.GetExecutionStackForTests();
            await Assert.That(executionStack.Count).IsEqualTo(0);
        }

        private static TException ExpectException<TException>(Action action)
            where TException : Exception
        {
            try
            {
                action();
            }
            catch (TException ex)
            {
                return ex;
            }

            throw new InvalidOperationException(
                $"Expected exception of type {typeof(TException).Name}."
            );
        }
    }
}
