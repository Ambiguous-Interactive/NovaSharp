namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Descriptors
{
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Interop.BasicDescriptors;
    using WallstopStudios.NovaSharp.Interpreter.Interop.StandardDescriptors.MemberDescriptors;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    internal sealed class DynValueMemberDescriptorTUnitTests
    {
        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task DynValueMemberDescriptorReturnsStoredDynValue(
            LuaCompatibilityVersion version
        )
        {
            DynValueMemberDescriptor descriptor = new("constant", LuaValue.NewNumber(123));

            LuaValue result = descriptor.GetValue(new Script(version), obj: null);

            await Assert.That(descriptor.IsStatic).IsTrue().ConfigureAwait(false);
            await Assert.That(descriptor.Name).IsEqualTo("constant").ConfigureAwait(false);
            await Assert
                .That(descriptor.MemberAccess)
                .IsEqualTo(MemberDescriptorAccess.CanRead)
                .ConfigureAwait(false);
            await Assert.That(result.Type).IsEqualTo(DataType.Number).ConfigureAwait(false);
            await Assert.That(result.Number).IsEqualTo(123d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task DynValueMemberDescriptorMarksClrFunctionExecutable()
        {
            DynValueMemberDescriptor descriptor = new(
                "callback",
                LuaValue.NewCallback((_, _) => LuaValue.NewString("ok"), "cb")
            );

            await Assert
                .That(descriptor.MemberAccess)
                .IsEqualTo(MemberDescriptorAccess.CanRead | MemberDescriptorAccess.CanExecute)
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task DynValueMemberDescriptorSetValueThrows(LuaCompatibilityVersion version)
        {
            DynValueMemberDescriptor descriptor = new("number", LuaValue.NewNumber(1));

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                descriptor.SetValue(new Script(version), obj: null, LuaValue.NewNumber(2))
            );
            await Assert.That(exception).IsNotNull().ConfigureAwait(false);
        }
    }
}
