namespace WallstopStudios.NovaSharp.Interpreter.Infrastructure
{
    using System;
    using System.Diagnostics.CodeAnalysis;

    /// <summary>
    /// Production time provider that forwards to <see cref="DateTimeOffset.UtcNow"/>.
    /// </summary>
    [SuppressMessage(
        "ApiDesign",
        "RS0030:Do not use banned APIs",
        Justification = "This is the production adapter that exposes wall-clock time through ITimeProvider."
    )]
    internal sealed class SystemTimeProvider : ITimeProvider
    {
        /// <summary>
        /// Singleton instance for production use.
        /// </summary>
        public static readonly SystemTimeProvider Instance = new();

        private SystemTimeProvider() { }

        /// <inheritdoc />
        public DateTimeOffset GetUtcNow()
        {
            return DateTimeOffset.UtcNow;
        }
    }
}
