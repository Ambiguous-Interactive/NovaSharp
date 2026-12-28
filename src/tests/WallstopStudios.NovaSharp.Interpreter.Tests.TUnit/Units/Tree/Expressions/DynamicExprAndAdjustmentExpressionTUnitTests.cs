namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Tree.Expressions
{
    using System;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Execution.VM;
    using WallstopStudios.NovaSharp.Interpreter.Tests;
    using WallstopStudios.NovaSharp.Interpreter.Tests.Units;
    using WallstopStudios.NovaSharp.Interpreter.Tree;
    using WallstopStudios.NovaSharp.Interpreter.Tree.Expressions;

    internal sealed class DynamicExprExpressionTUnitTests
    {
        [global::TUnit.Core.Test]
        public async Task EvalDelegatesAndMarksContextAnonymous()
        {
            Script script = new();
            ScriptLoadingContext context = new(script);
            SymbolRef dynamicRef = SymbolRef.Global("value", SymbolRef.DefaultEnv);
            StubExpression inner = new(context, LuaValue.NewNumber(7), dynamicRef);
            DynamicExprExpression expression = new(inner, context);
            ScriptExecutionContext executionContext = TestHelpers.CreateExecutionContext(script);

            LuaValue result = expression.Eval(executionContext);

            await Assert.That(context.Anonymous).IsTrue().ConfigureAwait(false);
            await Assert.That(inner.EvalCount).IsEqualTo(1).ConfigureAwait(false);
            await Assert.That(result.Number).IsEqualTo(7).ConfigureAwait(false);
            await Assert
                .That(expression.FindDynamic(executionContext))
                .IsEqualTo(dynamicRef)
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task CompileThrowsInvalidOperation()
        {
            Script script = new();
            ScriptLoadingContext context = new(script);
            DynamicExprExpression expression = new(
                new StubExpression(context, LuaValue.NewNumber(1)),
                context
            );

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() =>
                expression.Compile(new ByteCode(script))
            );
            await Assert.That(exception).IsNotNull().ConfigureAwait(false);
        }
    }

    internal sealed class AdjustmentExpressionTUnitTests
    {
        [global::TUnit.Core.Test]
        public async Task EvalReturnsScalarValue()
        {
            Script script = new();
            ScriptLoadingContext context = new(script);
            LuaValue tuple = LuaValue.NewTuple(LuaValue.NewNumber(5), LuaValue.NewNumber(9));
            AdjustmentExpression expression = new(context, new StubExpression(context, tuple));
            ScriptExecutionContext executionContext = TestHelpers.CreateExecutionContext(script);

            LuaValue result = expression.Eval(executionContext);

            await Assert.That(result.Number).IsEqualTo(5).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task CompileEmitsScalarInstructionOnlyForMultiValueOperands()
        {
            Script script = new();
            ScriptLoadingContext context = new(script);
            StubExpression scalarInner = new(context, LuaValue.NewNumber(3));
            AdjustmentExpression scalarExpression = new(context, scalarInner);
            ByteCode scalarByteCode = new(script);

            scalarExpression.Compile(scalarByteCode);

            await Assert.That(scalarInner.CompileCount).IsEqualTo(1).ConfigureAwait(false);
            await Assert
                .That(scalarByteCode.Code[^1].OpCode)
                .IsEqualTo(OpCode.Nop)
                .ConfigureAwait(false);

            StubExpression multiInner = new(context, LuaValue.NewNumber(3), isMultiValue: true);
            AdjustmentExpression multiExpression = new(context, multiInner);
            ByteCode multiByteCode = new(script);

            multiExpression.Compile(multiByteCode);

            await Assert.That(multiInner.CompileCount).IsEqualTo(1).ConfigureAwait(false);
            await Assert
                .That(multiByteCode.Code[^1].OpCode)
                .IsEqualTo(OpCode.Scalar)
                .ConfigureAwait(false);
        }
    }

    internal sealed class StubExpression : Expression
    {
        private readonly LuaValue _value;
        private readonly SymbolRef _dynamic;
        private readonly bool _isMultiValue;

        internal StubExpression(
            ScriptLoadingContext context,
            LuaValue value,
            SymbolRef dynamicRef = null,
            bool isMultiValue = false
        )
            : base(context)
        {
            _value = value;
            _dynamic = dynamicRef;
            _isMultiValue = isMultiValue;
        }

        internal override bool IsMultiValue => _isMultiValue;

        internal int CompileCount { get; private set; }

        internal int EvalCount { get; private set; }

        public override void Compile(ByteCode bc)
        {
            CompileCount++;
            bc.EmitNop("stub");
        }

        public override LuaValue Eval(ScriptExecutionContext context)
        {
            EvalCount++;
            return _value;
        }

        public override SymbolRef FindDynamic(ScriptExecutionContext context)
        {
            return _dynamic;
        }
    }
}
