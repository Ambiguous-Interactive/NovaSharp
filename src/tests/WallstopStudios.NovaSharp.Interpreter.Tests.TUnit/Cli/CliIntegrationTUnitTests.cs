namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Cli
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Runtime.CompilerServices;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Cli;
    using WallstopStudios.NovaSharp.Cli.Commands;
    using WallstopStudios.NovaSharp.Cli.Commands.Implementations;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Interpreter.REPL;
    using WallstopStudios.NovaSharp.Interpreter.Tests;
    using WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.TestInfrastructure;
    using WallstopStudios.NovaSharp.Interpreter.Tests.Units;
    using WallstopStudios.NovaSharp.RemoteDebugger;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.Scopes;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    [PlatformDetectorIsolation]
    [ScriptDefaultOptionsIsolation]
    [UserDataIsolation]
    internal sealed class CliIntegrationTUnitTests
    {
        private static readonly string[] ExecuteHelpCommandArgs = { "-X", "help" };
        private static readonly string[] DebugDebugCliArgs = { "-v", "5.4", "-e", "debug.debug()" };

        static CliIntegrationTUnitTests()
        {
            if (CommandManager.Find("help") == null)
            {
                CommandManager.Initialize();
            }
        }

        [global::TUnit.Core.Test]
        public async Task InterpreterLoopEvaluatesLuaInputAndPrintsResult()
        {
            using PlatformDetectorOverrideScope platformScope =
                PlatformDetectionTestHelper.ForceFileSystemLoader();
            Script script = new(CoreModulePresets.Complete);
            ReplInterpreter interpreter = new(script) { HandleClassicExprsSyntax = true };

            await WithConsoleAsync(
                    async console =>
                    {
                        Program.RunInterpreterLoopForTests(interpreter, new ShellContext(script));
                        await Assert
                            .That(console.Writer.ToString())
                            .Contains("2")
                            .ConfigureAwait(false);
                    },
                    "=1 + 1" + Environment.NewLine
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task RunScriptArgumentPrintsSummaryAndExecutesFile()
        {
            using PlatformDetectorOverrideScope platformScope =
                PlatformDetectionTestHelper.ForceFileSystemLoader();
            using TempFileScope scriptScope = TempFileScope.Create(
                namePrefix: "cli-script-",
                extension: ".lua"
            );
            string scriptPath = scriptScope.FilePath;
            using TempFileScope compiledScope = TempFileScope.FromExisting(
                scriptPath + "-compiled"
            );
            await File.WriteAllTextAsync(scriptPath, "print('cli integration sentinel')")
                .ConfigureAwait(false);

            await WithConsoleAsync(async console =>
                {
                    bool handled = Program.CheckArgs(new[] { scriptPath }, CreateShellContext());
                    string resolvedPath = Path.GetFullPath(scriptPath);

                    ScriptOptions expectedOptions = new(Script.DefaultOptions);
                    Script summaryScript = new(CoreModulePresets.Complete, expectedOptions);
                    string expectedSummary = summaryScript.CompatibilityProfile.GetFeatureSummary();
                    string expectedBanner = CliMessages.ProgramRunningScript(
                        resolvedPath,
                        expectedSummary
                    );

                    await Assert.That(handled).IsTrue().ConfigureAwait(false);
                    string output = console.Writer.ToString();
                    await Assert.That(output).Contains(expectedBanner).ConfigureAwait(false);
                    await Assert
                        .That(output)
                        .Contains("cli integration sentinel")
                        .ConfigureAwait(false);
                })
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.NotInParallel]
        [global::TUnit.Core.Arguments("5.4", "error('boom')", "{path}:1: boom", true)]
        [global::TUnit.Core.Arguments(
            "5.4",
            "error({code = 7})",
            "(error object is a table value)",
            true
        )]
        [global::TUnit.Core.Arguments("5.2", "error({})", "(no error message)", false)]
        [global::TUnit.Core.Arguments("5.1", "error({})", "(error object is not a string)", false)]
        [global::TUnit.Core.Arguments(
            "5.4",
            "error(setmetatable({}, {__tostring = function() return 'custom' end}))",
            "custom",
            false
        )]
        [global::TUnit.Core.Arguments(
            "5.4",
            "error(setmetatable({}, {__tostring = function() return 'custom', 17 end}))",
            "custom",
            false
        )]
        [global::TUnit.Core.Arguments(
            "5.2",
            "error(setmetatable({}, {__tostring = function() return false end}))",
            "(error object is not a string)",
            false
        )]
        [global::TUnit.Core.Arguments("5.3", "error(nil)", "(error object is a nil value)", true)]
        [global::TUnit.Core.Arguments(
            "5.1",
            "error(setmetatable({}, {__tostring = function() error(setmetatable({}, {__tostring = function() return 'nested' end})) end}))",
            "(error object is not a string)",
            false
        )]
        [global::TUnit.Core.Arguments(
            "5.2",
            "error(setmetatable({}, {__tostring = function() error(setmetatable({}, {__tostring = function() return 'nested' end})) end}))",
            "nested",
            false
        )]
        [global::TUnit.Core.Arguments(
            "5.4",
            "error(setmetatable({}, {__tostring = function() error(setmetatable({}, {__tostring = function() return 'nested' end})) end}))",
            "nested",
            false
        )]
        [global::TUnit.Core.Arguments(
            "5.4",
            "error(setmetatable({}, {__tostring = function() error('inner') end}))",
            "{path}:1: inner",
            true
        )]
        public async Task ScriptErrorReportsLuaMessageAndTracebackToStandardError(
            string luaVersion,
            string scriptSource,
            string expectedMessage,
            bool expectTraceback
        )
        {
            using TempFileScope scriptScope = TempFileScope.Create(
                namePrefix: "cli-error-",
                extension: ".lua"
            );
            string scriptPath = scriptScope.FilePath;
            await File.WriteAllTextAsync(scriptPath, scriptSource).ConfigureAwait(false);
            string cliPath = Path.Combine(
                AppContext.BaseDirectory,
                "WallstopStudios.NovaSharp.Cli.dll"
            );
            string dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
            if (string.IsNullOrEmpty(dotnet))
            {
                dotnet = "dotnet";
            }

            ProcessStartInfo startInfo = new(dotnet)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            startInfo.ArgumentList.Add(cliPath);
            startInfo.ArgumentList.Add("-v");
            startInfo.ArgumentList.Add(luaVersion);
            startInfo.ArgumentList.Add(scriptPath);

            using Process process = Process.Start(startInfo);
            Task<string> standardOutput = process.StandardOutput.ReadToEndAsync();
            Task<string> standardError = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync().ConfigureAwait(false);
            string error = await standardError.ConfigureAwait(false);
            string output = await standardOutput.ConfigureAwait(false);

            await Assert.That(process.ExitCode).IsEqualTo(1).ConfigureAwait(false);
            string expectedError = expectedMessage.Replace(
                "{path}",
                Path.GetFullPath(scriptPath),
                StringComparison.Ordinal
            );
            await Assert
                .That(error)
                .Contains(ScriptErrorReporter.ProgramName + ": " + expectedError)
                .ConfigureAwait(false);
            if (expectTraceback)
            {
                await Assert.That(error).Contains("stack traceback:").ConfigureAwait(false);
                await Assert.That(error).Contains("in function 'error'").ConfigureAwait(false);
            }
            else
            {
                await Assert.That(error).DoesNotContain("stack traceback:").ConfigureAwait(false);
            }

            await Assert.That(output).DoesNotContain("Unhandled exception").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.NotInParallel]
        public async Task CliClosesScriptFilesAndFlushesOutputAtExit()
        {
            using TempFileScope scriptScope = TempFileScope.Create(
                namePrefix: "cli-open-file-",
                extension: ".lua"
            );
            using TempFileScope outputScope = TempFileScope.CreateEmpty();
            string scriptPath = scriptScope.FilePath;
            string escapedOutputPath = outputScope.EscapedPath;
            await File.WriteAllTextAsync(
                    scriptPath,
                    "local f = assert(io.open('"
                        + escapedOutputPath
                        + "', 'w'))\n"
                        + "assert(f:setvbuf('full'))\n"
                        + "f:write('buffered at exit')\n"
                )
                .ConfigureAwait(false);
            string cliPath = Path.Combine(
                AppContext.BaseDirectory,
                "WallstopStudios.NovaSharp.Cli.dll"
            );
            string dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
            if (string.IsNullOrEmpty(dotnet))
            {
                dotnet = "dotnet";
            }

            ProcessStartInfo startInfo = new(dotnet)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            startInfo.ArgumentList.Add(cliPath);
            startInfo.ArgumentList.Add(scriptPath);

            using Process process = Process.Start(startInfo);
            Task<string> standardOutput = process.StandardOutput.ReadToEndAsync();
            Task<string> standardError = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync().ConfigureAwait(false);
            string error = await standardError.ConfigureAwait(false);
            _ = await standardOutput.ConfigureAwait(false);

            await Assert.That(process.ExitCode).IsZero().ConfigureAwait(false);
            await Assert.That(error).IsEqualTo(string.Empty).ConfigureAwait(false);
            await Assert
                .That(await File.ReadAllTextAsync(outputScope.FilePath).ConfigureAwait(false))
                .IsEqualTo("buffered at exit")
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.NotInParallel]
        public async Task CliFlushesBufferedStderrBeforeReportingError()
        {
            using TempFileScope scriptScope = TempFileScope.Create(
                namePrefix: "cli-stderr-order-",
                extension: ".lua"
            );
            string scriptPath = scriptScope.FilePath;
            await File.WriteAllTextAsync(
                    scriptPath,
                    "io.stderr:setvbuf('full')\n"
                        + "io.stderr:write('prefix\\n')\n"
                        + "local e = setmetatable({}, {__tostring = function()\n"
                        + "  io.stderr:write('metamethod\\n')\n"
                        + "  return 'custom'\n"
                        + "end})\n"
                        + "error(e)\n"
                )
                .ConfigureAwait(false);
            string cliPath = Path.Combine(
                AppContext.BaseDirectory,
                "WallstopStudios.NovaSharp.Cli.dll"
            );
            string dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
            if (string.IsNullOrEmpty(dotnet))
            {
                dotnet = "dotnet";
            }

            ProcessStartInfo startInfo = new(dotnet)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            startInfo.ArgumentList.Add(cliPath);
            startInfo.ArgumentList.Add("-v");
            startInfo.ArgumentList.Add("5.4");
            startInfo.ArgumentList.Add(scriptPath);

            using Process process = Process.Start(startInfo);
            Task<string> standardOutput = process.StandardOutput.ReadToEndAsync();
            Task<string> standardError = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync().ConfigureAwait(false);
            string error = await standardError.ConfigureAwait(false);
            _ = await standardOutput.ConfigureAwait(false);

            await Assert.That(process.ExitCode).IsEqualTo(1).ConfigureAwait(false);
            string normalizedError = error.Replace("\r\n", "\n", StringComparison.Ordinal);
            await Assert
                .That(normalizedError)
                .StartsWith("prefix\nmetamethod\n" + ScriptErrorReporter.ProgramName + ": custom")
                .ConfigureAwait(false);
            await Assert
                .That(normalizedError)
                .DoesNotContain("stack traceback:")
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.NotInParallel]
        [global::TUnit.Core.Arguments("5.1", "error(nil)")]
        [global::TUnit.Core.Arguments("5.2", "error(nil)")]
        [global::TUnit.Core.Arguments(
            "5.2",
            "error(setmetatable({}, {__tostring = function() return nil end}))"
        )]
        public async Task CliSuppressesNilErrorReports(string luaVersion, string scriptSource)
        {
            using TempFileScope scriptScope = TempFileScope.Create(
                namePrefix: "cli-suppressed-error-",
                extension: ".lua"
            );
            string scriptPath = scriptScope.FilePath;
            await File.WriteAllTextAsync(scriptPath, scriptSource).ConfigureAwait(false);

            CliProcessResult result = await RunCliProcessAsync(
                    new[] { "-v", luaVersion, scriptPath }
                )
                .ConfigureAwait(false);

            await Assert.That(result.ExitCode).IsEqualTo(1).ConfigureAwait(false);
            await Assert
                .That(result.StandardError.Replace("\r\n", "\n", StringComparison.Ordinal))
                .IsEqualTo(string.Empty)
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.NotInParallel]
        public async Task CliReportsNestedTostringErrorTraceback()
        {
            using TempFileScope scriptScope = TempFileScope.Create(
                namePrefix: "cli-nested-error-",
                extension: ".lua"
            );
            string scriptPath = scriptScope.FilePath;
            await File.WriteAllTextAsync(
                    scriptPath,
                    "error(setmetatable({}, {__tostring = function()\n"
                        + "  error('inner')\n"
                        + "end}))\n"
                )
                .ConfigureAwait(false);

            CliProcessResult result = await RunCliProcessAsync(new[] { "-v", "5.4", scriptPath })
                .ConfigureAwait(false);
            string error = result.StandardError.Replace("\r\n", "\n", StringComparison.Ordinal);

            await Assert.That(result.ExitCode).IsEqualTo(1).ConfigureAwait(false);
            await Assert
                .That(error)
                .Contains(ScriptErrorReporter.ProgramName + ": " + scriptPath + ":2: inner")
                .ConfigureAwait(false);
            await Assert.That(error).Contains("stack traceback:").ConfigureAwait(false);
            await Assert.That(error).Contains("in function '<").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.NotInParallel]
        public async Task CliWiresDebugDebugToStandardStreams()
        {
            CliProcessResult result = await RunCliProcessAsync(
                    DebugDebugCliArgs,
                    "print('debug-cli-ok')\nreturn\n"
                )
                .ConfigureAwait(false);

            await Assert.That(result.ExitCode).IsZero().ConfigureAwait(false);
            await Assert.That(result.StandardOutput).Contains("debug-cli-ok").ConfigureAwait(false);
            await Assert.That(result.StandardError).Contains("lua_debug> ").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(true, false)]
        [global::TUnit.Core.Arguments(false, true)]
        public async Task ScriptErrorReporterContainsWriterFailures(
            bool throwOnWrite,
            bool throwOnFlush
        )
        {
            Script script = new(CoreModulePresets.Complete);
            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.DoString("error('boom')")
            );
            using ThrowingTextWriter writer = new(throwOnWrite, throwOnFlush);

            ScriptErrorReporter.Report(writer, script, exception);

            await Assert.That(writer.AttemptedWrite).IsTrue().ConfigureAwait(false);
            if (throwOnFlush)
            {
                await Assert.That(writer.AttemptedFlush).IsTrue().ConfigureAwait(false);
            }
        }

        [global::TUnit.Core.Test]
        public async Task RunScriptArgumentLoadsDebugModule()
        {
            using PlatformDetectorOverrideScope platformScope =
                PlatformDetectionTestHelper.ForceFileSystemLoader();
            using TempFileScope scriptScope = TempFileScope.Create(
                namePrefix: "cli-debug-",
                extension: ".lua"
            );
            string scriptPath = scriptScope.FilePath;
            await File.WriteAllTextAsync(
                    scriptPath,
                    "local dbg = require('debug')\n"
                        + "if dbg and dbg.traceback then print('debug-ok') else error('debug missing') end"
                )
                .ConfigureAwait(false);

            await WithConsoleAsync(async console =>
                {
                    bool handled = Program.CheckArgs(new[] { scriptPath }, CreateShellContext());

                    await Assert.That(handled).IsTrue().ConfigureAwait(false);
                    await Assert
                        .That(console.Writer.ToString())
                        .Contains("debug-ok")
                        .ConfigureAwait(false);
                })
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task CheckArgsExecuteCommandRunsHelpCommand()
        {
            await WithConsoleAsync(async console =>
                {
                    bool handled = Program.CheckArgs(ExecuteHelpCommandArgs, CreateShellContext());

                    await Assert.That(handled).IsTrue().ConfigureAwait(false);
                    await Assert
                        .That(console.Writer.ToString())
                        .Contains(CliMessages.HelpCommandCommandListHeading)
                        .ConfigureAwait(false);
                })
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task InterpreterLoopExecutesBangCommandViaCommandManager()
        {
            Script script = new(CoreModulePresets.Complete);
            ReplInterpreter interpreter = new(script);

            await WithConsoleAsync(
                    async console =>
                    {
                        Program.RunInterpreterLoopForTests(interpreter, new ShellContext(script));

                        await Assert
                            .That(console.Writer.ToString())
                            .Contains(CliMessages.HelpCommandCommandListHeading)
                            .ConfigureAwait(false);
                    },
                    "!help" + Environment.NewLine
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task InterpreterLoopRegisterUnknownTypeReportsError()
        {
            Script script = new(CoreModulePresets.Complete);
            ReplInterpreter interpreter = new(script);
            const string missingType = "NovaSharp.DoesNotExist.Sample";

            await WithConsoleAsync(
                    async console =>
                    {
                        Program.RunInterpreterLoopForTests(interpreter, new ShellContext(script));

                        await Assert
                            .That(console.Writer.ToString())
                            .Contains(CliMessages.RegisterCommandTypeNotFound(missingType))
                            .ConfigureAwait(false);
                    },
                    $"!register {missingType}{Environment.NewLine}"
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task InterpreterLoopRegisterKnownTypeRegistersUserData()
        {
            Script script = new(CoreModulePresets.Complete);
            ReplInterpreter interpreter = new(script);
            TestRegistrationType instance = new();
            Type targetType = instance.GetType();
            string command = $"!register {targetType.AssemblyQualifiedName}";

            using UserDataRegistrationScope registrationScope = UserDataRegistrationScope.Track(
                targetType,
                ensureUnregistered: true
            );

            await WithConsoleAsync(
                    async console =>
                    {
                        Program.RunInterpreterLoopForTests(interpreter, new ShellContext(script));

                        await Assert
                            .That(UserData.IsTypeRegistered(targetType))
                            .IsTrue()
                            .ConfigureAwait(false);
                    },
                    command + Environment.NewLine
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task InterpreterLoopCompileCommandProducesChunk()
        {
            using PlatformDetectorOverrideScope platformScope =
                PlatformDetectionTestHelper.ForceFileSystemLoader();
            Script script = new(CoreModulePresets.Complete);
            ReplInterpreter interpreter = new(script);

            using TempFileScope sourceScope = TempFileScope.Create(
                namePrefix: "cli-compile-",
                extension: ".lua"
            );
            string sourcePath = sourceScope.FilePath;
            await File.WriteAllTextAsync(sourcePath, "return 42").ConfigureAwait(false);
            string compiledPath = sourcePath + "-compiled";
            using TempFileScope compiledScope = TempFileScope.FromExisting(compiledPath);

            await WithConsoleAsync(
                    async console =>
                    {
                        Program.RunInterpreterLoopForTests(interpreter, new ShellContext(script));
                        await Assert.That(File.Exists(compiledPath)).IsTrue().ConfigureAwait(false);
                        await Assert
                            .That(console.Writer.ToString())
                            .Contains(CliMessages.CompileCommandSuccess(compiledPath))
                            .ConfigureAwait(false);
                    },
                    $"!compile {sourcePath}{Environment.NewLine}"
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task InterpreterLoopCompileCommandWithMissingFilePrintsError()
        {
            using PlatformDetectorOverrideScope platformScope =
                PlatformDetectionTestHelper.ForceFileSystemLoader();
            Script script = new(CoreModulePresets.Complete);
            ReplInterpreter interpreter = new(script);
            using TempFileScope missingFileScope = TempFileScope.Create(
                namePrefix: "cli-missing-",
                extension: ".lua"
            );
            string missingPath = missingFileScope.FilePath;

            await WithConsoleAsync(
                    async console =>
                    {
                        Program.RunInterpreterLoopForTests(interpreter, new ShellContext(script));

                        await Assert
                            .That(console.Writer.ToString())
                            .Contains($"Failed to compile '{missingPath}'")
                            .ConfigureAwait(false);
                    },
                    $"!compile {missingPath}{Environment.NewLine}"
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task InterpreterLoopRunCommandExecutesScript()
        {
            using PlatformDetectorOverrideScope platformScope =
                PlatformDetectionTestHelper.ForceFileSystemLoader();
            Script script = new(CoreModulePresets.Complete);
            ReplInterpreter interpreter = new(script);
            using TempFileScope sourceScope = TempFileScope.Create(
                namePrefix: "cli-run-",
                extension: ".lua"
            );
            string sourcePath = sourceScope.FilePath;
            await File.WriteAllTextAsync(sourcePath, "print('run command sentinel')")
                .ConfigureAwait(false);

            await WithConsoleAsync(
                    async console =>
                    {
                        Program.RunInterpreterLoopForTests(interpreter, new ShellContext(script));
                        await Assert
                            .That(console.Writer.ToString())
                            .Contains("run command sentinel")
                            .ConfigureAwait(false);
                    },
                    $"!run {sourcePath}{Environment.NewLine}"
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task InterpreterLoopDebugCommandUsesInjectedDebugger()
        {
            Script script = new(CoreModulePresets.Complete);
            ReplInterpreter interpreter = new(script);
            TestDebuggerBridge bridge = new();
            TestBrowserLauncher launcher = new()
            {
                UrlToReturn = new Uri("http://localhost:1234/"),
            };

            using DebugCommandScope debugScope = DebugCommandScope.Override(() => bridge, launcher);

            await WithConsoleAsync(
                    async console =>
                    {
                        Program.RunInterpreterLoopForTests(interpreter, new ShellContext(script));

                        string compatibilityLine = script.CompatibilityProfile.GetFeatureSummary();
                        await Assert.That(bridge.AttachCount).IsEqualTo(1).ConfigureAwait(false);
                        await Assert
                            .That(bridge.LastScript)
                            .IsSameReferenceAs(script)
                            .ConfigureAwait(false);
                        await Assert.That(launcher.LaunchCount).IsEqualTo(1).ConfigureAwait(false);
                        await Assert
                            .That(console.Writer.ToString())
                            .Contains(
                                $"[compatibility] Debugger session running under {compatibilityLine}"
                            )
                            .ConfigureAwait(false);
                    },
                    "!debug" + Environment.NewLine
                )
                .ConfigureAwait(false);
        }

        private static ShellContext CreateShellContext()
        {
            return new ShellContext(new Script(CoreModulePresets.Complete));
        }

        private static async Task<CliProcessResult> RunCliProcessAsync(
            IReadOnlyList<string> arguments,
            string standardInput = null
        )
        {
            string cliPath = Path.Combine(
                AppContext.BaseDirectory,
                "WallstopStudios.NovaSharp.Cli.dll"
            );
            string dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
            if (string.IsNullOrEmpty(dotnet))
            {
                dotnet = "dotnet";
            }

            ProcessStartInfo startInfo = new(dotnet)
            {
                RedirectStandardInput = standardInput != null,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            startInfo.ArgumentList.Add(cliPath);
            foreach (string argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            using Process process = Process.Start(startInfo);
            Task<string> output = process.StandardOutput.ReadToEndAsync();
            Task<string> error = process.StandardError.ReadToEndAsync();
            if (standardInput != null)
            {
                await process.StandardInput.WriteAsync(standardInput).ConfigureAwait(false);
                await process.StandardInput.FlushAsync().ConfigureAwait(false);
                process.StandardInput.Close();
            }

            await process.WaitForExitAsync().ConfigureAwait(false);
            return new CliProcessResult(
                process.ExitCode,
                await output.ConfigureAwait(false),
                await error.ConfigureAwait(false)
            );
        }

        private sealed class CliProcessResult
        {
            internal CliProcessResult(int exitCode, string standardOutput, string standardError)
            {
                ExitCode = exitCode;
                StandardOutput = standardOutput;
                StandardError = standardError;
            }

            internal int ExitCode { get; }

            internal string StandardOutput { get; }

            internal string StandardError { get; }
        }

        private sealed class ThrowingTextWriter : TextWriter
        {
            private readonly bool _throwOnWrite;
            private readonly bool _throwOnFlush;

            internal ThrowingTextWriter(bool throwOnWrite, bool throwOnFlush)
            {
                _throwOnWrite = throwOnWrite;
                _throwOnFlush = throwOnFlush;
            }

            public override Encoding Encoding => Encoding.UTF8;

            internal bool AttemptedWrite { get; private set; }

            internal bool AttemptedFlush { get; private set; }

            public override void Write(char value)
            {
                AttemptedWrite = true;
                if (_throwOnWrite)
                {
                    throw new IOException("closed pipe");
                }

                base.Write(value);
            }

            public override void Write(string value)
            {
                AttemptedWrite = true;
                if (_throwOnWrite)
                {
                    throw new IOException("closed pipe");
                }

                base.Write(value);
            }

            public override void Flush()
            {
                AttemptedFlush = true;
                if (_throwOnFlush)
                {
                    throw new IOException("closed pipe");
                }

                base.Flush();
            }
        }

        private static Task WithConsoleAsync(
            Func<ConsoleRedirectionScope, Task> action,
            string input = null
        )
        {
            return ConsoleTestUtilities.WithConsoleRedirectionAsync(action, input);
        }

        private sealed class TestDebuggerBridge : IRemoteDebuggerBridge
        {
            public int AttachCount { get; private set; }

            public Script LastScript { get; private set; }

            public string LastName { get; private set; } = string.Empty;

            public bool FreeRunRequested { get; private set; }

            public Uri HttpUrlStringLocalHost { get; set; } = new Uri("http://localhost/");

            public void Attach(Script script, string scriptName, bool freeRunAfterAttach)
            {
                AttachCount++;
                LastScript = script;
                LastName = scriptName;
                FreeRunRequested = freeRunAfterAttach;
            }
        }

        private sealed class TestBrowserLauncher : IBrowserLauncher
        {
            public int LaunchCount { get; private set; }

            public Uri LastUrl { get; private set; }

            public Uri UrlToReturn { get; set; } = new Uri("http://localhost/");

            public void Launch(Uri url)
            {
                LaunchCount++;
                LastUrl = url;
            }
        }

        private sealed class TestRegistrationType { }
    }
}
