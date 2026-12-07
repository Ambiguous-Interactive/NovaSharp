namespace WallstopStudios.NovaSharp.Interpreter.CoreLib.IO
{
    using System;
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Interop;

    /// <summary>
    /// Describes the <c>io</c> library's file handles without reflection: the file methods, Lua's
    /// indexing rules for them, and scope-exit closing.
    /// </summary>
    /// <remarks>
    /// As in reference Lua, the methods are functions shared by every handle of a script. Each
    /// takes its file from argument 1, so <c>f.write(g, s)</c> writes to <c>g</c>, and a value
    /// that is not a file raises <c>bad argument #1 to 'write' (FILE* expected, got ...)</c>.
    /// </remarks>
    internal sealed class FileUserDataDescriptor : IUserDataDescriptorTryAccess
    {
        /// <summary>
        /// The descriptor of every file handle.
        /// </summary>
        internal static readonly FileUserDataDescriptor Instance = new();

        private const int CloseMethod = 0;
        private const int FlushMethod = 1;
        private const int LinesMethod = 2;
        private const int ReadMethod = 3;
        private const int SeekMethod = 4;
        private const int SetBufferMethod = 5;
        private const int WriteMethod = 6;
        private const int MethodCount = 7;

        private static readonly string[] MethodNames =
        {
            "close",
            "flush",
            "lines",
            "read",
            "seek",
            "setvbuf",
            "write",
        };

        private static readonly ScriptFunctionCallbackView[] MethodCallbacks =
        {
            Close,
            Flush,
            Lines,
            Read,
            Seek,
            SetBuffer,
            Write,
        };

        private static readonly LuaValue CloseOnExitCallback = LuaValue.NewCallback(
            CallbackFunction.FromArgumentView(CloseOnExit, Metamethods.Close)
        );

        private FileUserDataDescriptor() { }

        /// <inheritdoc />
        public string Name => "file";

        /// <inheritdoc />
        public Type Type => typeof(FileUserDataBase);

        /// <summary>
        /// Creates the Lua value of <paramref name="file"/>, owned by <paramref name="script"/>.
        /// </summary>
        internal static LuaValue CreateValue(Script script, FileUserDataBase file)
        {
            return UserData.Create(script, file, Instance);
        }

        /// <inheritdoc />
        public bool TryIndex(
            Script script,
            object obj,
            LuaValue index,
            bool isDirectIndexing,
            out LuaValue value
        )
        {
            // Reference Lua serves file reads from the shared method table, so any other key
            // reads nil.
            LuaValue key = index.ToScalar();
            int method = key.Type == DataType.String ? GetMethodId(key.String) : -1;
            value = method < 0 ? LuaValue.Nil : GetMethod(script, method);
            return true;
        }

        /// <inheritdoc />
        public bool SetIndex(
            Script script,
            object obj,
            LuaValue index,
            LuaValue value,
            bool isDirectIndexing
        )
        {
            // The file metatable has no __newindex, so every write fails like indexing any
            // other value; Lua 5.3 and later name the value by its metatable's __name.
            bool useName =
                script != null
                && LuaVersionDefaults.Resolve(script.CompatibilityVersion)
                    >= LuaCompatibilityVersion.Lua53;
            throw new ScriptRuntimeException(
                "attempt to index a {0} value",
                useName ? "FILE*" : "userdata"
            );
        }

        /// <inheritdoc />
        public string AsString(object obj)
        {
            return obj != null ? obj.ToString() : null;
        }

        /// <inheritdoc />
        public bool TryMetaIndex(Script script, object obj, string metaname, out LuaValue value)
        {
            if (metaname == Metamethods.Close && obj is FileUserDataBase)
            {
                value = CloseOnExitCallback;
                return true;
            }

            value = LuaValue.Nil;
            return false;
        }

        /// <inheritdoc />
        public bool IsTypeCompatible(Type type, object obj)
        {
            return type != null && type.IsInstanceOfType(obj);
        }

        private static int GetMethodId(string name)
        {
            switch (name)
            {
                case "close":
                    return CloseMethod;
                case "flush":
                    return FlushMethod;
                case "lines":
                    return LinesMethod;
                case "read":
                    return ReadMethod;
                case "seek":
                    return SeekMethod;
                case "setvbuf":
                    return SetBufferMethod;
                case "write":
                    return WriteMethod;
                default:
                    return -1;
            }
        }

        private static LuaValue GetMethod(Script script, int method)
        {
            LuaValue[] methods = script.FileMethods;
            if (methods == null)
            {
                methods = CreateMethods(script);
                script.FileMethods = methods;
            }

            return methods[method];
        }

        private static LuaValue[] CreateMethods(Script script)
        {
            LuaValue[] methods = new LuaValue[MethodCount];
            for (int i = 0; i < MethodCount; i++)
            {
                methods[i] = LuaValue.NewCallback(
                    CallbackFunction.FromArgumentView(script, MethodCallbacks[i], MethodNames[i])
                );
            }

            return methods;
        }

        /// <summary>
        /// Reads a file method's receiver, argument 1, as reference Lua's <c>tofile</c> does.
        /// </summary>
        private static FileUserDataBase GetSelf(CallbackArgumentsView args, string name)
        {
            LuaValue self = args[0];
            if (self.Type == DataType.UserData && self.UserData.Object is FileUserDataBase file)
            {
                return file;
            }

            throw ScriptRuntimeException.BadArgument(
                0,
                name,
                "FILE*",
                self.Type.ToErrorTypeString(),
                false
            );
        }

        private static LuaValue Close(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            return GetSelf(args, "close").Close();
        }

        private static LuaValue CloseOnExit(CallbackArgumentsView args)
        {
            FileUserDataBase file = args[0]
                .CheckUserDataType<FileUserDataBase>(Metamethods.Close, 0);
            if (file.IsOpen())
            {
                file.Close();
            }

            return LuaValue.Void;
        }

        private static LuaValue Flush(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            return LuaValue.NewBoolean(GetSelf(args, "flush").Flush());
        }

        private static LuaValue Lines(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            return FileLineIterator.Create(
                executionContext.Script,
                GetSelf(args, "lines"),
                args,
                1,
                closeAtEnd: false
            );
        }

        private static LuaValue Read(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            return GetSelf(args, "read").Read(executionContext, args, 1);
        }

        private static LuaValue Seek(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            FileUserDataBase file = GetSelf(args, "seek");
            int whenceIndex = FileUserDataBase.GetArgumentIndex(args, 1, 1);
            LuaValue whenceValue = args[1];
            string whence = whenceValue.IsNil
                ? "cur"
                : CallbackArguments
                    .CheckTypeWithOwner(
                        whenceValue,
                        "seek",
                        DataType.String,
                        whenceIndex,
                        TypeValidationOptions.AutoConvert,
                        executionContext.Script
                    )
                    .String;
            if (whence != "set" && whence != "cur" && whence != "end")
            {
                throw ScriptRuntimeException.BadArgument(
                    whenceIndex,
                    "seek",
                    "invalid option '" + whence + "'"
                );
            }

            LuaValue offsetValue = args[2];
            long offset = offsetValue.IsNil
                ? 0L
                : (long)
                    offsetValue
                        .CheckType(
                            "seek",
                            DataType.Number,
                            FileUserDataBase.GetArgumentIndex(args, 1, 2),
                            TypeValidationOptions.AutoConvert
                        )
                        .Number;
            return LuaValue.NewNumber(file.Seek(whence, offset));
        }

        private static LuaValue SetBuffer(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            FileUserDataBase file = GetSelf(args, "setvbuf");
            int modeIndex = FileUserDataBase.GetArgumentIndex(args, 1, 1);
            string mode = CallbackArguments
                .CheckTypeWithOwner(
                    args[1],
                    "setvbuf",
                    DataType.String,
                    modeIndex,
                    TypeValidationOptions.AutoConvert,
                    executionContext.Script
                )
                .String;
            if (mode != "no" && mode != "full" && mode != "line")
            {
                throw ScriptRuntimeException.BadArgument(
                    modeIndex,
                    "setvbuf",
                    "invalid option '" + mode + "'"
                );
            }

            return LuaValue.NewBoolean(file.Setvbuf(mode));
        }

        private static LuaValue Write(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            return GetSelf(args, "write").Write(executionContext, args, 1, args[0]);
        }
    }
}
