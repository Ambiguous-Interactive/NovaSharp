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
            private readonly LuaValue[] _buffer;

            public IndexedTableSort(LuaValue[] buffer)
            {
                _buffer = buffer;
            }

            public void Sort(
                in TableSequence sequence,
                in LuaValue comparator,
                int lower,
                int upper,
                uint pivotSeed
            )
            {
                while (lower < upper)
                {
                    Get(in sequence, lower, out LuaValue lowValue);
                    Get(in sequence, upper, out LuaValue highValue);
                    if (Less(in sequence, in comparator, highValue, lowValue))
                    {
                        Swap(in sequence, lower, lowValue, upper, highValue);
                    }

                    int width = upper - lower;
                    if (width == 1)
                    {
                        return;
                    }

                    int middle = ChoosePivot(lower, upper, pivotSeed);
                    Get(in sequence, middle, out LuaValue middleValue);
                    Get(in sequence, lower, out lowValue);
                    if (Less(in sequence, in comparator, middleValue, lowValue))
                    {
                        Swap(in sequence, middle, middleValue, lower, lowValue);
                    }
                    else
                    {
                        Get(in sequence, upper, out highValue);
                        if (Less(in sequence, in comparator, highValue, middleValue))
                        {
                            Swap(in sequence, middle, middleValue, upper, highValue);
                        }
                    }

                    if (width == 2)
                    {
                        return;
                    }

                    Get(in sequence, middle, out LuaValue pivot);
                    Get(in sequence, upper - 1, out highValue);
                    Swap(in sequence, middle, pivot, upper - 1, highValue);
                    int partition = Partition(in sequence, in comparator, lower, upper, pivot);

                    // Recurse into the smaller interval and iterate over the larger one.
                    int leftWidth = partition - lower;
                    int rightWidth = upper - partition;
                    int smallerWidth;
                    if (leftWidth < rightWidth)
                    {
                        Sort(in sequence, in comparator, lower, partition - 1, pivotSeed);
                        lower = partition + 1;
                        smallerWidth = leftWidth;
                    }
                    else
                    {
                        Sort(in sequence, in comparator, partition + 1, upper, pivotSeed);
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
                in LuaValue comparator,
                int lower,
                int upper,
                in LuaValue pivot
            )
            {
                int left = lower;
                int right = upper - 1;
                while (true)
                {
                    Get(in sequence, ++left, out LuaValue leftValue);
                    while (Less(in sequence, in comparator, leftValue, pivot))
                    {
                        if (left == upper - 1)
                        {
                            throw new ScriptRuntimeException("invalid order function for sorting");
                        }

                        Get(in sequence, ++left, out leftValue);
                    }

                    Get(in sequence, --right, out LuaValue rightValue);
                    while (Less(in sequence, in comparator, pivot, rightValue))
                    {
                        if (right < left)
                        {
                            throw new ScriptRuntimeException("invalid order function for sorting");
                        }

                        Get(in sequence, --right, out rightValue);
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
            private static bool Less(
                in TableSequence sequence,
                in LuaValue comparator,
                in LuaValue left,
                in LuaValue right
            )
            {
                if (comparator.IsNil)
                {
                    return sequence.CompareLibraryLessThan(left, right);
                }

                return CompareWithComparator(in sequence, in comparator, left, right);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool CompareWithComparator(
                in TableSequence sequence,
                in LuaValue comparator,
                in LuaValue left,
                in LuaValue right
            )
            {
                return IsTruthy(sequence.Script.CallLibraryCallback(comparator, left, right));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool IsTruthy(LuaValue value)
            {
                return value.ToScalar().CastToBool();
            }

            private void Get(in TableSequence sequence, int index, out LuaValue value)
            {
                if (_buffer == null)
                {
                    sequence.Get(index, out value);
                }
                else
                {
                    value = _buffer[index - 1];
                }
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
