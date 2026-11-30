#pragma warning disable IDE0130 // Polyfill must declare the System.Runtime.CompilerServices namespace.
namespace System.Runtime.CompilerServices
{
    /// <summary>
    /// Shim for init-only setters when targeting netstandard2.1.
    /// </summary>
    internal static class IsExternalInit { }
}
#pragma warning restore IDE0130
