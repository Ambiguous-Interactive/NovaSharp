namespace NovaSharp
{
    using System;

    /// <summary>
    /// Represents a host callback exposed through the root Lua facade.
    /// </summary>
    /// <param name="context">The callback execution context.</param>
    /// <param name="args">The Lua arguments supplied by the script.</param>
    /// <returns>The Lua value returned by the callback.</returns>
    /// <remarks>
    /// Throw <see cref="LuaRuntimeException"/> to raise a Lua error that <c>pcall</c> can catch. A
    /// <see cref="LuaException"/> from a nested engine call keeps unwinding with its original Lua error value.
    /// </remarks>
    public delegate LuaValue LuaCallback(LuaContext context, ReadOnlySpan<LuaValue> args);
}
