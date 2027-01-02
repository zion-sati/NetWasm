// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Native code that calls managed code while the collector runs: the C library's qsort with a delegate or an UnmanagedCallersOnly
// method that allocates and collects, one sort inside another's comparison, a delegate only native code still holds, a delegate's
// pointer called from C#, and one in a structure. The two C libraries compare in different orders, so only results are hashed.
public sealed class NativeCallbackCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1, "Release-Wasm32-Direct-Linked")]
    [InlineData(FinalWasmOptimization.O3, "Release-Wasm32-Direct-Linked")]
    [InlineData(FinalWasmOptimization.O3, "Release-Wasm64-Direct-Linked")]
    [InlineData(FinalWasmOptimization.Oz, "Release-Wasm32-Direct-Linked")]
    public void ManagedCodeThatNativeCodeCallsKeepsItsObjects(FinalWasmOptimization optimization, string cell) =>
        runner.Run(new($"NativeCallback{optimization}", "NetWasm.Correctness.NativeCallbacks", Source, [0, 1, 2, 3, 4, 5])
        {
            AllowUnsafe = true,
            RequiredRuntimeCapabilities = OracleRuntimeCapabilities.GarbageCollection,
            ChecksMemory = true,
            Optimization = optimization,
            ReportAllMismatches = true,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
        });

    private const string Source = """
        #nullable disable
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.NativeCallbacks;

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int Compare(ref int a, ref int b);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int Measure([MarshalAs(UnmanagedType.LPUTF8Str)] string text, int n);
        [StructLayout(LayoutKind.Sequential)] public struct Handlers { public int Id; public Measure First; public Measure Second; public int End; }

        public sealed class Order(int sign, string name)
        {
            private readonly int[] held = [sign, name.Length];
            public int Run(ref int a, ref int b)
            {
                var text = name + a + ":" + b;
                if ((a & 7) == 0) GC.Collect();
                var kept = new object[] { text, held };
                return kept.Length == 2 && text.Length > 2 ? held[0] * a.CompareTo(b) : 0;
            }
        }

        public static unsafe class EntryPoint
        {
            [DllImport("libc", EntryPoint = "qsort", CallingConvention = CallingConvention.Cdecl)]
            private static extern void Sort(int* items, nuint count, nuint size, Compare compare);

            [DllImport("libc", EntryPoint = "qsort", CallingConvention = CallingConvention.Cdecl)]
            private static extern void SortStatic(int* items, nuint count, nuint size, delegate* unmanaged[Cdecl]<int*, int*, int> compare);

            private static int Mix(int hash, int value) => unchecked(hash * 31 + value);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int[] Items(int count)
            {
                var items = new int[count];
                for (var index = 0; index < count; index++) items[index] = (index * 37 + 11) % 101;
                return items;
            }

            private static int Hash(int[] items)
            {
                var hash = 17;
                foreach (var item in items) hash = Mix(hash, item);
                return hash;
            }

            // Only the native call holds the delegate and its target.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Temporary(int sign, int count)
            {
                var items = Items(count);
                fixed (int* first = items) Sort(first, (nuint)count, sizeof(int), new Order(sign, "order" + count).Run);
                return Hash(items);
            }

            [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
            private static int Static(int* a, int* b)
            {
                var pair = new[] { *a, *b };
                if ((*a & 3) == 0) GC.Collect();
                return ("" + pair[0]).Length > 0 ? pair[1].CompareTo(pair[0]) : 0;
            }

            // Each comparison sorts two items of its own with another delegate.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Nested(int count)
            {
                var items = Items(count);
                var prefix = "nested" + count;
                fixed (int* first = items)
                {
                    Sort(first, (nuint)count, sizeof(int), (ref int a, ref int b) =>
                    {
                        var label = prefix + a;
                        var pair = new[] { a, b };
                        fixed (int* two = pair) Sort(two, 2, sizeof(int), new Order(1, label).Run);
                        return label.Length < prefix.Length ? 0 : pair[0] == pair[1] ? 0 : pair[0] == a ? -1 : 1;
                    });
                }
                return Hash(items);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Measure Measures(string name) => (text, n) =>
            {
                var both = name + text;
                GC.Collect();
                return both.Length * 100 + n + (text is null ? 1 : text[^1]);
            };

            // A delegate's pointer, called from C# as native code would call it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Pointer(int n)
            {
                var measure = Measures("pointer" + n);
                var pointer = (delegate* unmanaged[Cdecl]<byte*, int, int>)Marshal.GetFunctionPointerForDelegate(measure);
                var hash = 17;
                fixed (byte* text = "h\u00e9llo"u8)
                {
                    for (var index = 0; index < 3; index++) hash = Mix(hash, pointer(text, n + index));
                }
                hash = Mix(hash, pointer(null, 5));
                GC.KeepAlive(measure);
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Field(int n)
            {
                var handlers = new Handlers { Id = n, First = Measures("first"), End = 9 };
                var native = Marshal.AllocHGlobal(Marshal.SizeOf<Handlers>());
                Marshal.StructureToPtr(handlers, native, false);
                var hash = 17;
                fixed (byte* text = "field"u8)
                    hash = Mix(hash, ((delegate* unmanaged[Cdecl]<byte*, int, int>)Marshal.ReadIntPtr(native, IntPtr.Size))(text, n));
                var back = Marshal.PtrToStructure<Handlers>(native);
                hash = Mix(Mix(hash, back.Id), back.End);
                hash = Mix(hash, back.Second is null ? 1 : 2);
                hash = Mix(hash, ReferenceEquals(back.First, handlers.First) ? 1 : 2);
                hash = Mix(hash, back.First("back", n));
                Marshal.FreeHGlobal(native);
                GC.KeepAlive(handlers.First);
                return hash;
            }

            public static int Run(int input)
            {
                switch (input)
                {
                    case 0: return Temporary(1, 24);
                    case 1: return Mix(Temporary(-1, 31), Temporary(1, 5));
                    case 2:
                    {
                        var items = Items(20);
                        fixed (int* first = items) SortStatic(first, 20, sizeof(int), &Static);
                        return Hash(items);
                    }
                    case 3: return Nested(9);
                    case 4: return Pointer(3);
                    default: return Field(input);
                }
            }

            public static int Trace() => 0;
        }
        """;
}
