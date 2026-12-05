namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.TestInfrastructure
{
    using System;
    using System.IO;

#pragma warning disable TUnit0055 // Console redirection is the behavior under test; the coordinator serializes and restores readers.
    internal sealed class ConsoleRedirectionScope : IDisposable
    {
        private readonly TextWriter _originalOut;
        private readonly TextReader _originalIn;
        private readonly TextReader _inputReader;

        public ConsoleRedirectionScope(string input = null)
        {
            // Console.Out is process-global; parallel tests and leftover background work can
            // still write to the redirected writer even though scopes are serialized.
            // ThreadSafeStringWriter prevents StringWriter's StringBuilder corruption.
            Writer = new ThreadSafeStringWriter();
            _originalOut = Console.Out;
            _originalIn = Console.In;

            Console.SetOut(Writer);

            if (input != null)
            {
                _inputReader = new StringReader(input);
                Console.SetIn(_inputReader);
            }
            else
            {
                _inputReader = null;
            }
        }

        public ThreadSafeStringWriter Writer { get; }

        public void Dispose()
        {
            Console.SetOut(_originalOut);
            Console.SetIn(_originalIn);
            _inputReader?.Dispose();
        }
    }
#pragma warning restore TUnit0055
}
