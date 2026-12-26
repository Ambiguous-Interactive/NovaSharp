// The indexed quicksort is adapted from PUC Lua 5.3–5.5 (src/ltablib.c).
// Copyright (C) 1994-2025 Lua.org, PUC-Rio.
// The Lua MIT notice is included in the repository LICENSE.

namespace WallstopStudios.NovaSharp.Interpreter.CoreLib
{
    using System.Runtime.CompilerServices;
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;

    internal static partial class TableModule
    {
        // Lua 5.3 and later expose reads and writes during partitioning, including through
        // comparator side effects. Keep the sequence live and the swap order observable.
        // A buffer is used only when no hook can observe the intermediate state; it runs the
        // same partition sequence so equal-value ordering still matches the live path.
        private readonly struct IndexedTableSort
        {
            private readonly LuaValue _comparator;
            private readonly LuaValue[] _buffer;

            public IndexedTableSort(in LuaValue comparator)
                : this(comparator, buffer: null) { }

            public IndexedTableSort(in LuaValue comparator, LuaValue[] buffer)
            {
                _comparator = comparator;
                _buffer = buffer;
            }

            public void Sort(in TableSequence sequence, int lower, int upper, uint pivotSeed)
            {
                while (lower < upper)
                {
                    LuaValue lowValue = Get(in sequence, lower);
                    LuaValue highValue = Get(in sequence, upper);
                    if (Less(in sequence, highValue, lowValue))
                    {
                        Swap(in sequence, lower, lowValue, upper, highValue);
                    }

                    int width = upper - lower;
                    if (width == 1)
                    {
                        return;
                    }

                    int middle = ChoosePivot(lower, upper, pivotSeed);
                    LuaValue middleValue = Get(in sequence, middle);
                    lowValue = Get(in sequence, lower);
                    if (Less(in sequence, middleValue, lowValue))
                    {
                        Swap(in sequence, middle, middleValue, lower, lowValue);
                    }
                    else
                    {
                        highValue = Get(in sequence, upper);
                        if (Less(in sequence, highValue, middleValue))
                        {
                            Swap(in sequence, middle, middleValue, upper, highValue);
                        }
                    }

                    if (width == 2)
                    {
                        return;
                    }

                    LuaValue pivot = Get(in sequence, middle);
                    Swap(in sequence, middle, pivot, upper - 1, Get(in sequence, upper - 1));
                    int partition = Partition(in sequence, lower, upper, pivot);

                    // Recurse into the smaller interval and iterate over the larger one.
                    int leftWidth = partition - lower;
                    int rightWidth = upper - partition;
                    int smallerWidth;
                    if (leftWidth < rightWidth)
                    {
                        Sort(in sequence, lower, partition - 1, pivotSeed);
                        lower = partition + 1;
                        smallerWidth = leftWidth;
                    }
                    else
                    {
                        Sort(in sequence, partition + 1, upper, pivotSeed);
                        upper = partition - 1;
                        smallerWidth = rightWidth;
                    }

                    // Vary later pivots after a highly unbalanced partition without consuming
                    // the script's random sequence or depending on a clock.
                    if ((upper - lower) / 128 > smallerWidth)
                    {
                        pivotSeed = unchecked(pivotSeed * 1664525u + 1013904223u);
                    }
                }
            }

            private static int ChoosePivot(int lower, int upper, uint seed)
            {
                int width = upper - lower;
                if (width < 100 || seed == 0)
                {
                    return lower + width / 2;
                }

                int quarter = width / 4;
                uint mixedSeed = seed ^ (uint)lower ^ (uint)upper;
                return lower + quarter + (int)(mixedSeed % (uint)(quarter * 2));
            }

            private int Partition(
                in TableSequence sequence,
                int lower,
                int upper,
                in LuaValue pivot
            )
            {
                int left = lower;
                int right = upper - 1;
                while (true)
                {
                    LuaValue leftValue = Get(in sequence, ++left);
                    while (Less(in sequence, leftValue, pivot))
                    {
                        if (left == upper - 1)
                        {
                            throw new ScriptRuntimeException("invalid order function for sorting");
                        }

                        leftValue = Get(in sequence, ++left);
                    }

                    LuaValue rightValue = Get(in sequence, --right);
                    while (Less(in sequence, pivot, rightValue))
                    {
                        if (right < left)
                        {
                            throw new ScriptRuntimeException("invalid order function for sorting");
                        }

                        rightValue = Get(in sequence, --right);
                    }

                    if (right < left)
                    {
                        Swap(in sequence, upper - 1, pivot, left, leftValue);
                        return left;
                    }

                    Swap(in sequence, left, leftValue, right, rightValue);
                }
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private bool Less(in TableSequence sequence, in LuaValue left, in LuaValue right)
            {
                if (_comparator.IsNil)
                {
                    return sequence.CompareLibraryLessThan(left, right);
                }

                return CompareWithComparator(in sequence, left, right);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private bool CompareWithComparator(
                in TableSequence sequence,
                in LuaValue left,
                in LuaValue right
            )
            {
                return IsTruthy(sequence.Script.CallLibraryCallback(_comparator, left, right));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool IsTruthy(LuaValue value)
            {
                return value.ToScalar().CastToBool();
            }

            private LuaValue Get(in TableSequence sequence, int index)
            {
                return _buffer == null ? sequence.Get(index) : _buffer[index - 1];
            }

            private void Set(in TableSequence sequence, int index, in LuaValue value)
            {
                if (_buffer == null)
                {
                    sequence.Set(index, value);
                }
                else
                {
                    _buffer[index - 1] = value;
                }
            }

            private void Swap(
                in TableSequence sequence,
                int first,
                in LuaValue firstValue,
                int second,
                in LuaValue secondValue
            )
            {
                Set(in sequence, first, secondValue);
                Set(in sequence, second, firstValue);
            }
        }
    }
}
