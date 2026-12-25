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
            private readonly ScriptExecutionContext _context;
            private readonly TableSequence _sequence;
            private readonly LuaValue _comparator;
            private readonly LuaValue[] _buffer;

            public IndexedTableSort(
                ScriptExecutionContext context,
                in TableSequence sequence,
                LuaValue comparator
            )
                : this(context, in sequence, comparator, buffer: null) { }

            public IndexedTableSort(
                ScriptExecutionContext context,
                in TableSequence sequence,
                LuaValue comparator,
                LuaValue[] buffer
            )
            {
                _context = context;
                _sequence = sequence;
                _comparator = comparator;
                _buffer = buffer;
            }

            public void Sort(int lower, int upper, uint pivotSeed)
            {
                while (lower < upper)
                {
                    LuaValue lowValue = Get(lower);
                    LuaValue highValue = Get(upper);
                    if (Less(highValue, lowValue))
                    {
                        Swap(lower, lowValue, upper, highValue);
                    }

                    int width = upper - lower;
                    if (width == 1)
                    {
                        return;
                    }

                    int middle = ChoosePivot(lower, upper, pivotSeed);
                    LuaValue middleValue = Get(middle);
                    lowValue = Get(lower);
                    if (Less(middleValue, lowValue))
                    {
                        Swap(middle, middleValue, lower, lowValue);
                    }
                    else
                    {
                        highValue = Get(upper);
                        if (Less(highValue, middleValue))
                        {
                            Swap(middle, middleValue, upper, highValue);
                        }
                    }

                    if (width == 2)
                    {
                        return;
                    }

                    LuaValue pivot = Get(middle);
                    Swap(middle, pivot, upper - 1, Get(upper - 1));
                    int partition = Partition(lower, upper, pivot);

                    // Recurse into the smaller interval and iterate over the larger one.
                    int leftWidth = partition - lower;
                    int rightWidth = upper - partition;
                    int smallerWidth;
                    if (leftWidth < rightWidth)
                    {
                        Sort(lower, partition - 1, pivotSeed);
                        lower = partition + 1;
                        smallerWidth = leftWidth;
                    }
                    else
                    {
                        Sort(partition + 1, upper, pivotSeed);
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

            private int Partition(int lower, int upper, LuaValue pivot)
            {
                int left = lower;
                int right = upper - 1;
                while (true)
                {
                    LuaValue leftValue = Get(++left);
                    while (Less(leftValue, pivot))
                    {
                        if (left == upper - 1)
                        {
                            throw new ScriptRuntimeException("invalid order function for sorting");
                        }

                        leftValue = Get(++left);
                    }

                    LuaValue rightValue = Get(--right);
                    while (Less(pivot, rightValue))
                    {
                        if (right < left)
                        {
                            throw new ScriptRuntimeException("invalid order function for sorting");
                        }

                        rightValue = Get(--right);
                    }

                    if (right < left)
                    {
                        Swap(upper - 1, pivot, left, leftValue);
                        return left;
                    }

                    Swap(left, leftValue, right, rightValue);
                }
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private bool Less(LuaValue left, LuaValue right)
            {
                if (_comparator.IsNil)
                {
                    return _context.CompareLibraryLessThan(left, right);
                }

                return CompareWithComparator(left, right);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private bool CompareWithComparator(LuaValue left, LuaValue right)
            {
                return _context
                    .Script.CallLibraryCallback(_comparator, left, right)
                    .ToScalar()
                    .CastToBool();
            }

            private LuaValue Get(int index)
            {
                return _buffer == null ? _sequence.Get(index) : _buffer[index - 1];
            }

            private void Set(int index, LuaValue value)
            {
                if (_buffer == null)
                {
                    _sequence.Set(index, value);
                }
                else
                {
                    _buffer[index - 1] = value;
                }
            }

            private void Swap(int first, LuaValue firstValue, int second, LuaValue secondValue)
            {
                Set(first, secondValue);
                Set(second, firstValue);
            }
        }
    }
}
