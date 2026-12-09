namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Modules
{
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter.LuaPort.LuaStateInterop;
    using static NovaSharp.Interpreter.LuaPort.LuaStateInterop.LuaBase;

    internal sealed class LuaBaseTUnitTests
    {
        [global::TUnit.Core.Test]
        public async Task LuaCLibraryPrimitivesMirrorDotNetExpectations()
        {
            CharPtr abc = new("abc");
            CharPtr abd = new("abd");

            await Assert.That(MemoryCompare(abc, abd, 2)).IsEqualTo(0);
            await Assert.That(MemoryCompare(abc, abd, 3)).IsLessThan(0);
            await Assert.That(MemoryCompare(abd, abc, 3)).IsGreaterThan(0);

            CharPtr memSource = new("hello");
            CharPtr firstL = MemoryFindCharacter(memSource, 'l', 5);
            await Assert.That(firstL.ToString()).IsEqualTo("llo");
            await Assert.That(MemoryFindCharacter(memSource, 'z', 5).IsNull).IsTrue();

            CharPtr strpbrk = StringFindAny(new CharPtr("abcdef"), new CharPtr("xyde"));
            await Assert.That(strpbrk.ToString()).IsEqualTo("def");

            await Assert.That(IsAlpha('A')).IsTrue();
            await Assert.That(IsAlpha((int)'A')).IsTrue();
            await Assert.That(IsControl('\n')).IsTrue();
            await Assert.That(IsControl((int)'\n')).IsTrue();
            await Assert.That(IsDigit('7')).IsTrue();
            await Assert.That(IsDigit((int)'7')).IsTrue();
            await Assert.That(IsLower('q')).IsTrue();
            await Assert.That(IsLower((int)'q')).IsTrue();
            await Assert.That(IsPunctuation('!')).IsTrue();
            await Assert.That(IsPunctuation((int)'!')).IsTrue();
            await Assert.That(IsSpace(' ')).IsTrue();
            await Assert.That(IsSpace((int)'\t')).IsTrue();
            await Assert.That(IsUpper('Q')).IsTrue();
            await Assert.That(IsUpper((int)'Q')).IsTrue();
            await Assert.That(IsAlphanumeric('9')).IsTrue();
            await Assert.That(IsAlphanumeric((int)'9')).IsTrue();
            await Assert.That(IsGraphical('A')).IsTrue();
            await Assert.That(IsGraphical((int)'A')).IsTrue();
            await Assert.That(IsHexDigit('F')).IsTrue();
            await Assert.That(IsHexDigit('G')).IsFalse();

            await Assert.That(ToLower('X')).IsEqualTo('x');
            await Assert.That(ToLower((int)'Y')).IsEqualTo('y');
            await Assert.That(ToUpper('m')).IsEqualTo('M');
            await Assert.That(ToUpper((int)'n')).IsEqualTo('N');
        }
    }
}
