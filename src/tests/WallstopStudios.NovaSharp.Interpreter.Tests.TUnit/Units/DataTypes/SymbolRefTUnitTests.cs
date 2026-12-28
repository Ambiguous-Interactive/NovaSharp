namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.DataTypes
{
    using System.Collections.Generic;
    using System.IO;
    using System.Threading.Tasks;
    using global::TUnit.Assertions;
    using NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;

    internal sealed class SymbolRefTUnitTests
    {
        [global::TUnit.Core.Test]
        public async Task GlobalSymbolSerializationRoundtrips()
        {
            SymbolRef original = SymbolRef.Global("foo", SymbolRef.DefaultEnv);
            using MemoryStream stream = new();
            using BinaryWriter writer = new(stream);

            original.WriteBinary(writer);
            original.WriteBinaryEnv(
                writer,
                new Dictionary<SymbolRef, int> { [SymbolRef.DefaultEnv] = 0, [original] = 1 }
            );

            writer.Flush();
            stream.Position = 0;

            using BinaryReader reader = new(stream);
            SymbolRef restored = SymbolRef.ReadBinary(reader);
            restored.ReadBinaryEnv(reader, new[] { SymbolRef.DefaultEnv, restored });

            await Assert.That(restored.Type).IsEqualTo(SymbolRefType.Global).ConfigureAwait(false);
            await Assert.That(restored.Name).IsEqualTo("foo").ConfigureAwait(false);
            await Assert
                .That(restored.Environment)
                .IsEqualTo(SymbolRef.DefaultEnv)
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task LocalSymbolPreservesIndexAndName()
        {
            SymbolRef original = SymbolRef.Local("bar", 3);

            using MemoryStream stream = new();
            using BinaryWriter writer = new(stream);

            original.WriteBinary(writer);
            original.WriteBinaryEnv(writer, new Dictionary<SymbolRef, int>());
            writer.Flush();
            stream.Position = 0;

            using BinaryReader reader = new(stream);
            SymbolRef restored = SymbolRef.ReadBinary(reader);
            restored.ReadBinaryEnv(reader, new SymbolRef[] { restored });

            await Assert.That(restored.Type).IsEqualTo(SymbolRefType.Local).ConfigureAwait(false);
            await Assert.That(restored.Index).IsEqualTo(3).ConfigureAwait(false);
            await Assert.That(restored.Name).IsEqualTo("bar").ConfigureAwait(false);
            await Assert.That(restored.Environment).IsNull().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task LocalSymbolExposesConstAndToBeClosedFlags()
        {
            SymbolRef symbol = SymbolRef.Local(
                "constClose",
                7,
                SymbolRefAttributes.Const | SymbolRefAttributes.ToBeClosed
            );

            await Assert.That(symbol.IsConst).IsTrue().ConfigureAwait(false);
            await Assert.That(symbol.IsToBeClosed).IsTrue().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ToStringReflectsSymbolType()
        {
            SymbolRef env = SymbolRef.DefaultEnv;
            SymbolRef global = SymbolRef.Global("foo", env);
            SymbolRef local = SymbolRef.Local("bar", 2);

            await Assert.That(env.ToString()).IsEqualTo("(default _ENV)").ConfigureAwait(false);
            await Assert.That(global.ToString()).Contains("foo").ConfigureAwait(false);
            await Assert.That(local.ToString()).Contains("bar").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task UpValueSymbolSerializationRetainsIndex()
        {
            SymbolRef original = SymbolRef.UpValue("baz", 5);

            using MemoryStream stream = new();
            using BinaryWriter writer = new(stream);

            original.WriteBinary(writer);
            original.WriteBinaryEnv(writer, new Dictionary<SymbolRef, int>());
            writer.Flush();
            stream.Position = 0;

            using BinaryReader reader = new(stream);
            SymbolRef restored = SymbolRef.ReadBinary(reader);
            restored.ReadBinaryEnv(reader, new SymbolRef[] { restored });

            await Assert.That(restored.Type).IsEqualTo(SymbolRefType.UpValue).ConfigureAwait(false);
            await Assert.That(restored.Index).IsEqualTo(5).ConfigureAwait(false);
            await Assert.That(restored.Name).IsEqualTo("baz").ConfigureAwait(false);
            await Assert.That(restored.Environment).IsNull().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task VarArgsFlagSurvivesSerializationAndNameUpdates()
        {
            SymbolRef localVarArgs = SymbolRef.Local(WellKnownSymbols.VARARGS, 1);
            SymbolRef upValueVarArgs = SymbolRef.UpValue(WellKnownSymbols.VARARGS, 2);
            SymbolRef globalVarArgs = SymbolRef.Global(
                WellKnownSymbols.VARARGS,
                SymbolRef.DefaultEnv
            );
            SymbolRef regular = SymbolRef.Local("value", 3);

            await Assert.That(localVarArgs.IsVarArgs).IsTrue().ConfigureAwait(false);
            await Assert.That(upValueVarArgs.IsVarArgs).IsTrue().ConfigureAwait(false);
            await Assert.That(globalVarArgs.IsVarArgs).IsTrue().ConfigureAwait(false);
            await Assert.That(regular.IsVarArgs).IsFalse().ConfigureAwait(false);

            using MemoryStream stream = new();
            using BinaryWriter writer = new(stream);
            localVarArgs.WriteBinary(writer);
            localVarArgs.WriteBinaryEnv(writer, new Dictionary<SymbolRef, int>());
            writer.Flush();
            stream.Position = 0;

            using BinaryReader reader = new(stream);
            SymbolRef restored = SymbolRef.ReadBinary(reader);
            await Assert.That(restored.IsVarArgs).IsTrue().ConfigureAwait(false);

            regular.NameValue = WellKnownSymbols.VARARGS;
            await Assert.That(regular.IsVarArgs).IsTrue().ConfigureAwait(false);
            regular.NameValue = "renamed";
            await Assert.That(regular.IsVarArgs).IsFalse().ConfigureAwait(false);
        }
    }
}
