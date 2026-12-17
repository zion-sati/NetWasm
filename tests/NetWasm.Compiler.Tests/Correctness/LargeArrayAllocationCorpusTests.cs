// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// An allocation the runtime cannot satisfy is OutOfMemoryException that the program catches and carries on
// after, never a trap. On wasm32 an array whose elements alone pass 4 GiB once trapped in the runtime instead
// of failing like one that merely does not fit: each element size is tried just under and just over that
// limit, through every way of allocating an array, and then the program allocates, writes and reads arrays
// of each type again. The sizes desktop .NET can allocate are tried only in a 32-bit process, wasm32's;
// those past Array.MaxLength, which desktop always refuses, on every target. The runtime sizes the array,
// so only a linked run, with the real runtime and its collector, exercises it.
public sealed class LargeArrayAllocationCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void AllocationsPastTheAddressSpaceThrowOutOfMemoryAndTheProgramCarriesOn() =>
        runner.Run(new("LargeArrayAllocation", "LargeArrayAllocation", Source, [0])
        {
            ExpectedReturnValue = 42,
            ExposesLegacyTrace = false,
            Matrix = new(CorpusMatrixProfile.Extended, Backend: CorpusExecutionBackend.Linked),
        });

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;
        using System.Text;
        namespace LargeArrayAllocation;

        public struct Triple { public long A, B, C; }
        public struct Holder { public object? Item; public long Value; }
        [StructLayout(LayoutKind.Sequential, Size = 4096)]
        public struct Page { public long First; }

        public static class EntryPoint
        {
            private const long AddressSpace = 1L << 32;
            // Array.MaxLength on desktop .NET, past which it refuses any array.
            private const int DesktopMaxLength = 0x7FFFFFC7;
            private static int _failed;

            private static void Check(int id, bool passed)
            {
                if (!passed && _failed == 0) _failed = id;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool NewArrayThrows<T>(int length)
            {
                try { return new T[length] is null; }
                catch (OutOfMemoryException) { return true; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool CreateInstanceThrows<T>(int length)
            {
                try { return Array.CreateInstance(typeof(T), length) is null; }
                catch (OutOfMemoryException) { return true; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool AllocateArrayThrows<T>(int length)
            {
                try { return GC.AllocateArray<T>(length) is null; }
                catch (OutOfMemoryException) { return true; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool AllocateUninitializedThrows<T>(int length)
            {
                try { return GC.AllocateUninitializedArray<T>(length) is null; }
                catch (OutOfMemoryException) { return true; }
            }

            private static bool AllThrow<T>(int length) =>
                NewArrayThrows<T>(length) & CreateInstanceThrows<T>(length) &
                AllocateArrayThrows<T>(length) & AllocateUninitializedThrows<T>(length);

            // Just under and just over 4 GiB of elements: the first cannot fit beside the program, the second
            // does not fit in a 32-bit size. A length past int.MaxValue cannot be asked for.
            private static void AroundAddressSpace<T>(int id)
            {
                long size = Unsafe.SizeOf<T>();
                long under = (AddressSpace - 64) / size;
                long over = AddressSpace / size + 1;
                if (under <= int.MaxValue) Check(id, AllThrow<T>((int)under));
                if (over <= int.MaxValue) Check(id + 1, AllThrow<T>((int)over));
                Check(id + 2, AllThrow<T>(int.MaxValue));
            }

            // Afterwards the heap still serves arrays of the type, whose last element is the program's to write.
            private static void StillAllocates<T>(int id, T value)
            {
                var small = new T[17];
                small[16] = value;
                var larger = new T[(1 << 20) / Unsafe.SizeOf<T>() + 1];
                larger[larger.Length - 1] = value;
                Check(id, small.Length == 17 &&
                    System.Collections.Generic.EqualityComparer<T>.Default.Equals(small[16], value) &&
                    System.Collections.Generic.EqualityComparer<T>.Default.Equals(larger[larger.Length - 1], value));
            }

            private static void PastDesktopMaxLength<T>(int id) =>
                Check(id, AllThrow<T>(DesktopMaxLength + 1) && AllThrow<T>(int.MaxValue));

            public static int Run(int input)
            {
                _failed = 0;
                if (IntPtr.Size == 4)
                {
                    AroundAddressSpace<byte>(100);
                    AroundAddressSpace<char>(110);
                    AroundAddressSpace<int>(120);
                    AroundAddressSpace<long>(130);
                    AroundAddressSpace<decimal>(140);
                    AroundAddressSpace<Triple>(150);
                    AroundAddressSpace<Holder>(160);
                    AroundAddressSpace<Page>(170);
                    try { _ = new int[0x8000, 0x8000]; Check(180, false); }
                    catch (OutOfMemoryException) { }
                    try { _ = new Triple[0x2000, 0x8000]; Check(181, false); }
                    catch (OutOfMemoryException) { }
                    // A string of the longest length is 2 GiB, which a 4 GiB memory may hold: it either allocates
                    // whole or throws OutOfMemoryException.
                    try
                    {
                        var longest = new string('x', 0x3FFFFFDF);
                        Check(182, longest.Length == 0x3FFFFFDF && longest[0] == 'x' && longest[^1] == 'x');
                    }
                    catch (OutOfMemoryException) { }
                    try { _ = new StringBuilder(0x7FFFFFF0); Check(183, false); }
                    catch (OutOfMemoryException) { }
                }

                // Desktop refuses these too, whatever memory it has.
                PastDesktopMaxLength<long>(200);
                PastDesktopMaxLength<decimal>(201);
                PastDesktopMaxLength<Triple>(202);
                PastDesktopMaxLength<Holder>(203);
                PastDesktopMaxLength<Page>(204);
                try { _ = new long[0x10000, 0x10000]; Check(210, false); }
                catch (OutOfMemoryException) { }
                try { _ = Array.CreateInstance(typeof(int), 0x10000, 0x10000); Check(211, false); }
                catch (OutOfMemoryException) { }

                // The same allocation fails the same way again: a failure leaves no state behind.
                Check(220, NewArrayThrows<long>(int.MaxValue) && NewArrayThrows<long>(int.MaxValue));

                StillAllocates<byte>(300, 7);
                StillAllocates<char>(301, 'q');
                StillAllocates<int>(302, -5 + input);
                StillAllocates<long>(303, 1L << 40);
                StillAllocates<decimal>(304, 12.5m);
                StillAllocates(305, new Triple { A = 1, B = 2, C = 3 });
                StillAllocates(306, new Holder { Item = "kept", Value = 9 });
                StillAllocates(307, new Page { First = 11 });
                var builder = new StringBuilder();
                for (var i = 0; i < 1000; i++) builder.Append(i);
                Check(308, builder.Length == 2890);

                return _failed == 0 ? 42 : _failed;
            }
        }
        """;
}
