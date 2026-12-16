namespace WallstopStudios.NovaSharp.Interpreter.Tree.Expressions
{
    using System.Collections.Generic;
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Tree.Lexer;

    /// <summary>
    /// Represents Lua table constructors (<c>{ ... }</c>) with positional, named, and map fields.
    /// </summary>
    internal class TableConstructor : Expression
    {
        private const int MaxPendingPositions = 50;

        private readonly bool _shared;
        private readonly List<ConstructorField> _fields = new();

        private readonly struct ConstructorField
        {
            private ConstructorField(bool isKeyed, Expression key, Expression value)
            {
                IsKeyed = isKeyed;
                Key = key;
                Value = value;
            }

            /// <summary>Gets whether this field stores an explicit key/value pair.</summary>
            internal bool IsKeyed { get; }

            /// <summary>Gets the key expression for a keyed field, or <c>null</c> for a positional field.</summary>
            internal Expression Key { get; }

            /// <summary>Gets the value expression evaluated for this field.</summary>
            internal Expression Value { get; }

            /// <summary>Creates a positional constructor field.</summary>
            /// <param name="value">Expression supplying the next positional value.</param>
            /// <returns>The positional field.</returns>
            internal static ConstructorField Positional(Expression value)
            {
                return new ConstructorField(isKeyed: false, key: null, value: value);
            }

            /// <summary>Creates a keyed constructor field.</summary>
            /// <param name="key">Expression evaluating the field key.</param>
            /// <param name="value">Expression evaluating the field value.</param>
            /// <returns>The keyed field.</returns>
            internal static ConstructorField Keyed(Expression key, Expression value)
            {
                return new ConstructorField(isKeyed: true, key: key, value: value);
            }
        }

        public TableConstructor(ScriptLoadingContext lcontext, bool shared)
            : base(lcontext)
        {
            _shared = shared;

            // here lexer is at the '{', go on
            CheckTokenType(lcontext, TokenType.BrkOpenCurly, TokenType.BrkOpenCurlyShared);

            while (lcontext.Lexer.Current.type != TokenType.BrkCloseCurly)
            {
                switch (lcontext.Lexer.Current.type)
                {
                    case TokenType.Name:
                        {
                            Token assign = lcontext.Lexer.PeekNext();

                            if (assign.type == TokenType.OpAssignment)
                            {
                                StructField(lcontext);
                            }
                            else
                            {
                                ArrayField(lcontext);
                            }
                        }
                        break;
                    case TokenType.BrkOpenSquare:
                        MapField(lcontext);
                        break;
                    default:
                        ArrayField(lcontext);
                        break;
                }

                Token curr = lcontext.Lexer.Current;

                if (curr.type == TokenType.Comma || curr.type == TokenType.SemiColon)
                {
                    lcontext.Lexer.Next();
                }
                else
                {
                    break;
                }
            }

            CheckTokenType(lcontext, TokenType.BrkCloseCurly);
        }

        private void MapField(ScriptLoadingContext lcontext)
        {
            lcontext.Lexer.Next(); // skip '['

            Expression key = Expr(lcontext);

            CheckTokenType(lcontext, TokenType.BrkCloseSquare);

            CheckTokenType(lcontext, TokenType.OpAssignment);

            Expression value = Expr(lcontext);

            _fields.Add(ConstructorField.Keyed(key, value));
        }

        private void StructField(ScriptLoadingContext lcontext)
        {
            Expression key = new LiteralExpression(
                lcontext,
                LuaValue.NewString(lcontext.Lexer.Current.text)
            );
            lcontext.Lexer.Next();

            CheckTokenType(lcontext, TokenType.OpAssignment);

            Expression value = Expr(lcontext);

            _fields.Add(ConstructorField.Keyed(key, value));
        }

        private void ArrayField(ScriptLoadingContext lcontext)
        {
            Expression e = Expr(lcontext);
            _fields.Add(ConstructorField.Positional(e));
        }

        /// <summary>
        /// Emits bytecode that allocates the table and populates every recorded field.
        /// </summary>
        /// <param name="bc">Bytecode builder receiving the emitted instructions.</param>
        public override void Compile(Execution.VM.ByteCode bc)
        {
            bc.EmitNewTable(_shared);

            int pendingPositions = 0;
            int fieldCount = _fields.Count;
            for (int fieldIndex = 0; fieldIndex < fieldCount; fieldIndex++)
            {
                ConstructorField field = _fields[fieldIndex];
                bool isLastField = fieldIndex == fieldCount - 1;
                if (field.IsKeyed)
                {
                    field.Key.CompileScalar(bc);
                    field.Value.CompileScalar(bc);
                    bc.EmitTblInitN(pendingPositions);
                    continue;
                }

                if (isLastField)
                {
                    field.Value.Compile(bc);
                }
                else
                {
                    field.Value.CompileScalar(bc);
                }

                pendingPositions++;
                if (pendingPositions == MaxPendingPositions)
                {
                    bc.EmitTblInitI(isLastField, pendingPositions);
                    pendingPositions = 0;
                }
            }

            if (pendingPositions > 0)
            {
                bool lastFieldIsPositional = !_fields[^1].IsKeyed;
                bc.EmitTblInitI(lastFieldIsPositional, pendingPositions);
            }
        }

        /// <summary>
        /// Evaluates the constructor at runtime; only shared (prime) tables can be built dynamically.
        /// </summary>
        /// <param name="context">Execution context used to evaluate keys and values.</param>
        /// <returns>The constructed table literal.</returns>
        /// <exception cref="DynamicExpressionException">
        /// Thrown when a dynamic expression attempts to allocate a non-shared table.
        /// </exception>
        public override LuaValue Eval(ScriptExecutionContext context)
        {
            if (!_shared)
            {
                throw new DynamicExpressionException(
                    "Dynamic Expressions cannot define new non-prime tables."
                );
            }

            LuaValue tval = LuaValue.NewPrimeTable();
            Table t = tval.Table;

            int idx = 0;
            List<LuaValue> pending = null;
            for (int fieldIndex = 0; fieldIndex < _fields.Count; fieldIndex++)
            {
                ConstructorField field = _fields[fieldIndex];
                bool isLastField = fieldIndex == _fields.Count - 1;
                if (field.IsKeyed)
                {
                    LuaValue key = field.Key.Eval(context);
                    LuaValue value = field.Value.Eval(context);
                    t.SetValue(key, value);
                    continue;
                }

                LuaValue evaluated = field.Value.Eval(context);
                if (isLastField && evaluated.Type == DataType.Tuple)
                {
                    FlushPending(t, pending, ref idx);
                    foreach (LuaValue element in evaluated.Tuple)
                    {
                        t.Set(++idx, element);
                    }

                    continue;
                }

                pending ??= new List<LuaValue>(MaxPendingPositions);
                pending.Add(evaluated.ToScalar());
                if (pending.Count == MaxPendingPositions)
                {
                    FlushPending(t, pending, ref idx);
                }
            }

            FlushPending(t, pending, ref idx);
            return tval;
        }

        private static void FlushPending(Table table, List<LuaValue> pending, ref int idx)
        {
            if (pending == null)
            {
                return;
            }

            for (int i = 0; i < pending.Count; i++)
            {
                table.Set(++idx, pending[i]);
            }

            pending.Clear();
        }
    }
}
