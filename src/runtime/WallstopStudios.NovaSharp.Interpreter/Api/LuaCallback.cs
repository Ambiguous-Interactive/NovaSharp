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
    /// Throw <see cref="LuaRuntimeException"/> to raise a Lua error that <c>pcall</c> can catch. Any
    /// <see cref="LuaException"/> that escapes the callback raises a Lua error. When a nested call on the
    /// same engine failed at run time, the error keeps that call's Lua error value. A nested
    /// <see cref="LuaSandboxException"/> stays a sandbox violation with the same details.
    /// </remarks>
    public delegate LuaValue LuaCallback(LuaContext context, ReadOnlySpan<LuaValue> args);
}
