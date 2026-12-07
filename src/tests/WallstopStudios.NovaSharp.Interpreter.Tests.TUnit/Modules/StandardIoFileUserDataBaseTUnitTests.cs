namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Modules
{
    using System;
    using System.IO;
    using System.Text;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.CoreLib.IO;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Interpreter.Tests.Units;

    [PlatformDetectorIsolation]
    internal sealed class StandardIoFileUserDataBaseTUnitTests
    {
        [global::TUnit.Core.Test]
        public async Task CreateInputStreamSupportsLineReads()
        {
            using MemoryStream stream = new();
            using StreamWriter seed = new(stream, new UTF8Encoding(false), 1024, leaveOpen: true);
            await seed.WriteLineAsync("first").ConfigureAwait(false);
            await seed.FlushAsync().ConfigureAwait(false);

            stream.Position = 0;

            StandardIoFileUserDataBase file = StandardIoFileUserDataBase.CreateInputStream(stream);
            ScriptExecutionContext context = CreateExecutionContext();

            LuaValue firstLine = file.Read(
                context,
                new CallbackArgumentsView(TestHelpers.CreateArguments()),
                0
            );
            LuaValue eof = file.Read(
                context,
                new CallbackArgumentsView(TestHelpers.CreateArguments()),
                0
            );

            await Assert.That(firstLine.String).IsEqualTo("first");
            await Assert.That(eof.IsNil).IsTrue();
        }

        [global::TUnit.Core.Test]
        public async Task CloseReturnsErrorTupleAndLeavesStreamWritable()
        {
            using MemoryStream stream = new();
            StandardIoFileUserDataBase file = StandardIoFileUserDataBase.CreateOutputStream(stream);
            ScriptExecutionContext context = CreateExecutionContext();

            LuaValue closeResult = file.Close();

            await Assert.That(closeResult.Type).IsEqualTo(DataType.Tuple);
            await Assert.That(closeResult.Tuple[0].IsNil).IsTrue();
            await Assert.That(closeResult.Tuple[1].String).Contains("cannot close standard file");
            await Assert.That(closeResult.Tuple[2].Number).IsEqualTo(-1);

            LuaValue handle = FileUserDataDescriptor.CreateValue(context.Script, file);
            LuaValue writeResult = file.Write(
                context,
                new CallbackArgumentsView(
                    TestHelpers.CreateArguments(LuaValue.NewString("payload"))
                ),
                0,
                handle
            );

            await Assert.That(writeResult).IsEqualTo(handle);
            await Assert.That(file.Flush()).IsTrue();

            stream.Position = 0;
            using StreamReader reader = new(
                stream,
                Encoding.UTF8,
                detectEncodingFromByteOrderMarks: true,
                leaveOpen: true
            );
            string contents = await reader.ReadToEndAsync().ConfigureAwait(false);
            await Assert.That(contents.EndsWith("payload", StringComparison.Ordinal)).IsTrue();
        }

        private static ScriptExecutionContext CreateExecutionContext()
        {
            Script script = new(CoreModulePresets.Complete);
            return TestHelpers.CreateExecutionContext(script);
        }
    }
}
