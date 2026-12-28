namespace WallstopStudios.NovaSharp.Interpreter.DataTypes
{
    using System.Globalization;
    using System.Runtime.CompilerServices;
    using System.Threading;
    using Cysharp.Text;

    /// <summary>
    /// A base class for many NovaSharp objects.
    /// Holds a ReferenceId property which gets a different value for every object instance, for
    /// debugging and identity-cache purposes. IDs are allocated atomically so concurrent object
    /// construction cannot assign the same identity.
    /// </summary>
    internal class RefIdObject
    {
        private static long RefIdCounter;
        private readonly long _refId = NextReferenceId();

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static long NextReferenceId()
        {
            return Interlocked.Increment(ref RefIdCounter);
        }

        /// <summary>
        /// Gets the reference identifier.
        /// </summary>
        /// <value>
        /// The reference identifier.
        /// </value>
        public long ReferenceId
        {
            get { return _refId; }
        }

        /// <summary>
        /// Formats a string with a type name and a ref-id
        /// </summary>
        /// <param name="typeString">The type name.</param>
        /// <returns></returns>
        public string FormatTypeString(string typeString)
        {
            using Utf16ValueStringBuilder sb = ZString.CreateStringBuilder();
            sb.Append(typeString);
            sb.Append(": 0x");
            sb.Append(_refId.ToString("x", CultureInfo.InvariantCulture));
            return sb.ToString();
        }
    }
}
