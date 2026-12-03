// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// The reachability closure must give the same program whatever order its work arrives in: a reduction round's closure
// can then be kept and updated instead of rebuilt, and still equal a fresh build. CompilerOptions.ClosureOrderSeed
// shuffles each batch of the closure's work (the methods queued since the last batch, the intrinsic address bodies, the
// dispatches); every seed must reach the same methods, cut the same generic instances and emit the same module as the
// order the work was queued in. The programs: ordinary generic code; one whose generic instantiations grow along two
// axes at once, past the cutoff's breadth; PLINQ's binary operators, which do the same through the receiver flow gate.
public sealed class ClosureOrderIndependenceTests
{
    private const string Ordinary = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        namespace OrderFixture;
        public interface IShape { int Area(); }
        public sealed class Square(int side) : IShape { public int Area() => side * side; }
        public sealed class Rectangle(int width, int height) : IShape { public int Area() => width * height; }
        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var shapes = new List<IShape> { new Square(input), new Rectangle(input, 2) };
                var areas = shapes.Select(shape => shape.Area()).OrderBy(area => area).ToDictionary(area => area, area => area.ToString());
                return areas.Count + areas.Keys.Sum() + string.Concat(areas.Values).Length;
            }
        }
        """;

    // Each Node<T> reaches Node<Left<T>>, Node<Middle<T>> and Node<Right<T>> through an interface call, so the grown
    // instances triple at each level (3, 9, 27): past the breadth of sixteen, which ones are kept is the cutoff's choice.
    private const string TwoAxisGrowth = """
        namespace OrderFixture;
        public interface INode { int Depth(int remaining); }
        public sealed class Left<T> { }
        public sealed class Middle<T> { }
        public sealed class Right<T> { }
        public sealed class Node<T> : INode
        {
            public int Depth(int remaining)
            {
                if (remaining <= 0) return 0;
                INode left = new Node<Left<T>>();
                INode middle = new Node<Middle<T>>();
                INode right = new Node<Right<T>>();
                return 1 + left.Depth(remaining - 1) + middle.Depth(remaining - 2) + right.Depth(remaining - 3);
            }
        }
        public static class EntryPoint
        {
            public static int Run(int input) => new Node<int>().Depth(input % 3);
        }
        """;

    public static TheoryData<string, int> Programs => new()
    {
        { nameof(Ordinary), 1 }, { nameof(Ordinary), 2 }, { nameof(Ordinary), 3 },
        { nameof(TwoAxisGrowth), 1 }, { nameof(TwoAxisGrowth), 2 }, { nameof(TwoAxisGrowth), 3 },
        { nameof(GatedDispatchGenericGrowthCompilationTests), 1 },
    };

    [Theory]
    [MemberData(nameof(Programs))]
    public void EverySeedGivesTheQueuedOrdersProgram(string program, int seed)
    {
        var source = program switch
        {
            nameof(Ordinary) => Ordinary,
            nameof(TwoAxisGrowth) => TwoAxisGrowth,
            _ => GatedDispatchGenericGrowthCompilationTests.Source,
        };
        var entry = program == nameof(GatedDispatchGenericGrowthCompilationTests) ? "GatedDispatchGrowth.EntryPoint" : "OrderFixture.EntryPoint";
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("ClosureOrder" + program, source);

        var queued = Compile(assets, assembly, entry, seed: null);
        var shuffled = Compile(assets, assembly, entry, seed);

        Same("methods", Methods(queued), Methods(shuffled), seed);
        Same("cut instances", Cut(queued), Cut(shuffled), seed);
        Assert.True(queued.ApplicationModule.AsSpan().SequenceEqual(shuffled.ApplicationModule),
            $"the module differs under seed {seed}: {queued.ApplicationModule.Length} and {shuffled.ApplicationModule.Length} bytes");
    }

    private static void Same(string what, string[] queued, string[] shuffled, int seed)
    {
        var missing = queued.Except(shuffled, StringComparer.Ordinal).ToArray();
        var extra = shuffled.Except(queued, StringComparer.Ordinal).ToArray();
        Assert.True(missing.Length == 0 && extra.Length == 0,
            $"the {what} differ under seed {seed}: {queued.Length} queued, {shuffled.Length} shuffled; only queued " +
            $"({missing.Length}): {string.Join(", ", missing.Take(3))}; only shuffled ({extra.Length}): {string.Join(", ", extra.Take(3))}");
    }

    private static CompilationResult Compile(TestAssets assets, string assembly, string entry, int? seed) =>
        NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], entry, "Run", [],
            Optimization: FinalWasmOptimization.Oz,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0")
        {
            ClosureOrderSeed = seed,
        });

    private static string[] Methods(CompilationResult result) =>
    [
        .. result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .Select(static body => body.Method.CanonicalName).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal),
    ];

    // The instances the generic cycle cutoff replaced with a throwing body.
    private static string[] Cut(CompilationResult result) =>
    [
        .. result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .Where(static body => body.Body.Instructions.Any(static instruction =>
                instruction.Operand is CilOperand.UserString { Value: var text } &&
                text.Contains("is not compiled: its generic instantiation grows", StringComparison.Ordinal)))
            .Select(static body => body.Method.CanonicalName).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal),
    ];
}
