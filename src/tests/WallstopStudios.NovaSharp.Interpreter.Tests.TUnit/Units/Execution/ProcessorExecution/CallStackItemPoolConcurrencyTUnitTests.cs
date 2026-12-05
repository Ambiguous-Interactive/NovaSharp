namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Execution.ProcessorExecution
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using global::TUnit.Assertions;
    using global::TUnit.Core;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.Execution.VM;

    /// <summary>
    /// Guards the lock-free shared frame queue: concurrent rentals must never hand out the same
    /// frame twice, frames must arrive reset, and trims must keep the retained set bounded.
    /// </summary>
    [NotInParallel(nameof(SharedPoolRegistry))]
    internal sealed class CallStackItemPoolConcurrencyTUnitTests
    {
        [Test]
        public async Task ConcurrentRentalsNeverHandOutTheSameFrame()
        {
            const int Workers = 4;
            const int FramesPerWorker = 32;
            CallStackItemPool.Trim(PoolTrimLevel.Critical);

            // Seed the ring so the workers exercise concurrent dequeue, not only allocation.
            CallStackItem[] seed = new CallStackItem[CallStackItemPool.MaxPoolSize];
            for (int i = 0; i < seed.Length; i++)
            {
                seed[i] = CallStackItemPool.Rent();
            }

            for (int i = 0; i < seed.Length; i++)
            {
                CallStackItemPool.Return(seed[i]);
            }

            CallStackItem[][] rented = new CallStackItem[Workers][];
            using Barrier barrier = new(Workers);
            Task[] tasks = new Task[Workers];
            for (int worker = 0; worker < Workers; worker++)
            {
                int workerIndex = worker;
                tasks[worker] = Task.Run(() =>
                {
                    CallStackItem[] frames = new CallStackItem[FramesPerWorker];
                    barrier.SignalAndWait();
                    for (int i = 0; i < FramesPerWorker; i++)
                    {
                        CallStackItem frame = CallStackItemPool.Rent();
                        if (frame.DebugEntryPoint != 0)
                        {
                            throw new InvalidOperationException(
                                "A rented frame carried state from a previous owner."
                            );
                        }

                        frame.DebugEntryPoint = (workerIndex * FramesPerWorker) + i + 1;
                        frames[i] = frame;
                    }

                    rented[workerIndex] = frames;
                });
            }

            await Task.WhenAll(tasks).ConfigureAwait(false);

            HashSet<CallStackItem> unique = new(ReferenceEqualityComparer.Instance);
            int expectedMarker = 1;
            for (int worker = 0; worker < Workers; worker++)
            {
                for (int i = 0; i < FramesPerWorker; i++)
                {
                    CallStackItem frame = rented[worker][i];
                    await Assert
                        .That(frame.DebugEntryPoint)
                        .IsEqualTo(expectedMarker)
                        .ConfigureAwait(false);
                    await Assert.That(unique.Add(frame)).IsTrue().ConfigureAwait(false);
                    expectedMarker++;
                }
            }

            for (int worker = 0; worker < Workers; worker++)
            {
                for (int i = 0; i < FramesPerWorker; i++)
                {
                    CallStackItemPool.Return(rented[worker][i]);
                }
            }

            PoolStatistics after = CallStackItemPool.GetStatistics();
            await Assert
                .That(after.RetainedCount)
                .IsLessThanOrEqualTo(CallStackItemPool.MaxPoolSize)
                .ConfigureAwait(false);
            CallStackItemPool.Trim(PoolTrimLevel.Critical);
        }

        [Test]
        public async Task ConcurrentRentReturnWithTrimsKeepsFramesUsable()
        {
            const int Workers = 4;
            const int Iterations = 20_000;
            CallStackItemPool.Trim(PoolTrimLevel.Critical);

            Task[] workers = new Task[Workers];
            for (int worker = 0; worker < Workers; worker++)
            {
                int workerIndex = worker;
                workers[worker] = Task.Run(() =>
                {
                    for (int i = 0; i < Iterations; i++)
                    {
                        CallStackItem frame = CallStackItemPool.Rent();
                        if (frame.DebugEntryPoint != 0)
                        {
                            throw new InvalidOperationException(
                                "A rented frame carried state from a previous owner."
                            );
                        }

                        frame.DebugEntryPoint = (workerIndex * Iterations) + i + 1;
                        CallStackItemPool.Return(frame);
                    }
                });
            }

            Task allWorkers = Task.WhenAll(workers);
            while (!allWorkers.IsCompleted)
            {
                CallStackItemPool.Trim(PoolTrimLevel.Idle);
                CallStackItemPool.Trim(PoolTrimLevel.Critical);
                await Task.Delay(1).ConfigureAwait(false);
            }

            await allWorkers.ConfigureAwait(false);

            PoolStatistics after = CallStackItemPool.GetStatistics();
            await Assert
                .That(after.RetainedCount)
                .IsLessThanOrEqualTo(CallStackItemPool.MaxPoolSize)
                .ConfigureAwait(false);

            CallStackItem[] finalFrames = new CallStackItem[CallStackItemPool.MaxPoolSize];
            for (int i = 0; i < finalFrames.Length; i++)
            {
                finalFrames[i] = CallStackItemPool.Rent();
                await Assert
                    .That(finalFrames[i].DebugEntryPoint)
                    .IsEqualTo(0)
                    .ConfigureAwait(false);
            }

            for (int i = 0; i < finalFrames.Length; i++)
            {
                CallStackItemPool.Return(finalFrames[i]);
            }

            CallStackItemPool.Trim(PoolTrimLevel.Critical);
            PoolStatistics drained = CallStackItemPool.GetStatistics();
            await Assert.That(drained.RetainedCount).IsEqualTo(0).ConfigureAwait(false);
        }
    }
}
