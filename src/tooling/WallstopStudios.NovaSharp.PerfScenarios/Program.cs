namespace WallstopStudios.NovaSharp.PerfScenarios
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Reflection;
    using System.Reflection.Emit;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;
    using System.Security.Cryptography;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;

    /// <summary>
    /// Deterministic hot-path scenario runner used by the callgrind instruction-count
    /// harness and saved-binary A/B workflows.
    /// </summary>
    internal static partial class Program
    {
        private const int ExecIncrInnerIterations = 256;
        private const int TableEntries = 64;
        private const int InteropLoopCount = 8;
        private const int DefaultExecIncrIterations = 64;
        private const int DefaultOneResultCallIterations = 4096;
        private const int DefaultCoroutineResumeIterations = 4096;
        private const int DefaultTableGetSetIterations = 256;
        private const int DefaultTableIntFillIterations = 4;
        private const int DefaultEightQueensIterations = 1;
        private const int DefaultTowerOfHanoiIterations = 1;
        private const int DefaultNBodyIterations = 1;
        private const int DefaultSpectralNormIterations = 1;
        private const int DefaultFibonacciRecursiveIterations = 1;
        private const int DefaultTableChurnIterations = 4;
        private const int DefaultClrInteropIterations = 1024;
        private const int TableChurnEntries = 128;
        private const int TableChurnCycles = 128;
        private const long ExpectedTableChurnResult = 11888;
        private const int FibonacciInput = 22;
        private const long ExpectedFibonacciResult = 17711;
        private const int TableIntFillEntries = 512;
        private const int TableIntFillPasses = 12;
        private const long ExpectedTableIntFillResult = 4727808;
        private const int TowerOfHanoiDisks = 4;
        private const int TowerOfHanoiRounds = 1000;
        private const long ExpectedTowerOfHanoiResult = 16000;

        private const uint ScenarioStringHashSeed = 0x6D2B79F5u;
        private const int ResultSchemaVersion = 2;

        // Bump when scenario driver logic changes; it is part of workloadHash.
        private const int WorkloadRevision = 2;

        private static bool WarmupScenarios;
        private static string CanaryMode;
        private static string PrecomputedWorkloadHash;

        private static long CanarySink;
        private static byte[] CanaryBuffer;

        private static Dictionary<ushort, OpCode> OpCodesByValue;

        private static readonly string[] ScenarioNames =
        {
            "ExecIncr",
            "OneResultCall",
            "CoroutineResume",
            "TableGetSet",
            "TableIntFillIter",
            "EightQueens",
            "TowerOfHanoi",
            "NBody",
            "SpectralNorm",
            "FibonacciRecursive",
            "TableChurn",
            "ClrInterop",
        };

        /// <summary>
        /// Runs one deterministic scenario and writes its result JSON.
        /// </summary>
        public static int Main(string[] args)
        {
            TableStorage.UseDeterministicStringHashSeedForPerfScenarios(ScenarioStringHashSeed);
            try
            {
                return Run(args);
            }
            catch (ArgumentException exception)
            {
                Console.Error.WriteLine(exception.Message);
                return 2;
            }
            catch (IOException exception)
            {
                Console.Error.WriteLine(exception.Message);
                return 1;
            }
            catch (LuaException exception)
            {
                Console.Error.WriteLine(exception.Message);
                return 1;
            }
            catch (InvalidOperationException exception)
            {
                Console.Error.WriteLine(exception.Message);
                return 1;
            }
        }

        private static int Run(string[] args)
        {
            string scenario = null;
            int iterations = 0;
            string outputPath = null;
            string canary = null;
            bool canarySpecified = false;
            bool printWorkloadHash = false;
            string precomputedWorkloadHash = null;

            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                if (string.Equals(arg, "--list", StringComparison.Ordinal))
                {
                    foreach (string name in ScenarioNames)
                    {
                        Console.WriteLine(name);
                    }

                    return 0;
                }

                if (string.Equals(arg, "--warmup", StringComparison.Ordinal))
                {
                    WarmupScenarios = true;
                    continue;
                }

                if (TryReadOption(args, ref i, "--scenario", out string scenarioValue))
                {
                    scenario = scenarioValue;
                    continue;
                }

                if (TryReadOption(args, ref i, "--iterations", out string iterationValue))
                {
                    if (
                        !int.TryParse(
                            iterationValue,
                            NumberStyles.None,
                            CultureInfo.InvariantCulture,
                            out iterations
                        )
                        || iterations <= 0
                    )
                    {
                        throw new ArgumentException("--iterations must be a positive integer.");
                    }

                    continue;
                }

                if (TryReadOption(args, ref i, "--out", out string outputValue))
                {
                    outputPath = outputValue;
                    continue;
                }

                if (TryReadOption(args, ref i, "--canary", out string canaryValue))
                {
                    canary = canaryValue;
                    canarySpecified = true;
                    continue;
                }

                if (string.Equals(arg, "--print-workload-hash", StringComparison.Ordinal))
                {
                    printWorkloadHash = true;
                    continue;
                }

                if (
                    TryReadOption(
                        args,
                        ref i,
                        "--workload-hash",
                        out string precomputedWorkloadHashValue
                    )
                )
                {
                    precomputedWorkloadHash = precomputedWorkloadHashValue;
                    continue;
                }

                throw new ArgumentException($"Unknown argument '{arg}'.");
            }

            if (string.IsNullOrWhiteSpace(scenario))
            {
                throw new ArgumentException(
                    "Usage: WallstopStudios.NovaSharp.PerfScenarios --scenario <ExecIncr|OneResultCall|CoroutineResume|TableGetSet|TableIntFillIter|EightQueens|TowerOfHanoi|NBody|SpectralNorm|FibonacciRecursive|TableChurn|ClrInterop> [--iterations N] [--out PATH] [--warmup] [--canary instructions|allocations|time] [--print-workload-hash] [--workload-hash HEX]"
                );
            }

            if (iterations == 0)
            {
                iterations = DefaultIterations(scenario);
            }

            if (!string.IsNullOrEmpty(precomputedWorkloadHash))
            {
                if (!IsWorkloadHash(precomputedWorkloadHash))
                {
                    throw new ArgumentException(
                        "--workload-hash must be a 64-character hexadecimal SHA-256 digest."
                    );
                }

                PrecomputedWorkloadHash = precomputedWorkloadHash;
            }

            if (printWorkloadHash)
            {
                Console.WriteLine(ComputeWorkloadHash(scenario, iterations));
                return 0;
            }

            if (canarySpecified)
            {
                if (string.IsNullOrWhiteSpace(canary))
                {
                    throw new ArgumentException(
                        "--canary requires at least one of: instructions, allocations, time."
                    );
                }

                foreach (string mode in canary.Split(','))
                {
                    if (
                        !string.Equals(mode, "instructions", StringComparison.Ordinal)
                        && !string.Equals(mode, "allocations", StringComparison.Ordinal)
                        && !string.Equals(mode, "time", StringComparison.Ordinal)
                    )
                    {
                        throw new ArgumentException(
                            $"--canary supports instructions, allocations, and time; got '{mode}'."
                        );
                    }
                }
            }

            CanaryMode = canary;
            ScenarioResult result = RunScenario(scenario, iterations);
            ApplyCanary(result);
            string json = JsonSerializer.Serialize(
                result,
                ScenarioJsonContext.Default.ScenarioResult
            );
            if (string.IsNullOrWhiteSpace(outputPath))
            {
                Console.WriteLine(json);
            }
            else
            {
                string directory = Path.GetDirectoryName(Path.GetFullPath(outputPath));
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(outputPath, json + "\n");
            }

            return 0;
        }

        private static bool TryReadOption(
            string[] args,
            ref int index,
            string name,
            out string value
        )
        {
            string arg = args[index];
            if (string.Equals(arg, name, StringComparison.Ordinal))
            {
                if (index + 1 >= args.Length)
                {
                    throw new ArgumentException(name + " requires a value.");
                }

                value = args[++index];
                return true;
            }

            string prefix = name + "=";
            if (arg.StartsWith(prefix, StringComparison.Ordinal))
            {
                value = arg.Substring(prefix.Length);
                return true;
            }

            value = null;
            return false;
        }

        private static bool IsWorkloadHash(string value)
        {
            if (value.Length != 64)
            {
                return false;
            }

            foreach (char character in value)
            {
                if (
                    !(character >= '0' && character <= '9')
                    && !(character >= 'a' && character <= 'f')
                    && !(character >= 'A' && character <= 'F')
                )
                {
                    return false;
                }
            }

            return true;
        }

        private static int DefaultIterations(string scenario)
        {
            return scenario switch
            {
                "ExecIncr" => DefaultExecIncrIterations,
                "OneResultCall" => DefaultOneResultCallIterations,
                "CoroutineResume" => DefaultCoroutineResumeIterations,
                "TableGetSet" => DefaultTableGetSetIterations,
                "TableIntFillIter" => DefaultTableIntFillIterations,
                "EightQueens" => DefaultEightQueensIterations,
                "TowerOfHanoi" => DefaultTowerOfHanoiIterations,
                "NBody" => DefaultNBodyIterations,
                "SpectralNorm" => DefaultSpectralNormIterations,
                "FibonacciRecursive" => DefaultFibonacciRecursiveIterations,
                "TableChurn" => DefaultTableChurnIterations,
                "ClrInterop" => DefaultClrInteropIterations,
                _ => throw new ArgumentException($"Unknown scenario '{scenario}'."),
            };
        }

        private static ScenarioResult RunScenario(string scenario, int iterations)
        {
            // Kept as a dispatch switch so every scenario stays independently discoverable.
            return scenario switch
            {
                "ExecIncr" => RunExecIncr(iterations),
                "OneResultCall" => RunOneResultCall(iterations),
                "CoroutineResume" => RunCoroutineResume(iterations),
                "TableGetSet" => RunTableGetSet(iterations),
                "TableIntFillIter" => RunTableIntFillIter(iterations),
                "EightQueens" => RunEightQueens(iterations),
                "TowerOfHanoi" => RunTowerOfHanoi(iterations),
                "NBody" => RunNBody(iterations),
                "SpectralNorm" => RunSpectralNorm(iterations),
                "FibonacciRecursive" => RunFibonacciRecursive(iterations),
                "TableChurn" => RunTableChurn(iterations),
                "ClrInterop" => RunClrInterop(iterations),
                _ => throw new ArgumentException($"Unknown scenario '{scenario}'."),
            };
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void MaybeAddAllocationCanary(int iterations)
        {
            if (
                string.IsNullOrEmpty(CanaryMode)
                || !CanaryMode.Contains("allocations", StringComparison.Ordinal)
            )
            {
                return;
            }

            for (int i = 0; i < iterations; i++)
            {
                CanaryBuffer = new byte[1024];
                CanarySink += CanaryBuffer[0] + 1;
            }

            GC.KeepAlive(CanaryBuffer);
        }

        private static void ApplyCanary(ScenarioResult result)
        {
            if (string.IsNullOrEmpty(CanaryMode))
            {
                return;
            }

            if (CanaryMode.Contains("instructions", StringComparison.Ordinal))
            {
                CanarySink += CanaryInstructions(200_000);
            }

            if (CanaryMode.Contains("time", StringComparison.Ordinal))
            {
                Stopwatch canary = Stopwatch.StartNew();
                while (canary.ElapsedMilliseconds < 250)
                {
                    CanarySink += 1;
                }

                result.ElapsedMilliseconds += canary.Elapsed.TotalMilliseconds;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static long CanaryInstructions(long rounds)
        {
            long value = 1;
            for (long i = 0; i < rounds; i++)
            {
                value = (value * 31 + i) ^ (value >> 7);
            }

            return value;
        }

        private static Dictionary<ushort, OpCode> BuildOpCodeMap()
        {
            Dictionary<ushort, OpCode> map = new();
            foreach (
                FieldInfo field in typeof(OpCodes).GetFields(
                    BindingFlags.Public | BindingFlags.Static
                )
            )
            {
                if (field.FieldType == typeof(OpCode) && field.GetValue(null) is OpCode code)
                {
                    map[(ushort)code.Value] = code;
                }
            }

            return map;
        }

        private static Dictionary<ushort, OpCode> GetOpCodeMap()
        {
            Dictionary<ushort, OpCode> map = OpCodesByValue;
            if (map == null)
            {
                map = BuildOpCodeMap();
                OpCodesByValue = map;
            }

            return map;
        }

        private static bool IsMetaDriverMethod(MethodInfo method)
        {
            if (method.DeclaringType != typeof(Program))
            {
                return false;
            }

            string name = method.Name;
            return name == nameof(ComputeWorkloadHash)
                || name == nameof(DriverIlHash)
                || name == nameof(MaybeAddAllocationCanary)
                || name == nameof(ApplyCanary);
        }

        private static int AppendNormalizedOrdinalIfPaired(
            string name,
            int index,
            StringBuilder builder
        )
        {
            int digitsEnd = index;
            while (digitsEnd < name.Length && char.IsDigit(name[digitsEnd]))
            {
                digitsEnd++;
            }

            if (
                digitsEnd > index
                && digitsEnd + 1 < name.Length
                && name[digitsEnd] == '_'
                && char.IsDigit(name[digitsEnd + 1])
            )
            {
                builder.Append('#');
                return digitsEnd;
            }

            return index;
        }

        private static string NormalizeGeneratedName(string name)
        {
            if (
                string.IsNullOrEmpty(name)
                || (
                    name.IndexOf('<', StringComparison.Ordinal) < 0
                    && name.IndexOf('>', StringComparison.Ordinal) < 0
                )
            )
            {
                return name;
            }

            StringBuilder builder = new(name.Length);
            int index = 0;
            while (index < name.Length)
            {
                if (
                    index + "DisplayClass".Length <= name.Length
                    && string.CompareOrdinal(name, index, "DisplayClass", 0, "DisplayClass".Length)
                        == 0
                )
                {
                    builder.Append("DisplayClass");
                    index += "DisplayClass".Length;
                    index = AppendNormalizedOrdinalIfPaired(name, index, builder);
                    continue;
                }

                if (index + 1 < name.Length && name[index] == '_' && name[index + 1] == '_')
                {
                    builder.Append("__");
                    index += 2;
                    index = AppendNormalizedOrdinalIfPaired(name, index, builder);
                    continue;
                }

                if (name[index] == '|')
                {
                    builder.Append('|');
                    index++;
                    index = AppendNormalizedOrdinalIfPaired(name, index, builder);
                    continue;
                }

                if (
                    index > 0
                    && name[index - 1] == '>'
                    && index + 2 < name.Length
                    && name[index] == 'd'
                    && name[index + 1] == '_'
                    && name[index + 2] == '_'
                )
                {
                    builder.Append("d__");
                    index += 3;
                    int digitsStart = index;
                    while (index < name.Length && char.IsDigit(name[index]))
                    {
                        index++;
                    }

                    if (index > digitsStart)
                    {
                        builder.Append('#');
                    }
                    else
                    {
                        builder.Append(name, digitsStart, index - digitsStart);
                    }

                    continue;
                }

                builder.Append(name[index]);
                index++;
            }

            return builder.ToString();
        }

        private static string FormatTypeName(Type type)
        {
            if (type == null)
            {
                return string.Empty;
            }

            string fullName = type.FullName;
            string typeName = NormalizeGeneratedName(fullName != null ? fullName : type.Name);
            if (type.IsGenericType)
            {
                StringBuilder builder = new(typeName);
                builder.Append('<');
                Type[] typeArguments = type.GetGenericArguments();
                for (int i = 0; i < typeArguments.Length; i++)
                {
                    if (i > 0)
                    {
                        builder.Append(',');
                    }

                    builder.Append(FormatTypeName(typeArguments[i]));
                }

                builder.Append('>');
                typeName = builder.ToString();
            }

            return typeName;
        }

        private static string ResolveTokenName(
            MethodBase context,
            int token,
            Queue<MethodBase> pending
        )
        {
            Module module = context.Module;
            try
            {
                Type[] declaringTypeArguments =
                    context.DeclaringType != null
                        ? context.DeclaringType.GetGenericArguments()
                        : Type.EmptyTypes;
                MemberInfo member = module.ResolveMember(
                    token,
                    declaringTypeArguments,
                    context.IsGenericMethod ? context.GetGenericArguments() : Type.EmptyTypes
                );
                if (member is MethodBase called && called.Module == module)
                {
                    pending.Enqueue(called);
                }

                if (member is FieldInfo referencedField && referencedField.Module == module)
                {
                    ConstructorInfo initializer =
                        referencedField.DeclaringType != null
                            ? referencedField.DeclaringType.TypeInitializer
                            : null;
                    if (
                        initializer != null
                        && initializer.Module == module
                        && StaticInitializerAssignsField(initializer, referencedField)
                    )
                    {
                        pending.Enqueue(initializer);
                    }
                }

                if (member is Type resolvedType)
                {
                    return FormatTypeName(resolvedType);
                }

                string declaringType =
                    member.DeclaringType != null
                        ? FormatTypeName(member.DeclaringType)
                        : string.Empty;
                string name = declaringType + "." + NormalizeGeneratedName(member.Name);
                if (member is FieldInfo field)
                {
                    name += ":" + FormatTypeName(field.FieldType);
                }
                else if (member is MethodBase calledMethod)
                {
                    name += "(";
                    ParameterInfo[] parameters = calledMethod.GetParameters();
                    for (int i = 0; i < parameters.Length; i++)
                    {
                        if (i > 0)
                        {
                            name += ",";
                        }

                        name += FormatTypeName(parameters[i].ParameterType);
                    }

                    name += ")";
                    if (calledMethod.IsGenericMethod)
                    {
                        name += "<";
                        Type[] genericArguments = calledMethod.GetGenericArguments();
                        for (int i = 0; i < genericArguments.Length; i++)
                        {
                            if (i > 0)
                            {
                                name += ",";
                            }

                            name += FormatTypeName(genericArguments[i]);
                        }

                        name += ">";
                    }

                    if (calledMethod is MethodInfo calledInfo)
                    {
                        name += ":" + FormatTypeName(calledInfo.ReturnType);
                    }
                }

                return name;
            }
            catch (ArgumentException)
            {
                return "token:" + token.ToString("X8", CultureInfo.InvariantCulture);
            }
        }

        private static int OperandSize(byte[] il, int index, OperandType operandType)
        {
            switch (operandType)
            {
                case OperandType.InlineNone:
                    return 0;
                case OperandType.ShortInlineBrTarget:
                case OperandType.ShortInlineI:
                case OperandType.ShortInlineVar:
                    return 1;
                case OperandType.InlineVar:
                    return 2;
                case OperandType.InlineBrTarget:
                case OperandType.InlineI:
                case OperandType.InlineField:
                case OperandType.InlineMethod:
                case OperandType.InlineSig:
                case OperandType.InlineString:
                case OperandType.InlineTok:
                case OperandType.InlineType:
                case OperandType.ShortInlineR:
                    return 4;
                case OperandType.InlineI8:
                case OperandType.InlineR:
                    return 8;
                case OperandType.InlineSwitch:
                    int count = BitConverter.ToInt32(il, index);
                    return 4 + (4 * count);
                default:
                    throw new InvalidOperationException(
                        $"Unsupported IL operand type {operandType}."
                    );
            }
        }

        private static bool StaticInitializerAssignsField(
            ConstructorInfo initializer,
            FieldInfo field
        )
        {
            MethodBody body = initializer.GetMethodBody();
            byte[] il = body != null ? body.GetILAsByteArray() : null;
            if (il == null)
            {
                return false;
            }

            Dictionary<ushort, OpCode> opCodes = GetOpCodeMap();
            int index = 0;
            while (index < il.Length)
            {
                ushort value = il[index++];
                if (value == 0xFE && index < il.Length)
                {
                    value = (ushort)(0xFE00 | il[index++]);
                }

                if (!opCodes.TryGetValue(value, out OpCode opCode))
                {
                    return false;
                }

                int size = OperandSize(il, index, opCode.OperandType);
                if (index + size > il.Length)
                {
                    return false;
                }

                if (
                    opCode.OperandType == OperandType.InlineField
                    && (opCode == OpCodes.Stsfld || opCode == OpCodes.Ldsflda)
                )
                {
                    int token = BitConverter.ToInt32(il, index);
                    try
                    {
                        FieldInfo assigned = initializer.Module.ResolveField(token);
                        if (
                            assigned.Module == field.Module
                            && assigned.MetadataToken == field.MetadataToken
                        )
                        {
                            return true;
                        }
                    }
                    catch (ArgumentException)
                    {
                        // Keep scanning; an unresolvable token cannot initialize this field.
                    }
                }

                index += size;
            }

            return false;
        }

        private static void AppendNormalizedIl(
            IncrementalHash hash,
            MethodBase method,
            byte[] il,
            Queue<MethodBase> pending
        )
        {
            Dictionary<ushort, OpCode> opCodes = GetOpCodeMap();
            int index = 0;
            while (index < il.Length)
            {
                int instructionStart = index;
                ushort value = il[index++];
                if (value == 0xFE && index < il.Length)
                {
                    value = (ushort)(0xFE00 | il[index++]);
                }

                if (!opCodes.TryGetValue(value, out OpCode opCode))
                {
                    hash.AppendData(il, instructionStart, il.Length - instructionStart);
                    return;
                }

                hash.AppendData(BitConverter.GetBytes(value));
                int size = OperandSize(il, index, opCode.OperandType);
                if (index + size > il.Length)
                {
                    hash.AppendData(il, instructionStart, il.Length - instructionStart);
                    return;
                }

                if (opCode.OperandType == OperandType.InlineString)
                {
                    int token = BitConverter.ToInt32(il, index);
                    try
                    {
                        string text = method.Module.ResolveString(token);
                        hash.AppendData(Encoding.UTF8.GetBytes(text));
                    }
                    catch (ArgumentException)
                    {
                        hash.AppendData(il, index, size);
                    }
                }
                else if (
                    opCode.OperandType == OperandType.InlineField
                    || opCode.OperandType == OperandType.InlineMethod
                    || opCode.OperandType == OperandType.InlineTok
                    || opCode.OperandType == OperandType.InlineType
                )
                {
                    int token = BitConverter.ToInt32(il, index);
                    hash.AppendData(
                        Encoding.UTF8.GetBytes(ResolveTokenName(method, token, pending))
                    );
                }
                else
                {
                    hash.AppendData(il, index, size);
                }

                index += size;
            }
        }

        private static string DispatchedDriverName(string scenario)
        {
            MethodInfo dispatcher = typeof(Program).GetMethod(
                nameof(RunScenario),
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic
            );
            MethodBody body = dispatcher != null ? dispatcher.GetMethodBody() : null;
            byte[] il = body != null ? body.GetILAsByteArray() : null;
            if (il == null)
            {
                return null;
            }

            Dictionary<ushort, OpCode> opCodes = GetOpCodeMap();
            List<(int Offset, OpCode OpCode, int OperandOffset, int Size)> instructions = new();
            int index = 0;
            while (index < il.Length)
            {
                int offset = index;
                ushort value = il[index++];
                if (value == 0xFE && index < il.Length)
                {
                    value = (ushort)(0xFE00 | il[index++]);
                }

                if (!opCodes.TryGetValue(value, out OpCode opCode))
                {
                    return null;
                }

                int size = OperandSize(il, index, opCode.OperandType);
                if (index + size > il.Length)
                {
                    return null;
                }

                instructions.Add((offset, opCode, index, size));
                index += size;
            }

            Dictionary<int, int> offsetToIndex = new();
            for (
                int instructionIndex = 0;
                instructionIndex < instructions.Count;
                instructionIndex++
            )
            {
                offsetToIndex[instructions[instructionIndex].Offset] = instructionIndex;
            }

            for (
                int instructionIndex = 0;
                instructionIndex < instructions.Count;
                instructionIndex++
            )
            {
                (int Offset, OpCode OpCode, int OperandOffset, int Size) instruction = instructions[
                    instructionIndex
                ];
                if (instruction.OpCode.OperandType != OperandType.InlineString)
                {
                    continue;
                }

                string text;
                try
                {
                    text = dispatcher.Module.ResolveString(
                        BitConverter.ToInt32(il, instruction.OperandOffset)
                    );
                }
                catch (ArgumentException)
                {
                    continue;
                }

                if (!string.Equals(text, scenario, StringComparison.Ordinal))
                {
                    continue;
                }

                for (
                    int branchIndex = instructionIndex + 1;
                    branchIndex < instructions.Count && branchIndex <= instructionIndex + 6;
                    branchIndex++
                )
                {
                    (int Offset, OpCode OpCode, int OperandOffset, int Size) branch = instructions[
                        branchIndex
                    ];
                    if (branch.OpCode != OpCodes.Brtrue && branch.OpCode != OpCodes.Brtrue_S)
                    {
                        continue;
                    }

                    int nextOffset = branch.OperandOffset + branch.Size;
                    int delta =
                        branch.OpCode.OperandType == OperandType.ShortInlineBrTarget
                            ? (sbyte)il[branch.OperandOffset]
                            : BitConverter.ToInt32(il, branch.OperandOffset);
                    int targetOffset = nextOffset + delta;
                    if (!offsetToIndex.TryGetValue(targetOffset, out int targetIndex))
                    {
                        break;
                    }

                    for (
                        int targetInstructionIndex = targetIndex;
                        targetInstructionIndex < instructions.Count
                            && targetInstructionIndex <= targetIndex + 4;
                        targetInstructionIndex++
                    )
                    {
                        (int Offset, OpCode OpCode, int OperandOffset, int Size) target =
                            instructions[targetInstructionIndex];
                        if (
                            target.OpCode.OperandType != OperandType.InlineMethod
                            && target.OpCode.OperandType != OperandType.InlineTok
                        )
                        {
                            continue;
                        }

                        try
                        {
                            MemberInfo member = dispatcher.Module.ResolveMember(
                                BitConverter.ToInt32(il, target.OperandOffset),
                                Type.EmptyTypes,
                                Type.EmptyTypes
                            );
                            if (
                                member is MethodBase called
                                && called.Module == dispatcher.Module
                                && called.DeclaringType == typeof(Program)
                            )
                            {
                                return called.Name;
                            }
                        }
                        catch (ArgumentException)
                        {
                            // Ignore unrelated tokens while locating the dispatched driver.
                        }
                    }

                    break;
                }
            }

            return null;
        }

        private static string DriverIlHash(string scenario)
        {
            string driverName = DispatchedDriverName(scenario);
            if (string.IsNullOrEmpty(driverName))
            {
                throw new InvalidOperationException(
                    $"Unable to resolve the dispatched driver for scenario '{scenario}'."
                );
            }

            MethodInfo root = typeof(Program).GetMethod(
                driverName,
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic
            );
            if (root == null)
            {
                throw new InvalidOperationException(
                    $"Dispatched driver '{driverName}' for scenario '{scenario}' was not found."
                );
            }

            using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            HashSet<MethodBase> visited = new();
            Queue<MethodBase> pending = new();
            pending.Enqueue(root);
            while (pending.Count > 0)
            {
                MethodBase method = pending.Dequeue();
                if (!visited.Add(method))
                {
                    continue;
                }

                if (method is MethodInfo methodInfo && IsMetaDriverMethod(methodInfo))
                {
                    continue;
                }

                string declaringType =
                    method.DeclaringType != null
                        ? FormatTypeName(method.DeclaringType)
                        : string.Empty;
                hash.AppendData(
                    Encoding.UTF8.GetBytes(
                        declaringType + "." + NormalizeGeneratedName(method.Name) + "|"
                    )
                );
                MethodBody body = method.GetMethodBody();
                byte[] il = body != null ? body.GetILAsByteArray() : null;
                if (il == null)
                {
                    continue;
                }

                AppendNormalizedIl(hash, method, il, pending);
                AppendExceptionHandlers(hash, body);
                EnqueueStateMachineBodies(method, pending);
            }

            return Convert.ToHexString(hash.GetHashAndReset());
        }

        private static void EnqueueStateMachineBodies(MethodBase method, Queue<MethodBase> pending)
        {
            foreach (CustomAttributeData attribute in method.GetCustomAttributesData())
            {
                Type attributeType = attribute.AttributeType;
                if (
                    attributeType != typeof(IteratorStateMachineAttribute)
                    && attributeType != typeof(AsyncStateMachineAttribute)
                    && attributeType != typeof(AsyncIteratorStateMachineAttribute)
                )
                {
                    continue;
                }

                if (
                    attribute.ConstructorArguments.Count == 1
                    && attribute.ConstructorArguments[0].Value is Type stateMachineType
                )
                {
                    foreach (
                        MethodInfo candidate in stateMachineType.GetMethods(
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
                        )
                    )
                    {
                        if (candidate.Name == "MoveNext" && candidate.Module == method.Module)
                        {
                            pending.Enqueue(candidate);
                            break;
                        }
                    }
                }
            }
        }

        private static void AppendExceptionHandlers(IncrementalHash hash, MethodBody body)
        {
            foreach (ExceptionHandlingClause clause in body.ExceptionHandlingClauses)
            {
                string catchType =
                    clause.Flags == ExceptionHandlingClauseOptions.Clause
                    && clause.CatchType != null
                        ? FormatTypeName(clause.CatchType)
                        : string.Empty;
                int filterOffset =
                    clause.Flags == ExceptionHandlingClauseOptions.Filter ? clause.FilterOffset : 0;
                string descriptor =
                    "EH:"
                    + ((int)clause.Flags).ToString(CultureInfo.InvariantCulture)
                    + ":"
                    + clause.TryOffset.ToString(CultureInfo.InvariantCulture)
                    + ":"
                    + clause.TryLength.ToString(CultureInfo.InvariantCulture)
                    + ":"
                    + clause.HandlerOffset.ToString(CultureInfo.InvariantCulture)
                    + ":"
                    + clause.HandlerLength.ToString(CultureInfo.InvariantCulture)
                    + ":"
                    + filterOffset.ToString(CultureInfo.InvariantCulture)
                    + ":"
                    + catchType
                    + "\n";
                hash.AppendData(Encoding.UTF8.GetBytes(descriptor));
            }
        }

        private static string ComputeWorkloadHash(string scenario, int iterations)
        {
            string definition = scenario switch
            {
                "ExecIncr" => ExecIncrScript
                    + "\n"
                    + ExecIncrInnerIterations.ToString(CultureInfo.InvariantCulture),
                "OneResultCall" => OneResultInnerScript + "\n" + OneResultScript + "\n41",
                "CoroutineResume" => CoroutineBodyScript,
                "TableGetSet" => TableGetSetScript
                    + "\n"
                    + TableEntries.ToString(CultureInfo.InvariantCulture),
                "TableIntFillIter" => TableIntFillScript
                    + "\n"
                    + ExpectedTableIntFillResult.ToString(CultureInfo.InvariantCulture),
                "EightQueens" => EightQueensScript,
                "TowerOfHanoi" => TowerOfHanoiScript
                    + "\n"
                    + ExpectedTowerOfHanoiResult.ToString(CultureInfo.InvariantCulture),
                "NBody" => NBodyScript,
                "SpectralNorm" => SpectralNormScript,
                "FibonacciRecursive" => FibonacciScript
                    + "\n"
                    + ExpectedFibonacciResult.ToString(CultureInfo.InvariantCulture),
                "TableChurn" => TableChurnScript
                    + "\n"
                    + ExpectedTableChurnResult.ToString(CultureInfo.InvariantCulture),
                "ClrInterop" => ClrInteropAddScript
                    + "\n"
                    + ClrInteropDriverScript
                    + "\n"
                    + InteropLoopCount.ToString(CultureInfo.InvariantCulture),
                _ => throw new ArgumentException($"Unknown scenario '{scenario}'."),
            };
            byte[] hash = SHA256.HashData(
                Encoding.UTF8.GetBytes(
                    scenario
                        + "\n"
                        + iterations.ToString(CultureInfo.InvariantCulture)
                        + "\n"
                        + WorkloadRevision.ToString(CultureInfo.InvariantCulture)
                        + "\n"
                        + ScenarioStringHashSeed.ToString(CultureInfo.InvariantCulture)
                        + "\n"
                        + "lua54-cacheoff"
                        + "\n"
                        + (WarmupScenarios ? "warmup" : "no-warmup")
                        + "\n"
                        + DriverIlHash(scenario)
                        + "\n"
                        + definition
                )
            );
            return Convert.ToHexString(hash);
        }

        private static LuaEngine CreateEngine()
        {
            return LuaEngine.Create(
                new LuaEngineOptions { EnableScriptCaching = false, Version = LuaVersion.Lua54 }
            );
        }

        private static ScenarioResult RunExecIncr(int iterations)
        {
            using LuaEngine engine = CreateEngine();
            LuaFunction function = engine
                .Compile(ExecIncrScript, "perf_exec_incr")
                .Run()
                .AsFunction();
            LuaValue argument = LuaValue.FromInteger(ExecIncrInnerIterations);
            const long ExpectedIterationResult =
                (ExecIncrInnerIterations * (ExecIncrInnerIterations + 1L)) / 2L;
            if (WarmupScenarios)
            {
                _ = function.Call(argument);
            }

            long total = 0;
            Stopwatch stopwatch = Stopwatch.StartNew();

            long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < iterations; i++)
            {
                long value = function.Call(argument).AsInteger();
                if (value != ExpectedIterationResult)
                {
                    throw new InvalidOperationException("ExecIncr returned an unexpected value.");
                }

                total += value;
            }

            MaybeAddAllocationCanary(iterations);
            long allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

            stopwatch.Stop();
            return CreateResult("ExecIncr", iterations, total, stopwatch, allocatedBytes);
        }

        private static ScenarioResult RunOneResultCall(int iterations)
        {
            using LuaEngine engine = CreateEngine();
            LuaFunction inner = engine
                .Compile(OneResultInnerScript, "perf_one_result_inner")
                .Run()
                .AsFunction();
            engine.Globals["one_result_inner"] = inner.ToValue();
            LuaFunction function = engine
                .Compile(OneResultScript, "perf_one_result")
                .Run()
                .AsFunction();
            LuaValue argument = LuaValue.FromInteger(41);
            if (WarmupScenarios)
            {
                _ = function.Call(argument);
            }

            long total = 0;
            Stopwatch stopwatch = Stopwatch.StartNew();

            long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < iterations; i++)
            {
                long value = function.Call(argument).AsInteger();
                if (value != 42L)
                {
                    throw new InvalidOperationException(
                        "OneResultCall returned an unexpected value."
                    );
                }

                total += value;
            }

            MaybeAddAllocationCanary(iterations);
            long allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

            stopwatch.Stop();
            return CreateResult("OneResultCall", iterations, total, stopwatch, allocatedBytes);
        }

        private static ScenarioResult RunCoroutineResume(int iterations)
        {
            using LuaEngine engine = CreateEngine();
            LuaFunction body = engine
                .Compile(CoroutineBodyScript, "perf_coroutine_body")
                .Run()
                .AsFunction();
            LuaCoroutine coroutine = engine.CreateCoroutine(body);
            long first = coroutine.Resume().AsInteger();
            if (first != 1L)
            {
                throw new InvalidOperationException(
                    "CoroutineResume warmup returned an unexpected value."
                );
            }

            long total = 0;
            Stopwatch stopwatch = Stopwatch.StartNew();

            long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < iterations; i++)
            {
                long value = coroutine.Resume().AsInteger();
                if (value != 1L)
                {
                    throw new InvalidOperationException(
                        "CoroutineResume returned an unexpected value."
                    );
                }

                total += value;
            }

            MaybeAddAllocationCanary(iterations);
            long allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

            stopwatch.Stop();
            return CreateResult("CoroutineResume", iterations, total, stopwatch, allocatedBytes);
        }

        private static ScenarioResult RunTableGetSet(int iterations)
        {
            using LuaEngine engine = CreateEngine();
            LuaFunction function = engine
                .Compile(TableGetSetScript, "perf_table_get_set")
                .Run()
                .AsFunction();
            LuaTable table = CreateTable(engine);
            LuaValue tableValue = table.ToValue();
            LuaValue countValue = LuaValue.FromInteger(TableEntries);
            if (WarmupScenarios)
            {
                _ = function.Call(tableValue, countValue);
                table = CreateTable(engine);
                tableValue = table.ToValue();
            }

            long total = 0;
            Stopwatch stopwatch = Stopwatch.StartNew();

            long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < iterations; i++)
            {
                long value = function.Call(tableValue, countValue).AsInteger();
                total += value;
            }

            MaybeAddAllocationCanary(iterations);
            long allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

            stopwatch.Stop();

            long expectedTotal =
                (long)iterations * ((long)TableEntries * (TableEntries + 1) / 2)
                + (long)TableEntries * ((long)iterations * (iterations - 1) / 2);
            if (total != expectedTotal)
            {
                throw new InvalidOperationException("TableGetSet returned an unexpected total.");
            }

            return CreateResult("TableGetSet", iterations, total, stopwatch, allocatedBytes);
        }

        private static ScenarioResult RunEightQueens(int iterations)
        {
            using LuaEngine engine = CreateEngine();
            LuaChunk chunk = engine.Compile(EightQueensScript, "perf_eight_queens");
            if (WarmupScenarios)
            {
                _ = chunk.Run();
            }

            long total = 0;
            Stopwatch stopwatch = Stopwatch.StartNew();
            long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < iterations; i++)
            {
                if (!chunk.Run().AsBoolean())
                {
                    throw new InvalidOperationException("EightQueens did not find a solution.");
                }

                total += 1;
            }

            MaybeAddAllocationCanary(iterations);
            long allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
            stopwatch.Stop();
            return CreateResult("EightQueens", iterations, total, stopwatch, allocatedBytes);
        }

        private static ScenarioResult RunTowerOfHanoi(int iterations)
        {
            using LuaEngine engine = CreateEngine();
            LuaChunk chunk = engine.Compile(TowerOfHanoiScript, "perf_tower_of_hanoi");
            if (WarmupScenarios)
            {
                _ = chunk.Run();
            }

            long total = 0;
            Stopwatch stopwatch = Stopwatch.StartNew();

            long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < iterations; i++)
            {
                long result = chunk.Run().AsInteger();
                if (result != ExpectedTowerOfHanoiResult)
                {
                    throw new InvalidOperationException(
                        "TowerOfHanoi returned an unexpected value."
                    );
                }

                total += result;
            }

            MaybeAddAllocationCanary(iterations);
            long allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

            stopwatch.Stop();
            return CreateResult("TowerOfHanoi", iterations, total, stopwatch, allocatedBytes);
        }

        private static ScenarioResult RunNBody(int iterations)
        {
            using LuaEngine engine = CreateEngine();
            LuaChunk chunk = engine.Compile(NBodyScript, "perf_nbody");
            const double ExpectedResult = -226357d;
            if (WarmupScenarios)
            {
                _ = chunk.Run();
            }

            long total = 0;
            Stopwatch stopwatch = Stopwatch.StartNew();

            long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < iterations; i++)
            {
                double result = chunk.Run().AsNumber();
                if (result != ExpectedResult)
                {
                    throw new InvalidOperationException("NBody returned an unexpected value.");
                }

                total += (long)result;
            }

            MaybeAddAllocationCanary(iterations);
            long allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

            stopwatch.Stop();
            return CreateResult("NBody", iterations, total, stopwatch, allocatedBytes);
        }

        private static ScenarioResult RunSpectralNorm(int iterations)
        {
            using LuaEngine engine = CreateEngine();
            LuaChunk chunk = engine.Compile(SpectralNormScript, "perf_spectral_norm");
            const double ExpectedResult = 1274097380d;
            if (WarmupScenarios)
            {
                _ = chunk.Run();
            }

            long total = 0;
            Stopwatch stopwatch = Stopwatch.StartNew();

            long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < iterations; i++)
            {
                double result = chunk.Run().AsNumber();
                if (result != ExpectedResult)
                {
                    throw new InvalidOperationException(
                        "SpectralNorm returned an unexpected value."
                    );
                }

                total += (long)result;
            }

            MaybeAddAllocationCanary(iterations);
            long allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

            stopwatch.Stop();
            return CreateResult("SpectralNorm", iterations, total, stopwatch, allocatedBytes);
        }

        private static ScenarioResult RunFibonacciRecursive(int iterations)
        {
            using LuaEngine engine = CreateEngine();
            LuaChunk chunk = engine.Compile(FibonacciScript, "perf_fibonacci_recursive");
            if (WarmupScenarios)
            {
                _ = chunk.Run();
            }

            long total = 0;
            Stopwatch stopwatch = Stopwatch.StartNew();

            long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < iterations; i++)
            {
                long result = chunk.Run().AsInteger();
                if (result != ExpectedFibonacciResult)
                {
                    throw new InvalidOperationException(
                        "FibonacciRecursive returned an unexpected value."
                    );
                }

                total += result;
            }

            MaybeAddAllocationCanary(iterations);
            long allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

            stopwatch.Stop();
            return CreateResult("FibonacciRecursive", iterations, total, stopwatch, allocatedBytes);
        }

        private static ScenarioResult RunTableIntFillIter(int iterations)
        {
            using LuaEngine engine = CreateEngine();
            LuaChunk chunk = engine.Compile(TableIntFillScript, "perf_table_int_fill");
            if (WarmupScenarios)
            {
                _ = chunk.Run();
            }

            long total = 0;
            Stopwatch stopwatch = Stopwatch.StartNew();

            long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < iterations; i++)
            {
                long result = chunk.Run().AsInteger();
                if (result != ExpectedTableIntFillResult)
                {
                    throw new InvalidOperationException(
                        "TableIntFillIter returned an unexpected value."
                    );
                }

                total += result;
            }

            MaybeAddAllocationCanary(iterations);
            long allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

            stopwatch.Stop();
            return CreateResult("TableIntFillIter", iterations, total, stopwatch, allocatedBytes);
        }

        private static ScenarioResult RunTableChurn(int iterations)
        {
            using LuaEngine engine = CreateEngine();
            LuaChunk chunk = engine.Compile(TableChurnScript, "perf_table_churn");
            if (WarmupScenarios)
            {
                _ = chunk.Run();
            }

            long total = 0;
            Stopwatch stopwatch = Stopwatch.StartNew();

            long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < iterations; i++)
            {
                long result = chunk.Run().AsInteger();
                if (result != ExpectedTableChurnResult)
                {
                    throw new InvalidOperationException("TableChurn returned an unexpected value.");
                }

                total += result;
            }

            MaybeAddAllocationCanary(iterations);
            long allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

            stopwatch.Stop();
            return CreateResult("TableChurn", iterations, total, stopwatch, allocatedBytes);
        }

        private static ScenarioResult RunClrInterop(int iterations)
        {
            using LuaEngine engine = CreateEngine();
            LuaFunction add = engine
                .Compile(ClrInteropAddScript, "perf_clr_interop_add")
                .Run()
                .AsFunction();
            engine.Globals["interop_add"] = engine.CreateCallback(
                static (context, args) =>
                {
                    _ = context;
                    return LuaValue.FromNumber(args[0].AsNumber() + args[1].AsNumber());
                },
                "interop_add"
            );
            LuaFunction callbackDriver = engine
                .Compile(ClrInteropDriverScript, "perf_clr_interop_driver")
                .Run()
                .AsFunction();
            LuaValue one = LuaValue.FromNumber(1);
            LuaValue two = LuaValue.FromNumber(2);
            LuaValue count = LuaValue.FromInteger(InteropLoopCount);
            const long ExpectedAddResult = 3L;
            const long ExpectedCallbackTotal = (InteropLoopCount * (InteropLoopCount + 3L)) / 2L;
            if (WarmupScenarios)
            {
                _ = add.Call(one, two);
                _ = callbackDriver.Call(count);
            }

            long total = 0;
            Stopwatch stopwatch = Stopwatch.StartNew();

            long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < iterations; i++)
            {
                long addResult = add.Call(one, two).AsInteger();
                if (addResult != ExpectedAddResult)
                {
                    throw new InvalidOperationException(
                        "ClrInterop CLR-to-Lua call returned an unexpected value."
                    );
                }

                long callbackTotal = callbackDriver.Call(count).AsInteger();
                if (callbackTotal != ExpectedCallbackTotal)
                {
                    throw new InvalidOperationException(
                        "ClrInterop Lua-to-CLR callback returned an unexpected value."
                    );
                }

                total += addResult + callbackTotal;
            }

            MaybeAddAllocationCanary(iterations);
            long allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

            stopwatch.Stop();
            return CreateResult("ClrInterop", iterations, total, stopwatch, allocatedBytes);
        }

        private const string ExecIncrScript = """
            return function(n)
                local total = 0
                for i = 1, n do
                    total = total + i
                end
                return total
            end
            """;

        private const string OneResultInnerScript = "return function(x) return x + 1 end";

        private const string OneResultScript =
            "return function(x) local value = one_result_inner(x) return value end";

        private const string CoroutineBodyScript = """
            return function()
                while true do
                    coroutine.yield(1)
                end
            end
            """;

        private const string TableGetSetScript = """
            return function(t, n)
                local total = 0
                for i = 1, n do
                    local value = t[i]
                    t[i] = value + 1
                    total = total + value
                end
                return total
            end
            """;

        private const string ClrInteropAddScript = "return function(a, b) return a + b end";

        private const string ClrInteropDriverScript = """
            return function(n)
                local total = 0
                for i = 1, n do
                    total = total + interop_add(i, 1)
                end
                return total
            end
            """;

        private static string FibonacciScript => $$"""
            local function fib(n)
                if n < 2 then
                    return n
                end
                return fib(n - 1) + fib(n - 2)
            end

            return fib({{FibonacciInput}})
            """;

        private static string TableIntFillScript => $$"""
            local values = {}
            for i = 1, {{TableIntFillEntries}} do
                values[i] = i * 3
            end

            local sum = 0
            for pass = 1, {{TableIntFillPasses}} do
                for i = 1, {{TableIntFillEntries}} do
                    sum = sum + values[i]
                end
            end

            return sum
            """;

        private const string EightQueensScript = """
            local N = 8
            local board = {}
            for i = 1, N do
                board[i] = {}
                for j = 1, N do
                    board[i][j] = false
                end
            end

            local function allowed(x, y)
                for i = 1, x - 1 do
                    if board[i][y] or (i <= y and board[x - i][y - i]) or (y + i <= N and board[x - i][y + i]) then
                        return false
                    end
                end
                return true
            end

            local function solve(x)
                for y = 1, N do
                    if allowed(x, y) then
                        board[x][y] = true
                        if x == N or solve(x + 1) then
                            return true
                        end
                        board[x][y] = false
                    end
                end
                return false
            end

            return solve(1)
            """;

        private static string TableChurnScript => $$"""
            local values = {}
            for i = 1, {{TableChurnEntries}} do
                table.insert(values, i)
            end

            local sum = 0
            for cycle = 1, {{TableChurnCycles}} do
                table.insert(values, 1, cycle)
                sum = sum + table.remove(values)
                if (cycle % 4) == 0 then
                    table.insert(values, cycle * 2)
                end
            end

            return sum + #values
            """;

        private static string TowerOfHanoiScript => $$"""
            local moves = 0
            function move(n, src, dst, via)
                if n > 0 then
                    move(n - 1, src, via, dst)
                    move(n - 1, via, dst, src)
                else
                    moves = moves + 1
                end
            end

            for i = 1, {{TowerOfHanoiRounds}} do
                move({{TowerOfHanoiDisks}}, 1, 2, 3)
            end
            return moves
            """;

        private const string NBodyScript = """
            local bodies = {
                { x = 0.0, y = 0.0, z = 0.0, vx = 0.0, vy = 0.0, vz = 0.0, mass = 1.0 },
                { x = 4.84143144246472090, y = -1.16032004402742839, z = -0.10362204447112311, vx = 0.00166007664274404, vy = 0.00769901118419740, vz = -0.00006904600169721, mass = 0.00095479193842433 },
                { x = 8.34336671824457987, y = 4.12479856412430479, z = -0.40352341711432138, vx = -0.00276742510726862, vy = 0.00499852801234917, vz = 0.00002304172975738, mass = 0.00028588598066613 },
                { x = 12.8943695621391310, y = -15.1111514016986312, z = -0.22330757889265573, vx = 0.00296460137564762, vy = 0.00237847173959481, vz = -0.00002965895685402, mass = 0.00004366244043351 },
                { x = 15.3796971148509165, y = -25.9193146099879641, z = 0.17925877295037118, vx = 0.00268067772490389, vy = 0.00162824170038242, vz = -0.00009515922545197, mass = 0.00005151389020466 }
            }

            local function advance(dt)
                for i = 1, #bodies do
                    local bi = bodies[i]
                    for j = i + 1, #bodies do
                        local bj = bodies[j]
                        local dx = bi.x - bj.x
                        local dy = bi.y - bj.y
                        local dz = bi.z - bj.z
                        local distance_squared = dx * dx + dy * dy + dz * dz
                        local distance = math.sqrt(distance_squared)
                        local magnitude = dt / (distance_squared * distance)

                        bi.vx = bi.vx - dx * bj.mass * magnitude
                        bi.vy = bi.vy - dy * bj.mass * magnitude
                        bi.vz = bi.vz - dz * bj.mass * magnitude
                        bj.vx = bj.vx + dx * bi.mass * magnitude
                        bj.vy = bj.vy + dy * bi.mass * magnitude
                        bj.vz = bj.vz + dz * bi.mass * magnitude
                    end
                end

                for i = 1, #bodies do
                    local body = bodies[i]
                    body.x = body.x + dt * body.vx
                    body.y = body.y + dt * body.vy
                    body.z = body.z + dt * body.vz
                end
            end

            local function energy()
                local total = 0.0
                for i = 1, #bodies do
                    local bi = bodies[i]
                    total = total + 0.5 * bi.mass * (bi.vx * bi.vx + bi.vy * bi.vy + bi.vz * bi.vz)
                    for j = i + 1, #bodies do
                        local bj = bodies[j]
                        local dx = bi.x - bj.x
                        local dy = bi.y - bj.y
                        local dz = bi.z - bj.z
                        total = total - (bi.mass * bj.mass) / math.sqrt(dx * dx + dy * dy + dz * dz)
                    end
                end
                return total
            end

            for i = 1, 100 do
                advance(0.01)
            end

            return math.floor(energy() * 1000000000 + 0.5)
            """;

        private const string SpectralNormScript = """
            local n = 30

            local function a(i, j)
                local x = i - 1
                local y = j - 1
                local ij = x + y
                return 1.0 / ((ij * (ij + 1) / 2) + x + 1)
            end

            local function multiply_av(source, target)
                for i = 1, n do
                    local sum = 0.0
                    for j = 1, n do
                        sum = sum + a(i, j) * source[j]
                    end
                    target[i] = sum
                end
            end

            local function multiply_atv(source, target)
                for i = 1, n do
                    local sum = 0.0
                    for j = 1, n do
                        sum = sum + a(j, i) * source[j]
                    end
                    target[i] = sum
                end
            end

            local u = {}
            local v = {}
            local tmp = {}
            for i = 1, n do
                u[i] = 1.0
                v[i] = 0.0
                tmp[i] = 0.0
            end

            for i = 1, 10 do
                multiply_av(u, tmp)
                multiply_atv(tmp, v)
                multiply_av(v, tmp)
                multiply_atv(tmp, u)
            end

            local v_bv = 0.0
            local vv = 0.0
            for i = 1, n do
                v_bv = v_bv + u[i] * v[i]
                vv = vv + v[i] * v[i]
            end

            return math.floor(math.sqrt(v_bv / vv) * 1000000000 + 0.5)
            """;

        private static LuaTable CreateTable(LuaEngine engine)
        {
            LuaTable table = engine.CreateTable(TableEntries, 0);
            for (int i = 1; i <= TableEntries; i++)
            {
                table.Set(i, LuaValue.FromInteger(i));
            }

            return table;
        }

        private static ScenarioResult CreateResult(
            string scenario,
            int iterations,
            long total,
            Stopwatch stopwatch,
            long allocatedBytes
        )
        {
            return new ScenarioResult
            {
                Scenario = scenario,
                Iterations = iterations,
                Result = total,
                AllocatedBytes = allocatedBytes,
                ElapsedMilliseconds = Math.Round(stopwatch.Elapsed.TotalMilliseconds, 3),
                ResultSchema = ResultSchemaVersion,
                WorkloadHash =
                    PrecomputedWorkloadHash != null
                        ? PrecomputedWorkloadHash
                        : ComputeWorkloadHash(scenario, iterations),
                RuntimeVersion = Environment.Version.ToString(),
                FrameworkDescription = RuntimeInformation.FrameworkDescription,
                ProcessArchitecture = RuntimeInformation.ProcessArchitecture.ToString(),
                RuntimeIdentifier = RuntimeInformation.RuntimeIdentifier,
            };
        }

        /// <summary>
        /// Source-generated serialization metadata for deterministic result output.
        /// Avoids the reflection metadata cache, whose conditional
        /// ConcurrentDictionary JIT compilation made callgrind native instruction
        /// counts bimodal between otherwise identical runs.
        /// </summary>
        [JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
        [JsonSerializable(typeof(ScenarioResult))]
        private sealed partial class ScenarioJsonContext : JsonSerializerContext { }

        /// <summary>
        /// Serialized result of one deterministic scenario run.
        /// </summary>
        internal sealed class ScenarioResult
        {
            /// <summary>
            /// Gets or sets the scenario name.
            /// </summary>
            public string Scenario { get; set; }

            /// <summary>
            /// Gets or sets the outer iteration count.
            /// </summary>
            public int Iterations { get; set; }

            /// <summary>
            /// Gets or sets the accumulated deterministic result value.
            /// </summary>
            public long Result { get; set; }

            /// <summary>
            /// Gets or sets the managed bytes allocated on the scenario thread during the
            /// measured loop; deterministic across hosts, unlike elapsed time.
            /// </summary>
            public long AllocatedBytes { get; set; }

            /// <summary>
            /// Gets or sets the elapsed wall time; stripped before A/B output comparison.
            /// </summary>
            public double ElapsedMilliseconds { get; set; }

            /// <summary>Gets or sets the scenario result schema version.</summary>
            public int ResultSchema { get; set; }

            /// <summary>Gets or sets the stable hash of the workload definition and iteration count.</summary>
            public string WorkloadHash { get; set; }

            /// <summary>Gets or sets the runtime version that produced this result.</summary>
            public string RuntimeVersion { get; set; }

            /// <summary>Gets or sets the framework description reported by the runtime.</summary>
            public string FrameworkDescription { get; set; }

            /// <summary>Gets or sets the process architecture.</summary>
            public string ProcessArchitecture { get; set; }

            /// <summary>Gets or sets the runtime identifier.</summary>
            public string RuntimeIdentifier { get; set; }
        }
    }
}
