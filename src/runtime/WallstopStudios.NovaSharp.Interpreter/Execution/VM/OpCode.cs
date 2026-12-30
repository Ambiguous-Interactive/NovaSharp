namespace WallstopStudios.NovaSharp.Interpreter.Execution.VM
{
    using System;

    /// <summary>
    /// Defines the NovaSharp VM instruction set. Values must remain stable because they are persisted in chunk dumps.
    /// </summary>
    internal enum OpCode
    {
        [Obsolete("Use a specific OpCode.", false)]
        Unknown = -1, // Reserved sentinel for uninitialized or invalid opcodes.

        // Meta-opcodes
        Nop = 0, // Does not perform any operation.
        Debug = 1, // Does not perform any operation. Used to help debugging.

        // Stack ops and assignment
        Pop = 2, // Discards the topmost n elements from the v-stack.
        Copy = 3, // Copies the n-th value of the stack on the top
        Swap = 4, // Swaps two entries relative to the v-stack
        Literal = 5, // Pushes a literal (constant value) on the stack.
        Closure = 6, // Creates a closure on the top of the v-stack, using the symbols for upvalues and num-val for entry point of the function.
        NewTable = 7, // Creates a new empty table on the stack
        TblInitN = 8, // Initializes a table named entry
        TblInitI = 9, // Initializes a table positional entry

        StoreLcl = 10,
        Local = 11,
        StoreUpv = 12,
        UpValue = 13,
        IndexSet = 14, // Stores into an indexed table; a single-target write may carry a local base Symbol and local index slot (NumVal = slot + 1) with the value on top of the stack.
        Index = 15,
        IndexSetN = 16,
        IndexN = 17,
        IndexSetL = 18,
        IndexL = 19,

        // Stack-frame ops and calls
        Clean = 20, // Cleansup locals setting them as null

        Meta = 21, // Injects function metadata used for reflection things (dumping, debugging)
        BeginFn = 22, // Adjusts for start of function, taking in parameters and allocating locals
        Args = 23, // Takes the arguments passed to a function and sets the appropriate symbols in the local scope
        Call = 24, // Calls the function specified on the specified element from the top of the v-stack. If the function is a NovaSharp function, it pushes its numeric value on the v-stack, then pushes the current PC onto the x-stack, enters the function closure and jumps to the function first instruction. If the function is a CLR function, it pops the function value from the v-stack, then invokes the function synchronously and finally pushes the result on the v-stack.
        ThisCall = 25, // Same as call, but the call is a ':' method invocation
        Ret = 26, // Pops the top n values of the v-stack. Then pops an X value from the v-stack. Then pops X values from the v-stack. Afterwards, it pushes the top n values popped in the first step, pops the top of the x-stack and jumps to that location.

        // Jumps
        Jump = 27, // Jumps to the specified PC
        Jf = 28, // Pops the top of the v-stack and jumps to the specified location if it's false
        JNil = 29, // Jumps if the top of the stack is nil
        ForLoop = 30, // Numeric for-loop back edge, fusing reference Lua's OP_FORLOOP: advances the control triple [limit, step, index] on the v-stack and falls through to the exit when the loop is done. An integer loop (top-2 holds the remaining-iteration counter installed by ForPrep) decrements the counter and adds the integer step; a float loop adds the step and compares the index against the limit honoring the step's sign. When NumVal2 >= 0 the loop scope has no to-be-closed variables: a continuing iteration clears the scope slots Symbol.IndexValue..NumVal2, stores the new index in the control variable (slot Symbol.IndexValue) and resumes at the body (NumVal + 2), past the Enter/StoreLcl pair at NumVal that only the first iteration runs. When NumVal2 < 0 the explicit Leave/Enter pair manages the scope and a continuing iteration jumps to NumVal.
        JtOrPop = 31, // Peeks at the topmost value of the v-stack as a boolean. If true, it performs a jump, otherwise it removes the topmost value from the v-stack.
        JfOrPop = 32, // Peeks at the topmost value of the v-stack as a boolean. If false, it performs a jump, otherwise it removes the topmost value from the v-stack.

        // Operators
        Concat = 33, // Concatenation of the two topmost operands on the v-stack. When the next instructions continue a right-associative run of string/number operands, the handler builds that run once and skips the folded pair instructions; a pair that can reach __concat stays pairwise, while scalar sub-runs still fuse.
        LessEq = 34, // Compare <= of the two topmost operands on the v-stack
        Less = 35, // Compare < of the two topmost operands on the v-stack
        Eq = 36, // Compare == of the two topmost operands on the v-stack
        Add = 37, // Addition of the two topmost operands on the v-stack
        Sub = 38, // Subtraction of the two topmost operands on the v-stack
        Mul = 39, // Multiplication of the two topmost operands on the v-stack
        Div = 40, // Division of the two topmost operands on the v-stack
        Mod = 41, // Modulus of the two topmost operands on the v-stack
        Not = 42, // Logical inversion of the topmost operand on the v-stack
        Len = 43, // Size operator of the topmost operand on the v-stack
        Neg = 44, // Negation (unary minus) operator of the topmost operand on the v-stack
        Power = 45, // Power of the two topmost operands on the v-stack
        CNot = 46, // Conditional NOT - takes second operand from the v-stack (must be bool), if true execs a NOT otherwise execs a TOBOOL

        // Type conversions and manipulations
        MkTuple = 47, // Creates a tuple from the topmost n values
        Scalar = 48, // Converts the topmost tuple to a scalar
        ToBool = 51, // Converts the top of the stack to a boolean
        IterCall = 52, // Generic-for call: pushes the iterator tuple's function, state, and control, then calls function(state, control); Name carries the call-site debug name
        Enter = 53, // Prepares a scope block (clears locals and registers to-be-closed variables)
        Leave = 54, // Leaves a scope block (normal flow, closes to-be-closed variables)
        Exit = 55, // Leaves a scope block due to break/goto (closes to-be-closed variables)
        ForPrep = 66, // Prepares the numeric for-loop control triple [limit, step, index] on the v-stack from the raw expression results, validating and converting them in reference Lua's order, and jumps past the loop when the body must not run. Integer loops (integer index and step, Lua 5.3+) replace the limit with the remaining-iteration counter computed with reference Lua's unsigned arithmetic, so the visible control variable can never wrap around; every other loop normalizes all three controls to floats.

        // Iterators
        IterPrep = 56, // Prepares an iterator for execution
        IterLoop = 57, // Generic-for results: pops the call results; a nil first result jumps to NumVal (the loop exit), otherwise stores it as the iterator tuple's control and assigns every result to the loop variables in SymbolList as fresh locals

        // Extended operators
        BitAnd = 59,
        BitOr = 60,
        BitXor = 61,
        BitNot = 62,
        ShiftLeft = 63,
        ShiftRight = 64,
        FloorDiv = 65,
        AddLiteral = 67, // Adds the top operand to the inline numeric literal in Value
        SubLiteral = 68, // Subtracts the inline numeric literal in Value from the top operand
        MulLiteral = 69, // Multiplies the top operand by the inline numeric literal in Value
        DivLiteral = 70, // Divides the top operand by the inline numeric literal in Value
        ModLiteral = 71, // Modulus of the top operand and the inline numeric literal in Value
        FloorDivLiteral = 72, // Floor-divides the top operand by the inline numeric literal in Value
        PowerLiteral = 73, // Raises the top operand to the inline numeric literal in Value
        EqLiteral = 74, // Compares the top operand for equality with the inline numeric literal in Value
        LessLiteral = 75, // Compares the top operand as less than the inline numeric literal in Value
        LessEqLiteral = 76, // Compares the top operand as less than or equal to the inline numeric literal in Value
        StoreLclPop = 77, // Stores the top/selected value into a local and removes the source slot

        // Meta
        Invalid = 58, // Crashes the executor with an unrecoverable NotImplementedException. This MUST remain the final entry in the enum declaration
    }
}
