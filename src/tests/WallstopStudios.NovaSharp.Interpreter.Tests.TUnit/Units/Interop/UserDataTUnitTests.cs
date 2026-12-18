namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Interop
{
    using System;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.CoreLib.IO;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Interop;
    using WallstopStudios.NovaSharp.Interpreter.Interop.PredefinedUserData;
    using WallstopStudios.NovaSharp.Interpreter.Interop.StandardDescriptors;
    using WallstopStudios.NovaSharp.Interpreter.Modules;

    internal sealed class UserDataTUnitTests
    {
        [global::TUnit.Core.Test]
        public async Task RuntimeUserDataUsesRuntimeDescriptors()
        {
            Script script = new(CoreModulePresets.Complete);
            LuaValue values = script.DoString(
                "return io.tmpfile(), dynamic.prepare('1 + 1'), json.null()"
            );
            LuaValue iterator = EnumerableWrapper.ConvertTable(new Table(script)).Tuple[0];

            await Assert
                .That(values.Tuple[0].UserData.Descriptor)
                .IsSameReferenceAs(FileUserDataDescriptor.Instance)
                .ConfigureAwait(false);
            await Assert
                .That(values.Tuple[1].UserData.Descriptor)
                .IsTypeOf<OpaqueUserDataDescriptor>()
                .ConfigureAwait(false);
            await Assert
                .That(values.Tuple[2].UserData.Descriptor)
                .IsTypeOf<OpaqueUserDataDescriptor>()
                .ConfigureAwait(false);
            await Assert
                .That(iterator.UserData.Descriptor)
                .IsTypeOf<AutoDescribingUserDataDescriptor>()
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task CreateUsesExplicitDescriptorWhenProvided()
        {
            CustomHostDescriptor descriptor = new();
            CustomDescriptorHost host = new("explicit");

            LuaValue dynValue = UserData.Create(host, descriptor);

            await Assert.That(dynValue.Type).IsEqualTo(DataType.UserData).ConfigureAwait(false);
            await Assert
                .That(dynValue.UserData.Descriptor)
                .IsSameReferenceAs(descriptor)
                .ConfigureAwait(false);
            await Assert.That(dynValue.UserData.Object).IsEqualTo(host).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task CreateStaticReturnsNullWhenDescriptorMissing()
        {
            LuaValue? result = UserData.CreateStatic((IUserDataDescriptor)null);
            bool created = UserData.TryCreateStatic(
                (IUserDataDescriptor)null,
                out LuaValue missing
            );
            await Assert.That(result).IsNull().ConfigureAwait(false);
            await Assert.That(created).IsFalse().ConfigureAwait(false);
            await Assert.That(missing.IsNil).IsTrue().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task UserDataEqualityUsesObjectEquals()
        {
            CustomHostDescriptor descriptor = new();
            LuaValue left = UserData.Create(new EqualityHost("value"), descriptor);
            LuaValue right = UserData.Create(new EqualityHost("value"), descriptor);

            await Assert.That(left.Equals(right)).IsTrue().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task EqualUserDataValuesHaveEqualHashCodes()
        {
            CustomHostDescriptor descriptor = new();
            LuaValue left = UserData.Create(new EqualityHost("value"), descriptor);
            LuaValue right = UserData.Create(new EqualityHost("value"), descriptor);

            await Assert.That(left.Equals(right)).IsTrue().ConfigureAwait(false);
            await Assert
                .That(left.GetHashCode())
                .IsEqualTo(right.GetHashCode())
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task UserDataHashCodeCapturesHostHashLazily()
        {
            CustomHostDescriptor descriptor = new();
            CountingHashHost host = new();
            LuaValue value = UserData.Create(host, descriptor);

            await Assert.That(host.GetHashCodeCalls).IsEqualTo(0).ConfigureAwait(false);

            _ = value.GetHashCode();
            await Assert.That(host.GetHashCodeCalls).IsEqualTo(1).ConfigureAwait(false);

            _ = value.GetHashCode();
            await Assert.That(host.GetHashCodeCalls).IsEqualTo(1).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task UserDataEqualityRequiresMatchingDescriptors()
        {
            CustomHostDescriptor descriptorA = new();
            CustomHostDescriptor descriptorB = new();
            CustomDescriptorHost host = new("descriptor");

            LuaValue left = UserData.Create(host, descriptorA);
            LuaValue right = UserData.Create(host, descriptorB);

            await Assert.That(left.Equals(right)).IsFalse().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task StaticUserDataWithMatchingDescriptorsAreEqual()
        {
            CustomHostDescriptor descriptor = new();
            LuaValue left = UserData.CreateStatic(descriptor).Value;
            LuaValue right = UserData.CreateStatic(descriptor).Value;

            await Assert.That(left.Equals(right)).IsTrue().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task EqualStaticUserDataValuesHaveEqualHashCodes()
        {
            CustomHostDescriptor descriptor = new();
            LuaValue left = UserData.CreateStatic(descriptor).Value;
            LuaValue right = UserData.CreateStatic(descriptor).Value;

            await Assert.That(left.Equals(right)).IsTrue().ConfigureAwait(false);
            await Assert
                .That(left.GetHashCode())
                .IsEqualTo(right.GetHashCode())
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task UserDataInequalityWhenOnlyOneObjectNull()
        {
            CustomHostDescriptor descriptor = new();
            CustomDescriptorHost host = new("descriptor");

            LuaValue left = UserData.Create(host, descriptor);
            LuaValue right = UserData.CreateStatic(descriptor).Value;

            await Assert.That(left.Equals(right)).IsFalse().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ScriptAwareCreateOwnsUserDataAndValidatesUserValueOwnership()
        {
            Script owner = new();
            LuaValue value = UserData.Create(
                owner,
                new CustomDescriptorHost("owned"),
                new CustomHostDescriptor()
            );

            value.UserData.UserValue = LuaValue.NewTable(owner);

            await Assert
                .That(value.UserData.OwnerScript)
                .IsSameReferenceAs(owner)
                .ConfigureAwait(false);
            await Assert
                .That(() => value.UserData.UserValue = LuaValue.NewTable(new Script()))
                .Throws<ScriptRuntimeException>()
                .ConfigureAwait(false);
        }
    }

    internal sealed class CustomDescriptorHost
    {
        public CustomDescriptorHost(string name)
        {
            Name = name;
        }

        public string Name { get; }

        public override string ToString()
        {
            return $"Host:{Name}";
        }
    }

    internal sealed class EqualityHost
    {
        public EqualityHost(string label)
        {
            Label = label;
        }

        public string Label { get; }

        public override bool Equals(object obj)
        {
            return obj is EqualityHost other
                && string.Equals(Label, other.Label, StringComparison.Ordinal);
        }

        public override int GetHashCode()
        {
            return Label?.GetHashCode(StringComparison.Ordinal) ?? 0;
        }
    }

    internal sealed class CountingHashHost
    {
        public int GetHashCodeCalls { get; private set; }

        public override int GetHashCode()
        {
            ++GetHashCodeCalls;
            return 137;
        }
    }

    internal sealed class CustomHostDescriptor : IUserDataDescriptor
    {
        public CustomHostDescriptor(string identifier = null)
        {
            Identifier = identifier;
        }

        public string Identifier { get; }

        public string Name => "CustomDescriptorHost";

        public Type Type => typeof(CustomDescriptorHost);

        public bool TryIndex(
            Script script,
            object obj,
            LuaValue index,
            bool isDirectIndexing,
            out LuaValue value
        )
        {
            value = LuaValue.NewString("indexed");
            return true;
        }

        public bool SetIndex(
            Script script,
            object obj,
            LuaValue index,
            LuaValue value,
            bool isDirectIndexing
        )
        {
            return true;
        }

        public string AsString(object obj)
        {
            return $"custom:{obj}";
        }

        public bool TryMetaIndex(Script script, object obj, string metaname, out LuaValue value)
        {
            value = LuaValue.Nil;
            return true;
        }

        public bool IsTypeCompatible(Type type, object obj)
        {
            return type.IsInstanceOfType(obj);
        }
    }
}
