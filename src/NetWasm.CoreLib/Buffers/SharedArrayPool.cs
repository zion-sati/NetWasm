// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/Buffers/SharedArrayPool.cs
// NetWasm: SharedArrayPoolStatics takes upstream's defaults instead of reading the two
// DOTNET_SYSTEM_BUFFERS_SHAREDARRAYPOOL_* environment variables, so a program that uses the pool reads no environment.
// NetWasm: the one thread's local buckets are a field rather than a ConditionalWeakTable of every thread's.
// NetWasm: the trim callback, which reads the monotonic clock, is registered only in a world that imports
// wasi:clocks/monotonic-clock; in one without it (a custom WIT world, a plain core module) the pool keeps what it caches.
// NetWasm: every instantiation registers the one SharedArrayPoolTrimCallback.Trim rather than its own lambda, so the trim
// adds one target to the dispatch of every delegate a Func<object, bool> converts to (Func<Product, bool> included,
// through variance), not one per element type the program pools.
// NetWasm: Rent casts the arrays it takes from the buckets to T[] where upstream uses Unsafe.As<T[]>, so the compiler's
// receiver flow sees each is a T[] (it cannot follow the buckets' Array slots).

using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;

namespace System.Buffers
{
    /// <summary>
    /// Provides an ArrayPool implementation meant to be used as the singleton returned from ArrayPool.Shared.
    /// </summary>
    /// <remarks>
    /// The implementation uses a tiered caching scheme, with a small per-thread cache for each array size, followed
    /// by a cache per array size shared by all threads, split into per-core stacks meant to be used by threads
    /// running on that core.  Locks are used to protect each per-core stack, because a thread can migrate after
    /// checking its processor number, because multiple threads could interleave on the same core, and because
    /// a thread is allowed to check other core's buckets if its core's bucket is empty/full.
    /// </remarks>
    internal sealed partial class SharedArrayPool<T> : ArrayPool<T>, ISharedArrayPoolTrim
    {
        /// <summary>The number of buckets (array sizes) in the pool, one for each array length, starting from length 16.</summary>
        private const int NumBuckets = 27; // Utilities.SelectBucketIndex(1024 * 1024 * 1024 + 1)

        /// <summary>A per-thread array of arrays, to cache one array per array size per thread.</summary>
        [ThreadStatic]
        private static SharedArrayPoolThreadLocalArray[]? t_tlsBuckets;
        /// <summary>Used to keep track of all thread local buckets for trimming if needed.</summary>
        // NetWasm: one thread, so its buckets in a field rather than a ConditionalWeakTable of every thread's (threading).
        private SharedArrayPoolThreadLocalArray[]? _allTlsBuckets;
        /// <summary>
        /// An array of per-core partitions. The slots are lazily initialized to avoid creating
        /// lots of overhead for unused array sizes.
        /// </summary>
        private readonly SharedArrayPoolPartitions?[] _buckets = new SharedArrayPoolPartitions[NumBuckets];
        /// <summary>Whether the callback to trim arrays in response to memory pressure has been created.</summary>
        private bool _trimCallbackCreated;

        /// <summary>Allocate a new <see cref="SharedArrayPoolPartitions"/> and try to store it into the <see cref="_buckets"/> array.</summary>
        private SharedArrayPoolPartitions CreatePerCorePartitions(int bucketIndex)
        {
            var inst = new SharedArrayPoolPartitions();
            return Interlocked.CompareExchange(ref _buckets[bucketIndex], inst, null) ?? inst;
        }

        /// <summary>Gets an ID for the pool to use with events.</summary>
        private int Id => GetHashCode();

