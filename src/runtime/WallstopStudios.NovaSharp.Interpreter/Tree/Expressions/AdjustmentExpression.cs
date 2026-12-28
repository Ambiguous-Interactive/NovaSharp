namespace WallstopStudios.NovaSharp.Interpreter.Tree.Expressions
{
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Execution;

    /// <summary>
    /// Represents a parenthesized expression that enforces scalar semantics (Lua tuple → single value).
    /// </summary>
    internal class AdjustmentExpression : Expression
    {
        /// <summary>
        /// Gets the expression whose result is adjusted to a scalar.
        /// </summary>
        internal Expression Operand { get; }

        /// <summary>
        /// Initializes a new scalar adjustment expression wrapping the supplied expression.
        /// </summary>
        public AdjustmentExpression(ScriptLoadingContext lcontext, Expression exp)
            : base(lcontext)
        {
            Operand = exp;
        }

        /// <inheritdoc />
        public override void Compile(Execution.VM.ByteCode bc)
        {
            // Parentheses force single-value semantics only when the operand can itself produce
            // multiple values (calls and varargs). Scalar expressions already leave one value, so
            // skipping the redundant SCALAR instruction preserves exact stack behavior and keeps
            // parenthesized arithmetic such as `((a + b) * c)` out of the scalar handler.
            Operand.CompileScalar(bc);
        }

        /// <inheritdoc />
        public override LuaValue Eval(ScriptExecutionContext context)
        {
            return Operand.Eval(context).ToScalar();
        }
    }
}
