namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Execution
{
    using System.Threading.Tasks;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution.Scopes;

    internal sealed class BuildTimeScopeFrameTUnitTests
    {
        [global::TUnit.Core.Test]
        public async Task PopBlockThrowsWhenStackUnderflows()
        {
            BuildTimeScopeFrame frame = new(hasVarArgs: false, LuaCompatibilityVersion.Lua54);
            InternalErrorException exception = Assert.Throws<InternalErrorException>(() =>
                frame.PopBlock()
            );
            await Assert.That(exception).IsNotNull().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task PopBlockReturnsScopeBlockAfterPush()
        {
            BuildTimeScopeFrame frame = new(hasVarArgs: false, LuaCompatibilityVersion.Lua54);
            frame.PushBlock();

            RuntimeScopeBlock block = frame.PopBlock();

            await Assert.That(block).IsNotNull().ConfigureAwait(false);
            await Assert.That(block.ToInclusive).IsEqualTo(0).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task GetRuntimeFrameDataThrowsWhenBlocksAreUnbalanced()
        {
            BuildTimeScopeFrame frame = new(hasVarArgs: false, LuaCompatibilityVersion.Lua54);
            frame.PushBlock();

            InternalErrorException exception = Assert.Throws<InternalErrorException>(() =>
                frame.GetRuntimeFrameData()
            );
            await Assert.That(exception).IsNotNull().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task GetRuntimeFrameDataReturnsFrameAfterResolve()
        {
            BuildTimeScopeFrame frame = new(hasVarArgs: false, LuaCompatibilityVersion.Lua54);
            frame.ResolveLRefs();

            RuntimeScopeFrame runtimeFrame = frame.GetRuntimeFrameData();

            await Assert.That(runtimeFrame).IsNotNull().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task GetRuntimeFrameDataMarksRootClosePresence()
        {
            BuildTimeScopeFrame plain = new(hasVarArgs: false, LuaCompatibilityVersion.Lua54);
            plain.ResolveLRefs();

            RuntimeScopeFrame plainFrame = plain.GetRuntimeFrameData();

            await Assert.That(plainFrame.ToFirstBlock).IsEqualTo(-1).ConfigureAwait(false);

            BuildTimeScopeFrame closing = new(hasVarArgs: false, LuaCompatibilityVersion.Lua54);
            closing.DefineLocal("resource", SymbolRefAttributes.ToBeClosed);
            closing.ResolveLRefs();

            RuntimeScopeFrame closingFrame = closing.GetRuntimeFrameData();

            await Assert.That(closingFrame.ToFirstBlock).IsEqualTo(0).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task TryDefineLocalRenamesExistingSymbols()
        {
            BuildTimeScopeFrame frame = new(hasVarArgs: false, LuaCompatibilityVersion.Lua54);
            SymbolRef first = frame.TryDefineLocal("value");

            SymbolRef second = frame.TryDefineLocal("value");

            await Assert.That(ReferenceEquals(second, first)).IsFalse().ConfigureAwait(false);
            await Assert.That(frame.Find("value")).IsSameReferenceAs(second).ConfigureAwait(false);
        }
    }
}
