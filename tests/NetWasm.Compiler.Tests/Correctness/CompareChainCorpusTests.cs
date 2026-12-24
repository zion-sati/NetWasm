// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Comparison chains that read their operands once, against desktop .NET: CompareTo of every integer type at its
// minimum, maximum, zero and neighbors, unsigned and native-sized among them, its result returned and tested by
// branches, comparisons and selects; double and float CompareTo with NaN, both zeros and the infinities; binary
// searches and sequence comparisons over int, long and uint; Comparer<T>.Default; and chains written by hand whose
// repeated operands read a field through a reference that may be null, an array element whose index may be out of
// range, and a quotient whose divisor may be zero, each of which throws where the first comparison's read does.
public sealed class CompareChainCorpusTests(CorrectnessTestRunner runner)
{
    private const int Entries = 8;

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void CompareChainsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "CompareChainCorpus",
            "NetWasm.Correctness.CompareChain",
            Source,
            [.. Enumerable.Range(0, Entries * 3)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    // A chain written as the integer types' CompareTo is reads its field once and becomes two selects wherever
    // branches become selects (O1 and up); O0 keeps the branches. Int32.CompareTo does the same where it is inlined
    // (O1 and up, unless inlining is off), and tests of its result there test its values.
    [Theory]
    [InlineData(FinalWasmOptimization.O0, ManagedMethodInlining.Auto)]
    [InlineData(FinalWasmOptimization.O1, ManagedMethodInlining.Auto)]
    [InlineData(FinalWasmOptimization.O1, ManagedMethodInlining.Disabled)]
    [InlineData(FinalWasmOptimization.Oz, ManagedMethodInlining.Auto)]
    [InlineData(FinalWasmOptimization.O3, ManagedMethodInlining.Auto)]
    public void ChainsWithConstantArmsBecomeSelects(FinalWasmOptimization optimization, ManagedMethodInlining inlining)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("CompareChainShape", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "NetWasm.Correctness.CompareChain.EntryPoint", "Run", [],
            Optimization: optimization, OptimizationOverrides: new(ManagedMethodInlining: inlining)));
        var selected = optimization != FinalWasmOptimization.O0;
        var inlined = selected && inlining == ManagedMethodInlining.Auto;