        [MethodImpl(MethodImplOptions.NoInlining)]
        public override T[] Rent(int minimumLength)
        {
            ArrayPoolEventSource log = ArrayPoolEventSource.Log;
            T[]? buffer;

            // Get the bucket number for the array length. The result may be out of range of buckets,
            // either for too large a value or for 0 and negative values.
            int bucketIndex = Utilities.SelectBucketIndex(minimumLength);

            // First, try to get an array from TLS if possible.
            SharedArrayPoolThreadLocalArray[]? tlsBuckets = t_tlsBuckets;
            if (tlsBuckets is not null && (uint)bucketIndex < (uint)tlsBuckets.Length)
            {
                // NetWasm: a cast where upstream has Unsafe.As<T[]>. The slots hold every T's arrays, and the cast lets the
                // compiler's receiver flow see that this one is a T[]; with Unsafe.As it views each array the slots may
                // hold as a T[], costing precision and size in every program that rents. The cast always passes here.
                buffer = (T[]?)tlsBuckets[bucketIndex].Array;
                if (buffer is not null)
                {
                    tlsBuckets[bucketIndex].Array = null;
                    if (log.IsEnabled())
                    {
                        log.BufferRented(buffer.GetHashCode(), buffer.Length, Id, bucketIndex);
                    }
                    return buffer;
                }
            }

            // Next, try to get an array from one of the partitions.
            SharedArrayPoolPartitions?[] perCoreBuckets = _buckets;
            if ((uint)bucketIndex < (uint)perCoreBuckets.Length)
            {
                SharedArrayPoolPartitions? b = perCoreBuckets[bucketIndex];
                if (b is not null)
                {
                    // NetWasm: a cast where upstream has Unsafe.As<T[]>, as above: the partitions store their arrays as
                    // Array, which the compiler's receiver flow cannot follow to the T[] each one is.
                    buffer = (T[]?)b.TryPop();
                    if (buffer is not null)
                    {
                        if (log.IsEnabled())
                        {
                            log.BufferRented(buffer.GetHashCode(), buffer.Length, Id, bucketIndex);
                        }
                        return buffer;
                    }
                }

                // No buffer available.  Ensure the length we'll allocate matches that of a bucket
                // so we can later return it.
                minimumLength = Utilities.GetMaxSizeForBucket(bucketIndex);
            }
            else if (minimumLength == 0)
            {
                // We allow requesting zero-length arrays (even though pooling such an array isn't valuable)
                // as it's a valid length array, and we want the pool to be usable in general instead of using
                // `new`, even for computed lengths. But, there's no need to log the empty array.  Our pool is
                // effectively infinite for empty arrays and we'll never allocate for rents and never store for returns.
                return [];
            }
            else
            {
                ArgumentOutOfRangeException.ThrowIfNegative(minimumLength);
            }

            // For large arrays, we prefer to avoid the zero-initialization costs. However, as the resulting
            // arrays could end up containing arbitrary bit patterns, we only allow this for types for which
            // every possible bit pattern is valid.
            buffer = typeof(T).IsPrimitive && typeof(T) != typeof(bool) ?
                GC.AllocateUninitializedArray<T>(minimumLength) :
                new T[minimumLength];

            if (log.IsEnabled())
            {
                int bufferId = buffer.GetHashCode();
                log.BufferRented(bufferId, buffer.Length, Id, ArrayPoolEventSource.NoBucketId);
                log.BufferAllocated(bufferId, buffer.Length, Id, ArrayPoolEventSource.NoBucketId, bucketIndex >= _buckets.Length ?
                    ArrayPoolEventSource.BufferAllocatedReason.OverMaximumSize :
                    ArrayPoolEventSource.BufferAllocatedReason.PoolExhausted);
            }
            return buffer;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public override void Return(T[] array, bool clearArray = false)
        {
            if (array is null)
            {
                ThrowHelper.ThrowArgumentNullException(ExceptionArgument.array);
            }

            // Determine with what bucket this array length is associated
            int bucketIndex = Utilities.SelectBucketIndex(array.Length);

            // Make sure our TLS buckets are initialized.  Technically we could avoid doing
            // this if the array being returned is erroneous or too large for the pool, but the
            // former condition is an error we don't need to optimize for, and the latter is incredibly
            // rare, given a max size of 1B elements.
            SharedArrayPoolThreadLocalArray[] tlsBuckets = t_tlsBuckets ?? InitializeTlsBucketsAndTrimming();

            bool haveBucket = false;
            bool returned = true;
            if ((uint)bucketIndex < (uint)tlsBuckets.Length)
            {
                haveBucket = true;

                // Clear the array if the user requested it.
                if (clearArray)
                {
                    Array.Clear(array);
                }

                // Check to see if the buffer is the correct size for this bucket.
                if (array.Length != Utilities.GetMaxSizeForBucket(bucketIndex))
                {
                    throw new ArgumentException(SR.ArgumentException_BufferNotFromPool, nameof(array));
                }

                // Store the array into the TLS bucket.  If there's already an array in it,
                // push that array down into the partitions, preferring to keep the latest
                // one in TLS for better locality.
                ref SharedArrayPoolThreadLocalArray tla = ref tlsBuckets[bucketIndex];
                Array? prev = tla.Array;
                tla = new SharedArrayPoolThreadLocalArray(array);
                if (prev is not null)
                {
                    SharedArrayPoolPartitions partitionsForArraySize = _buckets[bucketIndex] ?? CreatePerCorePartitions(bucketIndex);
                    returned = partitionsForArraySize.TryPush(prev);
                }
            }

            // Log that the buffer was returned
            ArrayPoolEventSource log = ArrayPoolEventSource.Log;
            if (log.IsEnabled() && array.Length != 0)
            {
                log.BufferReturned(array.GetHashCode(), array.Length, Id);
                if (!(haveBucket & returned))
                {
                    log.BufferDropped(array.GetHashCode(), array.Length, Id,
                        haveBucket ? bucketIndex : ArrayPoolEventSource.NoBucketId,
                        haveBucket ? ArrayPoolEventSource.BufferDroppedReason.Full : ArrayPoolEventSource.BufferDroppedReason.OverMaximumSize);
                }
            }
        }

        public bool Trim()
        {
            int currentMilliseconds = Environment.TickCount;
            Utilities.MemoryPressure pressure = Utilities.GetMemoryPressure();

            // Log that we're trimming.
            ArrayPoolEventSource log = ArrayPoolEventSource.Log;
            if (log.IsEnabled())
            {
                log.BufferTrimPoll(currentMilliseconds, (int)pressure);
            }

            // Trim each of the per-core buckets.
            SharedArrayPoolPartitions?[] perCoreBuckets = _buckets;
            for (int i = 0; i < perCoreBuckets.Length; i++)
            {
                perCoreBuckets[i]?.Trim(currentMilliseconds, Id, pressure);
            }

            // Trim each of the TLS buckets. Note that threads may be modifying their TLS slots concurrently with
            // this trimming happening. We do not force synchronization with those operations, so we accept the fact
            // that we may end up firing a trimming event even if an array wasn't trimmed, and potentially
            // trim an array we didn't need to.  Both of these should be rare occurrences.

            // Under high pressure, release all thread locals.
            if (pressure == Utilities.MemoryPressure.High)
            {
                if (!log.IsEnabled())
                {
                    if (_allTlsBuckets is SharedArrayPoolThreadLocalArray[] tlsBuckets)
                    {
                        Array.Clear(tlsBuckets);
                    }
                }
                else
                {
                    if (_allTlsBuckets is SharedArrayPoolThreadLocalArray[] buckets)
                    {
                        for (int i = 0; i < buckets.Length; i++)
                        {
                            if (Interlocked.Exchange(ref buckets[i].Array, null) is T[] buffer)
                            {
                                log.BufferTrimmed(buffer.GetHashCode(), buffer.Length, Id);
                            }
                        }
                    }
                }
            }
            else
            {
                // Otherwise, release thread locals based on how long we've observed them to be stored. This time is
                // approximate, with the time set not when the array is stored but when we see it during a Trim, so it
                // takes at least two Trim calls (and thus two gen2 GCs) to drop an array, unless we're in high memory
                // pressure. These values have been set arbitrarily; we could tune them in the future.
                uint millisecondsThreshold = pressure switch
                {
                    Utilities.MemoryPressure.Medium => 15_000,
                    _ => 30_000,
                };

                if (_allTlsBuckets is SharedArrayPoolThreadLocalArray[] buckets)
                {
                    for (int i = 0; i < buckets.Length; i++)
                    {
                        if (buckets[i].Array is null)
                        {
                            continue;
                        }

                        // We treat 0 to mean it hasn't yet been seen in a Trim call. In the very rare case where Trim records 0,
                        // it'll take an extra Trim call to remove the array.
                        int lastSeen = buckets[i].MillisecondsTimeStamp;
                        if (lastSeen == 0)
                        {
                            buckets[i].MillisecondsTimeStamp = currentMilliseconds;
                        }
                        else if ((currentMilliseconds - lastSeen) >= millisecondsThreshold)
                        {
                            // Time noticeably wrapped, or we've surpassed the threshold.
                            // Clear out the array, and log its being trimmed if desired.
                            if (Interlocked.Exchange(ref buckets[i].Array, null) is T[] buffer &&
                                log.IsEnabled())
                            {
                                log.BufferTrimmed(buffer.GetHashCode(), buffer.Length, Id);
                            }
                        }
                    }
                }
            }

            return true;
        }

        private SharedArrayPoolThreadLocalArray[] InitializeTlsBucketsAndTrimming()
        {
            Debug.Assert(t_tlsBuckets is null, $"Non-null {nameof(t_tlsBuckets)}");

            var tlsBuckets = new SharedArrayPoolThreadLocalArray[NumBuckets];
            t_tlsBuckets = tlsBuckets;

            _allTlsBuckets = tlsBuckets;
            // NetWasm: only where the selected world imports the monotonic clock the trim reads (a compile-time fact).
            if (PlatformWorld.ImportsMonotonicClock() && !Interlocked.Exchange(ref _trimCallbackCreated, true))
            {
                Gen2GcCallback.Register(SharedArrayPoolTrimCallback.Trim, this);
            }

            return tlsBuckets;
        }
    }

