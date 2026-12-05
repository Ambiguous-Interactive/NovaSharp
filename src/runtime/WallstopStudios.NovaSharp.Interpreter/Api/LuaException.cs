namespace NovaSharp
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Debugging;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Sandboxing;
#if !(PCL || ((!UNITY_EDITOR) && (ENABLE_DOTNET)) || NETFX_CORE)
    using System.Runtime.Serialization;
#endif

#if !(PCL || ((!UNITY_EDITOR) && (ENABLE_DOTNET)) || NETFX_CORE)
    [Serializable]
#endif
    /// <summary>
    /// Base exception for errors raised while compiling or executing Lua through the facade API.
    /// </summary>
    public class LuaException : Exception
    {
#if !(PCL || ((!UNITY_EDITOR) && (ENABLE_DOTNET)) || NETFX_CORE)
        [NonSerialized]
#endif
        private Script _translatedBy;

        /// <summary>
        /// Initializes a new <see cref="LuaException"/> without a message.
        /// </summary>
        public LuaException()
            : this(null, null, null) { }

        /// <summary>
        /// Initializes a new <see cref="LuaException"/> with a message.
        /// </summary>
        public LuaException(string message)
            : this(message, null, null) { }

        /// <summary>
        /// Initializes a new <see cref="LuaException"/> with a message and inner exception.
        /// </summary>
        public LuaException(string message, Exception innerException)
            : this(message, innerException, null) { }

        internal LuaException(InterpreterException innerException)
            : this(CreateMessage(innerException), innerException, innerException) { }

        internal LuaException(string message, Exception innerException, InterpreterException source)
            : base(message, innerException)
        {
            TranslatedFrom = source;
            DecoratedMessage = source?.DecoratedMessage ?? message ?? string.Empty;
            InstructionPointer = source?.InstructionPtr ?? -1;
            CallStack = CopyCallStack(source?.CallStack);
        }

#if !(PCL || ((!UNITY_EDITOR) && (ENABLE_DOTNET)) || NETFX_CORE)
        /// <summary>
        /// Initializes a new instance from serialized data.
        /// </summary>
        protected LuaException(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            DecoratedMessage = string.Empty;
            InstructionPointer = -1;
            CallStack = Array.AsReadOnly(Array.Empty<string>());
        }
#endif

        /// <summary>
        /// Gets the interpreter-decorated message, including chunk/source context when available.
        /// </summary>
        public string DecoratedMessage { get; }

        /// <summary>
        /// Gets the interpreter exception this facade exception translates, or <c>null</c> when
        /// a host created it.
        /// </summary>
        internal InterpreterException TranslatedFrom { get; }

        /// <summary>
        /// Gets the script of the engine that translated this exception at its host boundary, or
        /// <c>null</c> when a host created it or no engine owns it.
        /// </summary>
        internal Script TranslatedBy => _translatedBy;

        /// <summary>
        /// Gets the VM instruction pointer recorded for the failure, or -1 when unavailable.
        /// </summary>
        public int InstructionPointer { get; }

        /// <summary>
        /// Gets a text snapshot of the Lua call stack captured during failure handling.
        /// </summary>
        public IReadOnlyList<string> CallStack { get; }

        /// <summary>
        /// Converts internal interpreter exception types to the root facade exception hierarchy.
        /// </summary>
        internal static LuaException Wrap(InterpreterException exception, Script translatedBy)
        {
            LuaException wrapped;
            if (exception is SandboxViolationException sandboxViolationException)
            {
                wrapped = new LuaSandboxException(sandboxViolationException);
            }
            else if (exception is SyntaxErrorException syntaxErrorException)
            {
                wrapped = new LuaSyntaxException(syntaxErrorException);
            }
            else if (exception is ScriptRuntimeException scriptRuntimeException)
            {
                wrapped = new LuaRuntimeException(scriptRuntimeException);
            }
            else if (exception != null)
            {
                wrapped = new LuaException(exception);
            }
            else
            {
                throw new ArgumentNullException(nameof(exception));
            }

            wrapped._translatedBy = translatedBy;
            return wrapped;
        }

        private static string CreateMessage(InterpreterException exception)
        {
            if (exception == null)
            {
                return string.Empty;
            }

            return string.IsNullOrEmpty(exception.DecoratedMessage)
                ? exception.Message
                : exception.DecoratedMessage;
        }

        private static ReadOnlyCollection<string> CopyCallStack(IList<WatchItem> callStack)
        {
            if (callStack == null || callStack.Count == 0)
            {
                return Array.AsReadOnly(Array.Empty<string>());
            }

            string[] snapshot = new string[callStack.Count];
            for (int i = 0; i < callStack.Count; i++)
            {
                snapshot[i] = callStack[i]?.ToString() ?? string.Empty;
            }

            return new ReadOnlyCollection<string>(snapshot);
        }
    }
}
