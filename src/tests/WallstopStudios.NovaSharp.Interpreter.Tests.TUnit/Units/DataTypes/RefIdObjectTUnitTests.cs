namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.DataTypes
{
    using System;
    using System.Text.RegularExpressions;
    using System.Threading.Tasks;
    using global::TUnit.Assertions;
    using global::TUnit.Core;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;

    internal sealed class RefIdObjectTUnitTests
    {
        private const int MonotonicSampleCount = 10_000;

        // Pattern matches Lua-compatible format: "Sample: 0x[lowercase hex]"
        private static readonly Regex RefPattern = new(
            @"^Sample: 0x[a-f0-9]+$",
            RegexOptions.Compiled,
            TimeSpan.FromSeconds(1)
        );

        private sealed class SampleRefObject : RefIdObject { }

        /// <summary>
        /// This test samples a monotonic sequence of reference IDs.
        /// </summary>
        [Test]
        [NotInParallel]
        public async Task ReferenceIdMonotonicallyIncreases()
        {
            // Create a large sample of RefIdObjects and verify IDs are strictly increasing
            SampleRefObject[] objects = new SampleRefObject[MonotonicSampleCount];
            for (int i = 0; i < MonotonicSampleCount; i++)
            {
                objects[i] = new SampleRefObject();
            }

            // Verify all reference IDs are strictly increasing
            int violations = 0;
            for (int i = 1; i < MonotonicSampleCount; i++)
            {
                if (objects[i].ReferenceId <= objects[i - 1].ReferenceId)
                {
                    violations++;
                }
            }

            await Assert.That(violations).IsEqualTo(0).ConfigureAwait(false);

            // Verify total advancement
            await Assert
                .That(objects[MonotonicSampleCount - 1].ReferenceId)
                .IsGreaterThan(objects[0].ReferenceId)
                .ConfigureAwait(false);
        }

        [Test]
        public async Task ConcurrentAllocationKeepsReferenceIdsUnique()
        {
            const int Count = 4000;
            long[] ids = new long[Count];
            Parallel.For(0, Count, index => ids[index] = new SampleRefObject().ReferenceId);
            Array.Sort(ids);
            int duplicates = 0;
            for (int index = 1; index < ids.Length; index++)
            {
                if (ids[index] == ids[index - 1])
                {
                    duplicates++;
                }
            }

            await Assert.That(duplicates).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task FormatTypeStringAppendsHexSuffix()
        {
            SampleRefObject instance = new();

            string formatted = instance.FormatTypeString("Sample");

            await Assert.That(RefPattern.IsMatch(formatted)).IsTrue().ConfigureAwait(false);
        }
    }
}
