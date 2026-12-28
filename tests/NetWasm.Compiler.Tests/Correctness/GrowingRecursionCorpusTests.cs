// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Methods that call themselves with a type built around their own, through objects, helpers and static methods, and queries
// over lists of lists, whose types grow the same way without any recursion, against desktop .NET.
public sealed class GrowingRecursionCorpusTests(CorrectnessTestRunner runner)
{
    private const int Shapes = 14;
    private const string EntryPoint = "NetWasm.Correctness.GrowingRecursion.EntryPoint";

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void GrowingTypesMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("GrowingRecursion", "NetWasm.Correctness.GrowingRecursion", Source, [.. Enumerable.Range(0, Shapes)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    // The first Depth comes into its caller, and the ones its own code builds stay calls.
    [Theory]
    [InlineData("Objects", "Depth", 2)]
    [InlineData("Helped", "Deep", 1)]
    public void ARecursionThatBuildsItsNextTypeIsFollowedOnce(string method, string callee, int calls) =>
        Assert.Equal(calls, Calls(method).Count(called => called.Definition.Name == callee));

    // Every object of the queries is gone, though Where<List<int>> is read inside Where<int>.
    [Theory]
    [InlineData("Flat")]
    [InlineData("Counts")]
    [InlineData("Twice")]
    public void AQueryOverListsOfListsStillFuses(string method) =>
        Assert.DoesNotContain(Calls(method), static called => called.Definition.Name is "MoveNext" or "GetEnumerator" &&
            called.DeclaringType.FullName?.StartsWith("System.Linq", StringComparison.Ordinal) == true);

    private static IEnumerable<MethodInstanceModel> Calls(string method)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("GrowingRecursionShape", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], EntryPoint, "Run", [], Optimization: FinalWasmOptimization.Oz));

        // A copy for known arguments is the method too.
        var bodies = result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values).Where(candidate =>
            candidate.Method.DeclaringType.FullName == EntryPoint && candidate.Method.Definition.Name == method && candidate.Body is not null).ToArray();

        Assert.NotEmpty(bodies);
        return bodies.SelectMany(static candidate => candidate.Body!.Instructions).Select(static instruction => instruction.Operand).OfType<CilOperand.MethodInstance>()
            .Select(static operand => operand.Value);
    }

    private const string Source = """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.GrowingRecursion;

        public interface INode { int Depth(int remaining); }
        public sealed class Left<T> { }
        public sealed class Right<T> { }

        // Few enough branches that the compiler makes every copy a run reaches (GenericCycleSessionFactory).
        public sealed class Node<T> : INode
        {
            public int Depth(int remaining)
            {
                if (remaining <= 0) return typeof(T).IsGenericType ? 1 : 2;
                INode left = new Node<Left<T>>();
                INode right = new Node<Left<Right<T>>>();
                return 3 + left.Depth(remaining - 1) * 5 + right.Depth(remaining - 2) * 7;
            }
        }

        public abstract class Link { public abstract int Deep(int remaining); }

        public sealed class Chain<T> : Link
        {
            private readonly int _step;
            public Chain(int step) => _step = step;
            public override int Deep(int remaining) => remaining <= 0 ? _step : _step + Links.Next<T>(_step + 1).Deep(remaining - 1) * 3;
        }

        public static class Links
        {
            public static Link Next<T>(int step) => new Chain<List<T>>(step);
        }

        public static class EntryPoint
        {
            private static int Static<T>(int remaining) =>
                remaining <= 0 ? typeof(T).GetGenericArguments().Length : 1 + Static<Left<T>>(remaining - 1) * 2 + Static<Right<T>>(remaining - 2) * 3;

            // The compiler provides the code of Unsafe's methods, for the definition as for each instance.
            private static int Moved<T>(T[] items, int remaining)
            {
                ref var last = ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(items), items.Length - 1);
                (last, Unsafe.Subtract(ref last, 1)) = (Unsafe.Subtract(ref last, 1), last);
                var moved = (items[0] is null ? 1 : 2) + (items[^1] is null ? 4 : 8);
                return remaining <= 0 ? moved : moved + 16 * Moved<List<T>>([[last], null], remaining - 1);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Objects(int input) => new Node<int>().Depth(input % 4);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Helped(int input) => new Chain<int>(input).Deep(input % 4);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Flat(List<List<int>> lists) => lists.Where(l => l.Count > 0).SelectMany(l => l).Where(n => n % 3 > 0).Sum();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Counts(List<List<int>> lists) => lists.Select(l => l.Count).Select(n => n + 1).Sum();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Twice(List<List<List<int>>> lists) => lists.Select(l => l[0]).Select(l => l.Count).Select(n => n + 1).Sum();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Wheres(List<List<int>> lists) => lists.Where(l => l.Count > 1).Select(l => l[0]).Where(n => n > 2).Sum();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Nested(List<List<List<int>>> lists) =>
                lists.SelectMany(l => l.Where(x => x.Count > 1)).SelectMany(l => l.Where(n => n > 1)).Where(n => n < 50).Sum();

            private static List<List<int>> Lists(int count) =>
                Enumerable.Range(0, count).Select(i => Enumerable.Range(i, i % 5).ToList()).ToList();

            public static int Trace() => 0;

            public static int Run(int input) => input switch
            {
                0 or 1 or 2 or 3 => Objects(input) * 1000 + Helped(input),
                4 => Static<int>(3),
                5 => Flat(Lists(12)),
                6 => Counts(Lists(9)),
                7 => Twice([Lists(3), Lists(7)]),
                8 => Wheres(Lists(14)),
                9 => Nested([Lists(8), Lists(2), Lists(11)]),
                10 => Flat([]) + Counts([]) + Nested([[], [[]]]),
                11 => Helped(7),
                12 => Moved<string>(["a", null], 3),
                _ => Moved<int>([1, 2, 3], 4),
            };
        }
        """;
}
