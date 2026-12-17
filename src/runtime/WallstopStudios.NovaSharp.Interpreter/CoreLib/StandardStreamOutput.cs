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
            WriteCore(script, text, flushPrompt: false);
        }

        /// <summary>
        /// Writes an interactive prompt to standard error and flushes it so the prompt is visible
        /// before the engine waits for input. Earlier buffered writes keep their order.
        /// </summary>
        /// <param name="script">Script whose standard error stream receives the prompt.</param>
        /// <param name="prompt">Prompt text to write.</param>
        internal static void WritePrompt(Script script, string prompt)
        {
            WriteCore(script, prompt, flushPrompt: true);
        }

        /// <summary>
        /// Writes one line to the script's standard error stream.
        /// </summary>
        /// <param name="script">Script whose standard error stream receives the line.</param>
        /// <param name="line">Line text without its terminator.</param>
        internal static void WriteLine(Script script, string line)
        {
            Write(script, (line ?? string.Empty) + Environment.NewLine);
        }

        private static void WriteCore(Script script, string text, bool flushPrompt)
        {
            if (script == null)
            {
                throw new ArgumentNullException(nameof(script));
            }

            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            script.ReleaseDeferredValueStackSlots();
            StreamFileUserDataBase stderrFile = IoModule.GetStandardErrorFile(script);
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
                catch (Exception ex) when (ex is NotImplementedException or NotSupportedException)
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
                }
                catch (Exception ex) when (IsRecoverableDiagnosticStreamException(ex))
                {
                    // The host stream failed or was disposed; reference Lua ignores stderr errors.
                }

                return;
            }

            try
            {
                Console.Error.Write(text);
            }
            catch (Exception ex) when (IsRecoverableDiagnosticStreamException(ex))
            {
                // The platform error stream is unavailable; there is nowhere else to report it.
            }
        }

        private static bool IsRecoverableDiagnosticStreamException(Exception exception)
        {
            return exception
                is IOException
                    or ObjectDisposedException
                    or NotSupportedException
                    or UnauthorizedAccessException
                    or ArgumentException;
        }
    }
}
