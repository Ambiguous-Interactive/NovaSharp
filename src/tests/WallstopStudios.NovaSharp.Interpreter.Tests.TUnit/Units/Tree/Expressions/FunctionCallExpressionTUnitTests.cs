namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Tree.Expressions
{
    using System;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Execution.VM;
    using WallstopStudios.NovaSharp.Interpreter.Tree;
    using WallstopStudios.NovaSharp.Interpreter.Tree.Expressions;
    using WallstopStudios.NovaSharp.Interpreter.Tree.Lexer;

    internal sealed class FunctionCallExpressionTUnitTests
    {
        [global::TUnit.Core.Test]
        public async Task CompileEmitsCallWithParenthesizedArguments()
        {
            FunctionCallExpression expression = CreateExpression("(1, \"two\")", out Script script);
            ByteCode byteCode = new(script);

            expression.Compile(byteCode);

            InstructionRef call = byteCode.GetLastInstruction();

            await Assert.That(call.OpCode).IsEqualTo(OpCode.Call);
            await Assert.That(call.NumVal).IsEqualTo(2);
            await Assert.That(call.Name).IsEqualTo("stub::callee");
            bool containsNumberLiteral = HasLiteral(byteCode, value => value.Number == 1);
            await Assert.That(containsNumberLiteral).IsTrue();
            bool containsStringLiteral = HasLiteral(byteCode, value => value.String == "two");
            await Assert.That(containsStringLiteral).IsTrue();
        }

        [global::TUnit.Core.Test]
        public async Task CompileEmitsThisCallForColonSyntax()
        {
            FunctionCallExpression expression = CreateExpression(
                "(42)",
                out Script script,
                "withColon"
            );
            ByteCode byteCode = new(script);

            expression.Compile(byteCode);

            int copyIndex = FindOpcode(byteCode, OpCode.Copy);
            int indexIndex = FindOpcode(byteCode, OpCode.IndexN);
            int swapIndex = FindOpcode(byteCode, OpCode.Swap);
            InstructionRef thisCall = byteCode.GetLastInstruction();

            await Assert.That(copyIndex).IsGreaterThanOrEqualTo(0);
            await Assert.That(indexIndex).IsEqualTo(copyIndex + 1);
            await Assert.That(swapIndex).IsEqualTo(indexIndex + 1);

            Instruction copy = byteCode.Code[copyIndex];
            Instruction swap = byteCode.Code[swapIndex];

            await Assert.That(copy.NumVal).IsEqualTo(0);
            await Assert
                .That(byteCode.GetInstructionValue(indexIndex).String)
                .IsEqualTo("withColon");
            await Assert.That(swap.NumVal).IsEqualTo(0);
            await Assert.That(swap.NumVal2).IsEqualTo(1);
            await Assert.That(thisCall.OpCode).IsEqualTo(OpCode.ThisCall);
            await Assert.That(thisCall.NumVal).IsEqualTo(2);
            await Assert.That(thisCall.Name).IsEqualTo("stub::callee");
        }

        [global::TUnit.Core.Test]
        public async Task ConstructorAllowsStringLiteralArguments()
        {
            FunctionCallExpression expression = CreateExpression("\"payload\"", out Script script);
            ByteCode byteCode = new(script);

            expression.Compile(byteCode);

            InstructionRef call = byteCode.GetLastInstruction();

            await Assert.That(call.OpCode).IsEqualTo(OpCode.Call);
            await Assert.That(call.NumVal).IsEqualTo(1);
            bool containsStringLiteral = HasLiteral(byteCode, value => value.String == "payload");
            await Assert.That(containsStringLiteral).IsTrue();
        }

        [global::TUnit.Core.Test]
        public async Task ConstructorAllowsTableConstructorArguments()
        {
            FunctionCallExpression expression = CreateExpression(
                "{ value = 1 }",
                out Script script
            );
            ByteCode byteCode = new(script);

            expression.Compile(byteCode);

            InstructionRef call = byteCode.GetLastInstruction();

            await Assert.That(call.OpCode).IsEqualTo(OpCode.Call);
            await Assert.That(call.NumVal).IsEqualTo(1);
        }

        [global::TUnit.Core.Test]
        public async Task ConstructorThrowsWhenArgumentsMissing()
        {
            Script script = new();
            ScriptLoadingContext context = new(script)
            {
                Lexer = new Lexer(0, string.Empty, true, script.CompatibilityVersion),
            };
            Expression callee = new FunctionExpressionStub(context, "broken::callee");

            SyntaxErrorException exception = Assert.Throws<SyntaxErrorException>(() =>
            {
                _ = new FunctionCallExpression(context, callee, null);
            })!;

            await Assert.That(exception.Message).Contains("function arguments expected");
            await Assert.That(exception.IsPrematureStreamTermination).IsTrue();
        }

        private static FunctionCallExpression CreateExpression(
            string argumentSource,
            out Script script,
            string methodName = null
        )
        {
            script = new Script();
            ScriptLoadingContext context = new(script)
            {
                Lexer = new Lexer(0, argumentSource, true, script.CompatibilityVersion),
            };
            Expression callee = new FunctionExpressionStub(context, "stub::callee");
            Token? methodToken =
                methodName == null ? (Token?)null : CreateToken(TokenType.Name, methodName);
            return new FunctionCallExpression(context, callee, methodToken);
        }

        private static Token CreateToken(TokenType type, string text)
        {
            return new Token(type, 0, 0, 0, 0, 0, 0, 0, text);
        }

        private sealed class FunctionExpressionStub : Expression
        {
            private readonly string _friendlyName;

            public FunctionExpressionStub(ScriptLoadingContext context, string friendlyName)
                : base(context)
            {
                _friendlyName = friendlyName;
            }

            public override void Compile(ByteCode bc)
            {
                bc.EmitLiteral(LuaValue.NewString("function-stub"));
            }

            public override string GetFriendlyDebugName()
            {
                return _friendlyName;
            }

            public override LuaValue Eval(ScriptExecutionContext context)
            {
                return LuaValue.Nil;
            }
        }

        private static int FindOpcode(ByteCode byteCode, OpCode opCode)
        {
            for (int i = 0; i < byteCode.Code.Count; i++)
            {
                if (byteCode.Code[i].OpCode == opCode)
                {
                    return i;
                }
            }

            return -1;
        }

        private static bool HasLiteral(ByteCode byteCode, Func<LuaValue, bool> predicate)
        {
            for (int i = 0; i < byteCode.Code.Count; i++)
            {
                if (
                    byteCode.Code[i].OpCode == OpCode.Literal
                    && predicate(byteCode.GetInstructionValue(i))
                )
                {
                    return true;
                }
            }

            return false;
        }
    }
}
