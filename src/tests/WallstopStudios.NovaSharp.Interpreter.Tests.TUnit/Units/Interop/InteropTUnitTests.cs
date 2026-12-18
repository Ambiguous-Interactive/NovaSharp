namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Interop
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    internal sealed class InteropTUnitTests
    {
        [global::TUnit.Core.Test]
        public async Task ConverterFromObjectCoversPrimitiveAndNullableCases()
        {
            Script script = new();

            LuaValue directNumber = LuaValue.FromObject(script, 42);
            await Assert.That(directNumber.Type).IsEqualTo(DataType.Number).ConfigureAwait(false);
            await Assert.That(directNumber.Number).IsEqualTo(42).ConfigureAwait(false);

            int? nullableHasValue = 7;
            LuaValue fromNullable = LuaValue.FromObject(script, nullableHasValue);
            await Assert.That(fromNullable.Type).IsEqualTo(DataType.Number).ConfigureAwait(false);
            await Assert.That(fromNullable.Number).IsEqualTo(7).ConfigureAwait(false);

            int? nullableNull = null;
            LuaValue fromNull = LuaValue.FromObject(script, nullableNull);
            await Assert.That(fromNull.Type).IsEqualTo(DataType.Nil).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ConverterFromObjectMarshalsDictionariesToLuaTables()
        {
            Script script = new();
            Dictionary<string, int> dictionary = new(StringComparer.Ordinal)
            {
                ["a"] = 1,
                ["b"] = 2,
            };

            LuaValue dyn = LuaValue.FromObject(script, dictionary);

            await Assert.That(dyn.Type).IsEqualTo(DataType.Table).ConfigureAwait(false);
            await Assert.That(dyn.Table.Length).IsEqualTo(0).ConfigureAwait(false);
            await Assert.That(dyn.Table.Get("a").Number).IsEqualTo(1).ConfigureAwait(false);
            await Assert.That(dyn.Table.Get("b").Number).IsEqualTo(2).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task TableArgumentsAreConvertedToClrDictionaryParameters(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version);
            LuaValue tableValue = script.DoString("return { x = 10, y = 32 }");

            IDictionary<string, int> dictionary = tableValue.Read<IDictionary<string, int>>();
            bool tried = tableValue.TryRead(out IDictionary<string, int> secondDictionary);

            await Assert
                .That(dictionary["x"] + dictionary["y"])
                .IsEqualTo(42)
                .ConfigureAwait(false);
            await Assert.That(tried).IsTrue().ConfigureAwait(false);
            await Assert.That(secondDictionary["y"]).IsEqualTo(32).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task ObjectRoundTripTableToClrObjectAndBack(LuaCompatibilityVersion version)
        {
            Script script = new(version);
            LuaValue payload = LuaValue.FromObject(
                script,
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["name"] = "nova",
                    ["role"] = "tester",
                }
            );

            IDictionary<string, string> roundTrip = payload.Read<IDictionary<string, string>>();
            roundTrip["role"] = roundTrip["role"].ToUpperInvariant();
            LuaValue tableAfterCall = LuaValue.FromObject(script, roundTrip);

            await Assert
                .That(tableAfterCall.Table.Get("name").String)
                .IsEqualTo("nova")
                .ConfigureAwait(false);
            await Assert
                .That(tableAfterCall.Table.Get("role").String)
                .IsEqualTo("TESTER")
                .ConfigureAwait(false);
        }
    }
}
