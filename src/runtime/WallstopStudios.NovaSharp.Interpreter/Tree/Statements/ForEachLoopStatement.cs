namespace WallstopStudios.NovaSharp.Interpreter.Tree.Statements
{
    using System.Collections.Generic;
    using Debugging;
    using Execution.Scopes;
    using Expressions;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Execution.VM;
    using WallstopStudios.NovaSharp.Interpreter.Tree.Lexer;

    /// <summary>
    /// Represents a Lua generic for loop (`for name in explist do ... end`).
    /// </summary>
    internal class ForEachLoopStatement : Statement
    {
        private readonly RuntimeScopeBlock _stackFrame;
        private readonly RuntimeScopeBlock _closingScope;
        private readonly SymbolRef _closingValue;
        private readonly SymbolRef[] _names;
        private readonly ExprListExpression _rValues;
        private readonly CompositeStatement _block;

        private readonly SourceRef _refFor;

        private readonly SourceRef _refEnd;

        /// <summary>
        /// Parses a generic for loop, capturing iterator names, expressions, and the loop body.
        /// </summary>
        public ForEachLoopStatement(
            ScriptLoadingContext lcontext,
            Token firstNameToken,
            Token forToken
        )
            : base(lcontext)
        {
            //	for namelist in explist do block end |

            List<string> names = new();
            names.Add(firstNameToken.text);

            while (lcontext.Lexer.Current.type == TokenType.Comma)
            {
                lcontext.Lexer.Next();
                Token name = CheckTokenType(lcontext, TokenType.Name);
                names.Add(name.text);
            }

            CheckTokenType(lcontext, TokenType.In);

            _rValues = new ExprListExpression(Expression.ExprList(lcontext), lcontext);

            if (lcontext.Script.CompatibilityProfile.SupportsToBeClosedVariables)
            {
                lcontext.Scope.PushBlock();
                _closingValue = lcontext.Scope.DefineLocal(
                    "(for state)",
                    SymbolRefAttributes.ToBeClosed
                );
            }

            lcontext.Scope.PushBlock();

            _names = new SymbolRef[names.Count];
            // Lua 5.5 makes only the first generic-for variable (the iterator control)
            // const inside the loop body.
            SymbolRefAttributes controlVariableAttributes =
                LuaVersionDefaults.Resolve(lcontext.Script.CompatibilityVersion)
                >= LuaCompatibilityVersion.Lua55
                    ? SymbolRefAttributes.Const
                    : default;
            for (int i = 0; i < names.Count; i++)
            {
                _names[i] = lcontext.Scope.TryDefineLocal(
                    names[i],
                    i == 0 ? controlVariableAttributes : default
                );
            }

            // Loop variables are symbol references, which dynamic expressions cannot hold.
            if (lcontext.IsDynamicExpression)
            {
                throw new DynamicExpressionException(
                    "Unsupported symbol reference expression detected."
                );
            }

            _refFor = forToken.GetSourceRef(CheckTokenType(lcontext, TokenType.Do));

            _block = new CompositeStatement(lcontext);

            _refEnd = CheckTokenType(lcontext, TokenType.End).GetSourceRef();

            _stackFrame = lcontext.Scope.PopBlock();
            _stackFrame.ValueStackSlots = 1;

            if (_closingValue != null)
            {
                _closingScope = lcontext.Scope.PopBlock();
            }

            lcontext.Source.Refs.Add(_refFor);
            lcontext.Source.Refs.Add(_refEnd);
        }

        /// <summary>
        /// Compiles the `for ... in ...` construct per Lua §3.3.5, including iterator preparation, per-iteration assignment, and loop exit patching.
        /// </summary>
        public override void Compile(ByteCode bc)
        {
            //for var_1, ···, var_n in explist do block end

            bc.PushSourceRef(_refFor);

            using (Loop l = new() { Scope = _stackFrame })
            {
                bc.LoopTracker.Loops.Push(l);

                // get iterator tuple
                _rValues.Compile(bc);

                if (_closingScope != null)
                {
                    // The fourth result belongs to the loop, so it must outlive each iteration.
                    bc.EmitEnter(_closingScope);
                    bc.EmitStore(_closingValue, 0, 3);
                }

                // prepares iterator tuple - stack : iterator-tuple
                bc.EmitIterPrep();

                // Every iteration needs a cleared loop scope. Without to-be-closed variables the
                // back edge's Leave already clears it, so Enter runs once, before the loop top.
                // To-be-closed variables must be registered again each iteration, which only
                // Enter does, so then it stays inside the loop.
                bool enterOnce = _stackFrame.ToBeClosed.Length == 0;
                if (enterOnce)
                {
                    bc.EmitEnter(_stackFrame);
                }

                // loop start - stack : iterator-tuple
                int start = bc.GetJumpPointForNextInstruction();
                if (!enterOnce)
                {
                    bc.EmitEnter(_stackFrame);
                }

                // calls f(s, var) - stack : iterator-tuple, iteration result
                bc.EmitIterCall("for..in");

                // exits on a nil first result, otherwise updates the control value and assigns
                // the loop variables - stack : iterator-tuple
                InstructionRef endjump = bc.EmitIterLoop(_names);

                // executes the stuff - stack : iterator-tuple
                _block.Compile(bc);

                bc.PopSourceRef();
                bc.PushSourceRef(_refEnd);

                // loop back again - stack : iterator-tuple
                bc.EmitLeave(_stackFrame);
                bc.EmitJump(OpCode.Jump, start);

                bc.LoopTracker.Loops.Pop();

                int exitpointLoopExit = bc.GetJumpPointForNextInstruction();
                bc.EmitLeave(_stackFrame);

                int exitpointBreaks = bc.GetJumpPointForNextInstruction();

                bc.EmitPop();
                if (_closingScope != null)
                {
                    bc.EmitLeave(_closingScope);
                }

                foreach (InstructionRef i in l.BreakJumps)
                {
                    i.NumVal = exitpointBreaks;
                }

                endjump.NumVal = exitpointLoopExit;

                bc.PopSourceRef();
            }
        }
    }
}
