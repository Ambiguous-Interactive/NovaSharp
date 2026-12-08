namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Utilities
{
    using System;
    using System.Text;
    using System.Threading.Tasks;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter.LuaPort.LuaStateInterop;

    internal sealed class CharPtrTUnitTests
    {
        [global::TUnit.Core.Test]
        public async Task StringViewReadsCharactersAndTerminator()
        {
            CharPtr ptr = "abc";

            await Assert.That(ptr[0]).IsEqualTo('a').ConfigureAwait(false);
            await Assert.That(ptr[1]).IsEqualTo('b').ConfigureAwait(false);
            await Assert.That(ptr[2]).IsEqualTo('c').ConfigureAwait(false);
            await Assert.That(ptr[3]).IsEqualTo('\0').ConfigureAwait(false);
            await Assert.That(ptr[100]).IsEqualTo('\0').ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task EmbeddedNulIsACharacterAndPlainToStringStopsThere()
        {
            CharPtr ptr = new("a\0bc");

            await Assert.That(ptr[1]).IsEqualTo('\0').ConfigureAwait(false);
            await Assert.That(ptr[4]).IsEqualTo('\0').ConfigureAwait(false);
            await Assert.That(ptr.ToString()).IsEqualTo("a").ConfigureAwait(false);
            await Assert.That(ptr.ToString(4)).IsEqualTo("a\0bc").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ArithmeticAndNavigationPreserveTheSource()
        {
            CharPtr buffer = "abcdef";

            CharPtr advanced = buffer + 2;
            CharPtr rewind = advanced - 1;
            CharPtr viaUnsigned = buffer + (uint)3;
            CharPtr rewindUnsigned = viaUnsigned - (uint)2;
            CharPtr view = new(buffer, 2);

            await Assert.That(advanced[0]).IsEqualTo('c').ConfigureAwait(false);
            await Assert.That(rewind[0]).IsEqualTo('b').ConfigureAwait(false);
            await Assert.That(viaUnsigned[0]).IsEqualTo('d').ConfigureAwait(false);
            await Assert.That(rewindUnsigned[0]).IsEqualTo('b').ConfigureAwait(false);
            await Assert.That(view.Next()[0]).IsEqualTo('d').ConfigureAwait(false);
            await Assert.That(view.Prev()[0]).IsEqualTo('b').ConfigureAwait(false);
            await Assert.That(view.Add(2)[0]).IsEqualTo('e').ConfigureAwait(false);
            await Assert.That(view.Sub(2)[0]).IsEqualTo('a').ConfigureAwait(false);
            await Assert.That(advanced.ToString()).IsEqualTo("cdef").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task SubtractionAndOrderingCompareIndexWithinSource()
        {
            CharPtr buffer = "abcdef";
            CharPtr head = new(buffer, 0);
            CharPtr middle = new(buffer, 3);
            CharPtr tail = new(buffer, 5);

            await Assert.That(tail - head).IsEqualTo(5).ConfigureAwait(false);
            await Assert.That(CharPtr.Subtract(middle, head)).IsEqualTo(3).ConfigureAwait(false);
            await Assert.That(head < tail).IsTrue().ConfigureAwait(false);
            await Assert.That(head <= tail).IsTrue().ConfigureAwait(false);
            await Assert.That(tail > head).IsTrue().ConfigureAwait(false);
            await Assert.That(tail >= head).IsTrue().ConfigureAwait(false);
            await Assert.That(CharPtr.Compare(head, middle)).IsLessThan(0).ConfigureAwait(false);
            await Assert.That(CharPtr.Compare(middle, middle)).IsEqualTo(0).ConfigureAwait(false);
            await Assert.That(CharPtr.Compare(middle, head)).IsGreaterThan(0).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task EqualityUsesSourceReferenceAndIndex()
        {
            CharPtr buffer = "xyz";
            CharPtr first = new(buffer, 0);
            CharPtr second = new(buffer, 0);
            CharPtr advanced = new(buffer, 1);
            CharPtr copy = new string("xyz".ToCharArray());

            await Assert.That(first == second).IsTrue().ConfigureAwait(false);
            await Assert.That(first != advanced).IsTrue().ConfigureAwait(false);
            await Assert.That(first.Equals(second)).IsTrue().ConfigureAwait(false);
            await Assert.That(first == copy).IsFalse().ConfigureAwait(false);
            await Assert.That(first == 'x').IsTrue().ConfigureAwait(false);
            await Assert.That('x' == first).IsTrue().ConfigureAwait(false);
            await Assert.That(first != 'y').IsTrue().ConfigureAwait(false);
            await Assert.That('y' != first).IsTrue().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task NullPointerHasZeroHashAndIsDistinct()
        {
            CharPtr pointer = "null";
            CharPtr nullLeft = CharPtr.Null;
            CharPtr nullRight = CharPtr.Null;

            await Assert.That(nullLeft == nullRight).IsTrue().ConfigureAwait(false);
            await Assert.That(pointer == nullLeft).IsFalse().ConfigureAwait(false);
            await Assert.That(nullRight == pointer).IsFalse().ConfigureAwait(false);
            await Assert.That(nullLeft.GetHashCode()).IsEqualTo(0).ConfigureAwait(false);
            await Assert.That(pointer.GetHashCode()).IsNotEqualTo(0).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ExplicitLengthStopsAtTheEndOfTheSource()
        {
            CharPtr sliced = new(CharPtr.FromString("abcdef"), 2);

            await Assert.That(sliced.ToString(2)).IsEqualTo("cd").ConfigureAwait(false);
            await Assert.That(sliced.ToString(100)).IsEqualTo("cdef").ConfigureAwait(false);
            await Assert.That(sliced.ToString(0)).IsEqualTo(string.Empty).ConfigureAwait(false);
            await Assert
                .That(new CharPtr("abc", 3).ToString(1))
                .IsEqualTo(string.Empty)
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task AppendToWritesTheRequestedSliceWithoutAnIntermediateString()
        {
            StringBuilder builder = new();
            CharPtr embedded = new("a\0bc");

            embedded.AppendTo(builder, 4);
            embedded.Next().AppendTo(builder, 2);

            await Assert.That(builder.ToString()).IsEqualTo("a\0bc\0b").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task AppendToClampsOverrunAndRejectsANullView()
        {
            StringBuilder builder = new();
            CharPtr view = new("abc");

            view.AppendTo(builder, 100);

            await Assert.That(builder.ToString()).IsEqualTo("abc").ConfigureAwait(false);
            Assert.Throws<InvalidOperationException>(() => CharPtr.Null.AppendTo(builder, 1));
        }

        [global::TUnit.Core.Test]
        public async Task NullViewStringifiesAsEmpty()
        {
            await Assert
                .That(CharPtr.Null.ToString())
                .IsEqualTo(string.Empty)
                .ConfigureAwait(false);
            await Assert
                .That(CharPtr.Null.ToString(3))
                .IsEqualTo(string.Empty)
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task NullInputsAndOperatorsFollowExistingContracts()
        {
            await Assert.That(CharPtr.FromString(null).IsNull).IsTrue().ConfigureAwait(false);

            ArgumentNullException stringError = Assert.Throws<ArgumentNullException>(() =>
            {
                CharPtr _ = new CharPtr((string)null);
            });
            await Assert.That(stringError.ParamName).IsEqualTo("str").ConfigureAwait(false);

            ArgumentException copyError = Assert.Throws<ArgumentException>(() =>
            {
                CharPtr _ = new CharPtr(CharPtr.Null);
            });
            await Assert.That(copyError.ParamName).IsEqualTo("ptr").ConfigureAwait(false);

            ArgumentException indexError = Assert.Throws<ArgumentException>(() =>
            {
                CharPtr _ = new CharPtr(CharPtr.Null, 0);
            });
            await Assert.That(indexError.ParamName).IsEqualTo("ptr").ConfigureAwait(false);

            Assert.Throws<NullReferenceException>(() =>
            {
                bool _ = CharPtr.Null == 'a';
            });
        }
    }
}