    // The following partition types are separated out of SharedArrayPool<T> to avoid
    // them being generic, in order to avoid the generic code size increase that would
    // result, in particular for Native AOT. The only thing that's necessary to actually
    // be generic is the return type of TryPop, and we can handle that at the access
    // site with a well-placed Unsafe.As.

    /// <summary>Wrapper for arrays stored in ThreadStatic buckets.</summary>
    internal struct SharedArrayPoolThreadLocalArray
    {
        /// <summary>The stored array.</summary>
        public Array? Array;
        /// <summary>Environment.TickCount timestamp for when this array was observed by Trim.</summary>
        public int MillisecondsTimeStamp;

        public SharedArrayPoolThreadLocalArray(Array array)
        {
            Array = array;
            MillisecondsTimeStamp = 0;
        }
    }

    /// <summary>Provides a collection of partitions, each of which is a pool of arrays.</summary>
    // NetWasm: the trim every SharedArrayPool<T> shares one callback for.
    internal interface ISharedArrayPoolTrim
    {
        bool Trim();
    }

    // NetWasm: the one Gen2GcCallback target for every SharedArrayPool<T>.
    internal static class SharedArrayPoolTrimCallback
    {
        internal static bool Trim(object pool) => ((ISharedArrayPoolTrim)pool).Trim();
    }

