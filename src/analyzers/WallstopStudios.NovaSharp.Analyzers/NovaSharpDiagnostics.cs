namespace WallstopStudios.NovaSharp.Analyzers
{
    using System;
    using Microsoft.CodeAnalysis;

    /// <summary>
    /// Diagnostics reported by NovaSharp's repository analyzers.
    /// </summary>
    internal static class NovaSharpDiagnostics
    {
        internal const string HotPathAllocationId = "NS1001";

        internal static readonly DiagnosticDescriptor HotPathAllocation = new DiagnosticDescriptor(
            HotPathAllocationId,
            "Avoid allocations in Lua VM and callback hot paths",
            "{0} in a Lua VM or callback hot path allocates on the managed heap",
            "NovaSharp.Performance",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "VM opcode, callback, and call-frame paths must not allocate argument buffers, LuaValue collections, or ScriptExecutionContext instances. Use stack windows, pooled buffers, or remove the allocation; suppress only with a scanned justification.",
            helpLinkUri: "https://github.com/Ambiguous-Interactive/NovaSharp/blob/main/docs/quality/analyzer-policy.md#ns1001-hot-path-allocations"
        );
    }
}
