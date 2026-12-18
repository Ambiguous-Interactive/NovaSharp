namespace WallstopStudios.NovaSharp.Interpreter.CoreLib
{
    using System;
    using System.IO;
    using System.Text;
    using WallstopStudios.NovaSharp.Interpreter.CoreLib.IO;
    using WallstopStudios.NovaSharp.Interpreter.Platforms;

    /// <summary>
    /// Writes diagnostics and interactive debug output to the script's standard error stream.
    /// </summary>
    internal static class StandardStreamOutput
    {
        private static readonly Encoding Utf8NoBom = new UTF8Encoding(
            encoderShouldEmitUTF8Identifier: false
        );

        /// <summary>
        /// Writes text to the script's standard error stream without a trailing newline. The
        /// engine never owns the host stream, and write failures are ignored as reference Lua
        /// ignores stderr failures.
        /// </summary>
        /// <param name="script">Script whose standard error stream receives the text.</param>
        /// <param name="text">Text to write.</param>
        internal static void Write(Script script, string text)
        {
            WriteCore(script, text, flushPrompt: false, flushAfter: false);
        }

        /// <summary>
        /// Writes an interactive prompt to standard error and flushes it so the prompt is visible
        /// before the engine waits for input. Earlier buffered writes keep their order.
        /// </summary>
        /// <param name="script">Script whose standard error stream receives the prompt.</param>
        /// <param name="prompt">Prompt text to write.</param>
        internal static void WritePrompt(Script script, string prompt)
        {
            WriteCore(script, prompt, flushPrompt: true, flushAfter: false);
        }

        /// <summary>
        /// Writes one line to the script's standard error stream.
        /// </summary>
        /// <param name="script">Script whose standard error stream receives the line.</param>
        /// <param name="line">Line text without its terminator.</param>
        internal static void WriteLine(Script script, string line)
        {
            WriteCore(script, (line ?? string.Empty) + "\n", flushPrompt: false, flushAfter: false);
        }

        /// <summary>
        /// Writes one warning line and flushes the shared standard-error buffer, as reference
        /// Lua's warning output paths do.
        /// </summary>
        /// <param name="script">Script whose standard error stream receives the warning.</param>
        /// <param name="line">Warning line text without its terminator.</param>
        internal static void WriteWarningLine(Script script, string line)
        {
            WriteCore(script, (line ?? string.Empty) + "\n", flushPrompt: false, flushAfter: true);
        }

        private static void WriteCore(Script script, string text, bool flushPrompt, bool flushAfter)
        {
            if (script == null)
            {
                throw new ArgumentNullException(nameof(script));
            }

            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            text = TranslateDiagnosticNewlines(text);
            script.ReleaseDeferredValueStackSlots();
            StreamFileUserDataBase stderrFile = IoModule.GetErrorFile(script);
            if (stderrFile != null)
            {
                if (flushPrompt)
                {
                    stderrFile.WriteDiagnosticPrompt(text);
                }
                else
                {
                    stderrFile.WriteDiagnosticText(text);
                }

                if (flushAfter)
                {
                    stderrFile.FlushBufferedOutput();
                }

                return;
            }

            Stream error = script.Options.Stderr;
            if (error == null)
            {
                try
                {
                    error = Script.GlobalOptions.Platform.GetStandardStream(
                        StandardFileType.StdErr
                    );
                }
#pragma warning disable CA1031 // Diagnostics must degrade when stderr cannot be obtained.
                catch (Exception)
#pragma warning restore CA1031
                {
                    error = null;
                }
            }

            if (error != null)
            {
                try
                {
                    using StreamWriter writer = new(
                        error,
                        Utf8NoBom,
                        bufferSize: 1024,
                        leaveOpen: true
                    );
                    writer.Write(text);
                    if (flushAfter)
                    {
                        writer.Flush();
                    }
                }
#pragma warning disable CA1031 // Diagnostics must not fail the script when a host stream throws.
                catch (Exception)
#pragma warning restore CA1031
                {
                    // The host stream failed or was disposed; reference Lua ignores stderr errors.
                }

                return;
            }

            try
            {
                Console.Error.Write(text);
                if (flushAfter)
                {
                    Console.Error.Flush();
                }
            }
#pragma warning disable CA1031 // Diagnostics must not fail the script when the error stream throws.
            catch (Exception)
#pragma warning restore CA1031
            {
                // The platform error stream is unavailable; there is nowhere else to report it.
            }
        }

        private static string TranslateDiagnosticNewlines(string value)
        {
            if (
                string.IsNullOrEmpty(value)
                || Environment.NewLine == "\n"
                || value.IndexOf('\n', StringComparison.Ordinal) < 0
            )
            {
                return value;
            }

            return value.Replace("\n", Environment.NewLine, StringComparison.Ordinal);
        }
    }
}