        Assert.Equal(selected ? 2 : 0, Count(result, "Ordered", static instruction => instruction.Operation == CilOperation.Select));
        Assert.Equal(selected ? 1 : 2, Count(result, "Ordered", static instruction => instruction.Operation == CilOperation.LoadField));
        Assert.Equal(!selected, Count(result, "Ordered", static instruction => instruction.Operand is CilOperand.BranchTarget) > 0);
        Assert.Equal(inlined ? 2 : 0, Count(result, "Compare", static instruction => instruction.Operation == CilOperation.Select));
        Assert.Equal(inlined ? 0 : 1, Count(result, "Compare", static instruction => instruction.Operation == CilOperation.Call));
        Assert.Equal(0, Count(result, "Compare", static instruction => instruction.Operand is CilOperand.BranchTarget));
        if (inlined)
        {
            // A test of the chain compares the values instead: Pick's `< 0` is one comparison under its select, and
            // Search's `c == 0` and `c < 0` branch on the element and the value.
            Assert.Equal(1, Count(result, "Pick", static instruction => instruction.Operation == CilOperation.Select));
            Assert.Equal(1, Count(result, "Pick", static instruction => instruction.Operation is CilOperation.CompareEqual or
                CilOperation.CompareGreaterThanSigned or CilOperation.CompareLessThanSigned));
            Assert.Equal(0, Count(result, "Search", static instruction =>
                instruction.Operation is CilOperation.BranchIfTrue or CilOperation.BranchIfFalse));
        }
    }

    private static int Count(CompilationResult result, string name, Func<CilInstruction, bool> matches) =>
        result.Program.Methods.Values
            .Where(method => method.Method.DeclaringType.FullName == "NetWasm.Correctness.CompareChain.EntryPoint" &&
                method.Method.Definition.Name == name)
            .Sum(method => method.Body.Instructions.Count(matches));

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.CompareChain;

        public sealed class Box
        {
            public int Value;
        }

        public static class EntryPoint
        {
            private const int Entries = 8;

            private static int _hash = 17;

            private static void Mix(long value) => _hash = unchecked(_hash * 31 + (int)value ^ (int)(value >> 32));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Compare(int left, int right) => left.CompareTo(right);

            // The chain the integer types' CompareTo is, through a reference.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Ordered(Box box, int value)
            {
                if (box.Value < value) return -1;
                if (box.Value > value) return 1;
                return 0;
            }

            // The same chain as a conditional expression.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Element(int[] values, int index, int value) =>
                values[index] < value ? -1 : values[index] > value ? 1 : 0;

            // A CompareTo result tested by a branch, a comparison and a select.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Classify<T>(T left, T right) where T : IComparable<T>
            {
                var order = left.CompareTo(right);
                if (order == 0) return 5;
                return order > 0 ? 3 : 7;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Pick(long left, long right) => left.CompareTo(right) < 0 ? 11 : 13;

            // Each test of a CompareTo result, read straight off the stack.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Ranks(uint left, uint right)
            {
                var rank = 0;
                if (left.CompareTo(right) > 0) rank += 1;
                if (left.CompareTo(right) >= 0) rank += 2;
                if (left.CompareTo(right) != -1) rank += 4;
                if (left.CompareTo(right) == 1) rank += 8;
                rank += left.CompareTo(right) <= 0 ? 16 : 32;
                rank += left.CompareTo(right) < 1 ? 64 : 128;
                return rank + (left.CompareTo(right) == 0 ? 256 : 0);
            }

            // SpanHelpers.BinarySearch's loop, its CompareTo result held in a local and tested twice.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Search(int[] values, int value)
            {
                var lo = 0;
                var hi = values.Length - 1;
                while (lo <= hi)
                {
                    var i = (int)(((uint)hi + (uint)lo) >> 1);
                    var c = values[i].CompareTo(value);
                    if (c == 0) return i;
                    if (c < 0) lo = i + 1;
                    else hi = i - 1;
                }
                return ~lo;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Quotient(int left, int divisor, int value)
            {
                if (left / divisor < value) return -1;
                if (left / divisor > value) return 1;
                if (left / divisor == value) return 0;
                return 2;
            }

            private static void MixThrowing(Func<int> compare)
            {
                try
                {
                    Mix(compare());
                }
                catch (NullReferenceException)
                {
                    Mix(1001);
                }
                catch (IndexOutOfRangeException)
                {
                    Mix(1002);
                }
                catch (DivideByZeroException)
                {
                    Mix(1003);
                }
            }

            public static int Run(int input)
            {
                var seed = input / Entries;
                _hash = 17;
                int[] ints = [int.MinValue, int.MinValue + 1, -1, 0, 1, int.MaxValue - 1, int.MaxValue, seed, -seed];
                switch (input % Entries)
                {
                    case 0:
                        foreach (var left in ints)
                        {
                            foreach (var right in ints)
                            {
                                Mix(Compare(left, right));
                                Mix(((long)left * 3 + seed).CompareTo((long)right * 5));
                                Mix(unchecked((uint)left).CompareTo(unchecked((uint)right)));
                                Mix(unchecked((ulong)(long)left).CompareTo(unchecked((ulong)right)));
                                Mix(Classify(left, right));
                                Mix(Classify(unchecked((uint)left), unchecked((uint)right)));
                                Mix(Classify((long)left * 3, (long)right * 5));
                                Mix(Classify(unchecked((ulong)(long)left), unchecked((ulong)right)));
                                Mix(Pick(left, right));
                                Mix(Pick((long)left << 1, right));
                                Mix(Ranks(unchecked((uint)left), unchecked((uint)right)));
                            }
                        }
                        break;
                    case 1:
                        foreach (var left in ints)
                        {
                            foreach (var right in ints)
                            {
                                Mix(((nint)left).CompareTo((nint)right));
                                Mix(unchecked((nuint)left).CompareTo(unchecked((nuint)right)));
                                Mix(((short)left).CompareTo((short)right));
                                Mix(((char)left).CompareTo((char)right));
                                Mix(Comparer<int>.Default.Compare(left, right));
                                Mix(Comparer<long>.Default.Compare(left, (long)right << 1));
                                Mix(Classify((nint)left, (nint)right));
                                Mix(Classify(unchecked((nuint)left), unchecked((nuint)right)));
                                Mix(Classify((short)left, (short)right));
                                Mix(Classify((char)left, (char)right));
                                Mix(Classify((byte)left, (byte)right));
                            }
                        }
                        break;
                    case 2:
                        double[] doubles = [double.NaN, double.NegativeInfinity, -1.5, -0.0, 0.0, double.Epsilon, 2.5, double.PositiveInfinity, seed];
                        foreach (var left in doubles)
                        {
                            foreach (var right in doubles)
                            {
                                Mix(left.CompareTo(right));
                                Mix(((float)left).CompareTo((float)right));
                                Mix(Comparer<double>.Default.Compare(left, right));
                            }
                        }
                        break;
                    case 3:
                        var sorted = new int[300];
                        for (var index = 0; index < sorted.Length; index++) sorted[index] = index * 3 - 400 + seed;
                        for (var probe = -410 + seed; probe < 520; probe += 7)
                        {
                            Mix(sorted.AsSpan().BinarySearch(probe));
                            Mix(Array.BinarySearch(sorted, probe));
                            Mix(Search(sorted, probe));
                        }
                        Mix(Search(sorted, int.MinValue));
                        Mix(Search([], seed));
                        Mix(sorted.AsSpan().BinarySearch(int.MinValue));
                        Mix(sorted.AsSpan().BinarySearch(int.MaxValue));
                        break;
                    case 4:
                        var longs = new long[64];
                        var uints = new uint[64];
                        for (var index = 0; index < longs.Length; index++)
                        {
                            longs[index] = (long)(index - 32) * 0x1_0000_0001L;
                            uints[index] = unchecked((uint)(index * 0x0400_0001));
                        }
                        for (var probe = 0; probe < 64; probe += 3)
                        {
                            Mix(longs.AsSpan().BinarySearch(longs[probe] + seed - 1));
                            Mix(uints.AsSpan(0, 40).BinarySearch(uints[probe] - (uint)seed));
                        }
                        break;
                    case 5:
                        var first = new int[200];
                        var second = new int[200];
                        for (var index = 0; index < first.Length; index++)
                        {
                            first[index] = index * 7 - 300;
                            second[index] = first[index];
                        }
                        second[150 - seed * 20] = int.MinValue;
                        Mix(first.AsSpan().SequenceCompareTo(second));
                        Mix(second.AsSpan().SequenceCompareTo(first));
                        Mix(first.AsSpan(0, 100).SequenceCompareTo(second.AsSpan(0, 100)));
                        Mix(first.AsSpan().SequenceCompareTo(first.AsSpan(1)));
                        var firstLongs = Array.ConvertAll(first, static value => (long)value << 33);
                        var secondLongs = Array.ConvertAll(second, static value => (long)value << 33);
                        Mix(firstLongs.AsSpan().SequenceCompareTo(secondLongs));
                        break;
                    case 6:
                        var box = new Box { Value = seed - 1 };
                        foreach (var value in ints)
                        {
                            Mix(Ordered(box, value));
                        }
                        MixThrowing(() => Ordered(null!, seed));
                        MixThrowing(() => Element(ints, seed + 3, 0));
                        MixThrowing(() => Element(ints, ints.Length + seed, 0));
                        MixThrowing(() => Element(null!, 0, 0));
                        break;
                    default:
                        foreach (var value in ints)
                        {
                            MixThrowing(() => Quotient(value, seed - 1, value));
                            MixThrowing(() => Quotient(value, 3, seed));
                        }
                        break;
                }
                return _hash;
            }

            public static int Trace() => 0;
        }
        """;
}