    internal sealed class SharedArrayPoolPartitions
    {
        /// <summary>The partitions.</summary>
        private readonly Partition[] _partitions;

        /// <summary>Initializes the partitions.</summary>
        public SharedArrayPoolPartitions()
        {
            // Create the partitions.  We create as many as there are processors, limited by our max.
            var partitions = new Partition[SharedArrayPoolStatics.s_partitionCount];
            for (int i = 0; i < partitions.Length; i++)
            {
                partitions[i] = new Partition();
            }
            _partitions = partitions;
        }

        /// <summary>
        /// Try to push the array into any partition with available space, starting with partition associated with the current core.
        /// If all partitions are full, the array will be dropped.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryPush(Array array)
        {
            // Try to push on to the associated partition first.  If that fails,
            // round-robin through the other partitions.
            Partition[] partitions = _partitions;
            int index = (int)((uint)Thread.GetCurrentProcessorId() % (uint)SharedArrayPoolStatics.s_partitionCount); // mod by constant in tier 1
            for (int i = 0; i < partitions.Length; i++)
            {
                if (partitions[index].TryPush(array)) return true;
                if (++index == partitions.Length) index = 0;
            }

            return false;
        }

        /// <summary>
        /// Try to pop an array from any partition with available arrays, starting with partition associated with the current core.
        /// If all partitions are empty, null is returned.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Array? TryPop()
        {
            // Try to pop from the associated partition first.  If that fails, round-robin through the other partitions.
            Array? arr;
            Partition[] partitions = _partitions;
            int index = (int)((uint)Thread.GetCurrentProcessorId() % (uint)SharedArrayPoolStatics.s_partitionCount); // mod by constant in tier 1
            for (int i = 0; i < partitions.Length; i++)
            {
                if ((arr = partitions[index].TryPop()) is not null) return arr;
                if (++index == partitions.Length) index = 0;
            }
            return null;
        }

        public void Trim(int currentMilliseconds, int id, Utilities.MemoryPressure pressure)
        {
            Partition[] partitions = _partitions;
            for (int i = 0; i < partitions.Length; i++)
            {
                partitions[i].Trim(currentMilliseconds, id, pressure);
            }
        }

