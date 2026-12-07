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
    using WallstopStudios.NovaSharp.Interpreter.Utilities;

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
            // reads nil. Lua 5.1-5.3 also expose the metatable's own fields through __index;
            // NovaSharp has no file metatable yet (#212).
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
        /// Reads a file method's receiver, argument 1, as reference Lua's <c>tofile</c> does: a
        /// closed file fails before any other argument is checked, and a method call on another
        /// value reports a bad self, as <c>luaL_argerror</c> does.
        /// </summary>
        private static FileUserDataBase GetSelf(CallbackArgumentsView args, string name)
        {
            LuaValue self = args[0];
            if (
                args.IsMethodCall
                && !(self.Type == DataType.UserData && self.UserData.Object is FileUserDataBase)
            )
            {
                throw new ScriptRuntimeException(
                    "calling '{0}' on bad self (FILE* expected, got {1})",
                    name,
                    self.Type.ToErrorTypeString()
                );
            }

            return CheckFile(self, name);
        }

        /// <summary>
        /// Reads an open file from argument 1, as reference Lua's <c>tofile</c> does.
        /// </summary>
        /// <param name="value">The argument.</param>
        /// <param name="functionName">The function name a bad argument reports.</param>
        /// <returns>The file.</returns>
        /// <exception cref="ScriptRuntimeException">
        /// The value is a closed file, or not a file.
        /// </exception>
        internal static FileUserDataBase CheckFile(LuaValue value, string functionName)
        {
            if (value.Type == DataType.UserData && value.UserData.Object is FileUserDataBase file)
            {
                if (!file.IsOpen())
                {
                    throw new ScriptRuntimeException("attempt to use a closed file");
                }

                return file;
            }

            throw ScriptRuntimeException.BadArgument(
                0,
                functionName,
                "FILE*",
                value.Type.ToErrorTypeString(),
                false
            );
        }

        private static LuaValue Close(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            // Lua 5.1 and 5.2 use io.close as the close method. With no argument, 5.2 closes the
            // default output and 5.1 reports a nil receiver.
            if (args.Count == 0)
            {
                LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                    executionContext.Script.CompatibilityVersion
                );
                if (version == LuaCompatibilityVersion.Lua52)
                {
                    return IoModule.CloseDefaultOutput(executionContext);
                }

                if (version == LuaCompatibilityVersion.Lua51)
                {
                    throw ScriptRuntimeException.BadArgument(0, "close", "FILE*", "nil", false);
                }
            }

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

            long offset = GetOptionalInteger(
                executionContext,
                args,
                2,
                "seek",
                "not an integer in proper range"
            );
            return LuaValue.NewNumber(file.Seek(whence, offset));
        }

        /// <summary>
        /// Reads an optional integer argument as the version's <c>f_seek</c> and
        /// <c>f_setvbuf</c> do: Lua 5.1 truncates a float, 5.2 rejects one with
        /// <paramref name="legacyMessage"/>, and 5.3 and later require an integer
        /// representation. A string converts with the version's numeral grammar, as
        /// <c>lua_tonumber</c> does, so <c>"0x10"</c> is 16.
        /// </summary>
        private static long GetOptionalInteger(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args,
            int index,
            string name,
            string legacyMessage
        )
        {
            LuaValue value = args[index];
            if (value.IsNil)
            {
                return 0L;
            }

            int argumentIndex = FileUserDataBase.GetArgumentIndex(args, 1, index);
            LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                executionContext.Script.CompatibilityVersion
            );
            LuaNumber? converted = value.CastToLuaNumber(version);
            LuaValue number = converted.HasValue
                ? LuaValue.NewNumber(converted.Value)
                : value.CheckType(
                    name,
                    DataType.Number,
                    argumentIndex,
                    TypeValidationOptions.AutoConvert
                );
            if (version >= LuaCompatibilityVersion.Lua53)
            {
                return LuaNumberHelpers.ToLongWithValidation(
                    version,
                    number,
                    name,
                    argumentIndex + 1
                );
            }

            double raw = number.Number;
            double truncated = Math.Truncate(raw);
            bool representable = truncated >= long.MinValue && truncated < 9.2233720368547758E18;
            if (version == LuaCompatibilityVersion.Lua52 && legacyMessage != null)
            {
                if (truncated != raw || !representable)
                {
                    throw ScriptRuntimeException.BadArgument(argumentIndex, name, legacyMessage);
                }
            }

            return representable ? (long)truncated : long.MinValue;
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

            // The size is checked like reference Lua's, but buffering ignores it.
            GetOptionalInteger(executionContext, args, 2, "setvbuf", null);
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