        /// <summary>Provides a simple, bounded stack of arrays, protected by a lock.</summary>
        private sealed class Partition
        {
            /// <summary>The arrays in the partition.</summary>
            private readonly Array?[] _arrays = new Array[SharedArrayPoolStatics.s_maxArraysPerPartition];
            /// <summary>Number of arrays stored in <see cref="_arrays"/>.</summary>
            private int _count;
            /// <summary>Timestamp set by Trim when it sees this as 0.</summary>
            private int _millisecondsTimestamp;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool TryPush(Array array)
            {
                bool enqueued = false;
                Monitor.Enter(this);
                Array?[] arrays = _arrays;
                int count = _count;
                if ((uint)count < (uint)arrays.Length)
                {
                    if (count == 0)
                    {
                        // Reset the time stamp now that we're transitioning from empty to non-empty.
                        // Trim will see this as 0 and initialize it to the current time when Trim is called.
                        _millisecondsTimestamp = 0;
                    }

                    Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(arrays), count) = array; // arrays[count] = array, but avoiding stelemref
                    _count = count + 1;
                    enqueued = true;
                }
                Monitor.Exit(this);
                return enqueued;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Array? TryPop()
            {
                Array? arr = null;
                Monitor.Enter(this);
                Array?[] arrays = _arrays;
                int count = _count - 1;
                if ((uint)count < (uint)arrays.Length)
                {
                    arr = arrays[count];
                    arrays[count] = null;
                    _count = count;
                }
                Monitor.Exit(this);
                return arr;
            }

            public void Trim(int currentMilliseconds, int id, Utilities.MemoryPressure pressure)
            {
                const int TrimAfterMS = 60 * 1000;                                  // Trim after 60 seconds for low/moderate pressure
                const int HighTrimAfterMS = 10 * 1000;                              // Trim after 10 seconds for high pressure

                if (_count == 0)
                {
                    return;
                }

                int trimMilliseconds = pressure == Utilities.MemoryPressure.High ? HighTrimAfterMS : TrimAfterMS;

                lock (this)
                {
                    if (_count == 0)
                    {
                        return;
                    }

                    if (_millisecondsTimestamp == 0)
                    {
                        _millisecondsTimestamp = currentMilliseconds;
                        return;
                    }

                    if ((currentMilliseconds - _millisecondsTimestamp) <= trimMilliseconds)
                    {
                        return;
                    }

                    // We've elapsed enough time since the first item went into the partition.
                    // Drop the top item(s) so they can be collected.

                    int trimCount = pressure switch
                    {
                        Utilities.MemoryPressure.High => SharedArrayPoolStatics.s_maxArraysPerPartition,
                        Utilities.MemoryPressure.Medium => 2,
                        _ => 1,
                    };

                    ArrayPoolEventSource log = ArrayPoolEventSource.Log;
                    while (_count > 0 && trimCount-- > 0)
                    {
                        Array? array = _arrays[--_count];
                        Debug.Assert(array is not null, "No nulls should have been present in slots < _count.");
                        _arrays[_count] = null;

                        if (log.IsEnabled())
                        {
                            log.BufferTrimmed(array.GetHashCode(), array.Length, id);
                        }
                    }

                    _millisecondsTimestamp = _count > 0 ?
                        _millisecondsTimestamp + (trimMilliseconds / 4) : // Give the remaining items a bit more time
                        0;
                }
            }
        }
    }

    internal static class SharedArrayPoolStatics
    {
        /// <summary>Number of partitions to employ.</summary>
        internal static readonly int s_partitionCount = GetPartitionCount();
        /// <summary>The maximum number of arrays per array size to store per partition.</summary>
        internal static readonly int s_maxArraysPerPartition = GetMaxArraysPerPartition();

        /// <summary>Gets the maximum number of partitions to shard arrays into.</summary>
        /// <remarks>Defaults to int.MaxValue.  Whatever value is returned will end up being clamped to <see cref="Environment.ProcessorCount"/>.</remarks>
        // NetWasm: upstream's defaults, without reading DOTNET_SYSTEM_BUFFERS_SHAREDARRAYPOOL_MAXPARTITIONCOUNT, so a
        // program that uses the pool reads no environment variable it does not read itself (pay for play).
        private static int GetPartitionCount() => Math.Min(int.MaxValue, Environment.ProcessorCount);

        /// <summary>Gets the maximum number of arrays of a given size allowed to be cached per partition.</summary>
        /// <returns>Defaults to 32. This does not factor in or impact the number of arrays cached per thread in TLS (currently only 1).</returns>
        // NetWasm: upstream's default, without reading DOTNET_SYSTEM_BUFFERS_SHAREDARRAYPOOL_MAXARRAYSPERPARTITION.
        private static int GetMaxArraysPerPartition() => 32; // arbitrary limit
    }
}
