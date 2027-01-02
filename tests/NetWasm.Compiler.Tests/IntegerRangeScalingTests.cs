// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Diagnostics;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// How the integer range analysis's time grows with a loop nest's depth. Each level is a counted loop C# compiles, bounded
// by the counter around it, and the innermost sums: a method of depth d has about 10d instructions and d + 1 locals, so
// the ranges it holds grow with d squared, and so may the time; more, such as cubic, is the analysis revisiting the
// nest. The timed test is excluded from normal runs.
public sealed class IntegerRangeScalingTests(ITestOutputHelper output)
{
    private static readonly AssemblyIdentity Assembly = new("fixture");

    // Doubling the depth quadruples the ranges held; the time may grow by that and a margin for noise, not by the
    // eight of cubic growth.
    [Fact]
    [Trait("Category", "Performance")]
    public void TimeGrowsWithTheRangesANestHolds()
    {
        var (shallow, deep) = (Nest(200), Nest(400));
        var analysis = IntegerRangeAnalysisFactory.Create(new StackEffectResolver(new NoCalls()), NoDeclaredValueRanges.Instance);
        var (shallowBest, deepBest) = (double.MaxValue, double.MaxValue);
        for (var run = 0; run < 5; run++)
        {
            shallowBest = Math.Min(shallowBest, Time(analysis, shallow));
            deepBest = Math.Min(deepBest, Time(analysis, deep));
        }
        output.WriteLine($"depth 200: {shallowBest:F1} ms; depth 400: {deepBest:F1} ms");

        Assert.True(deepBest < 6 * shallowBest, $"depth 400 took {deepBest:F1} ms, depth 200 {shallowBest:F1} ms");
    }

    // Counts the blocks an analysis runs.
    private sealed class CountedRunner(IRangeBlockRunner inner) : IRangeBlockRunner
    {
        public int Runs { get; private set; }

        public IEnumerable<(int Successor, RangeState State)> Run(BasicBlock block, RangeState entry, RangeRunRequest request)
        {
            Runs++;
            return inner.Run(block, entry, request);
        }
    }

    [Fact]
    public void ANestTwiceAsDeepRunsTwiceTheBlocks()
    {
        var runs = new List<int>();
        foreach (var depth in new[] { 50, 100, 200 })
        {
            var runner = new CountedRunner(new RangeBlockRunner(
                new RangeInstructionStepper(new StackEffectResolver(new NoCalls()), NoDeclaredValueRanges.Instance,
                    new RangeCalculator(new BranchDecider(new BranchNarrower())), new IdentityOperandReader(), new ComparisonTestReader(), NoSlotSums.Instance),
                new BranchNarrower()));
            var (graph, offsets) = Nest(depth);
            _ = new IntegerRangeAnalysis(new RangeSlotPlanner(new UntrackedSlotFinder()), new BlockWalker(),
                new RangeBlockOrderer(new LoopHeaderFinder()), runner, new RangeStateJoiner()).StacksAt(graph, offsets);
            runs.Add(runner.Runs);
        }
        output.WriteLine(string.Join(", ", runs));

        Assert.True(runs[1] <= 2.1 * runs[0] && runs[2] <= 2.1 * runs[1], string.Join(", ", runs));
    }

    private static double Time(IntegerRangeAnalysis analysis, (ValidatedControlFlowGraph Graph, IReadOnlySet<int> Offsets) nest)
    {
        var watch = Stopwatch.StartNew();
        _ = analysis.StacksAt(nest.Graph, nest.Offsets);
        return watch.Elapsed.TotalMilliseconds;
    }

    private static (ValidatedControlFlowGraph Graph, IReadOnlySet<int> Offsets) Nest(int depth)
    {
        var code = new CilBuilder();
        Level(code, 0, depth);
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4);
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true, signature, 1);
        ImmutableArray<CliTypeIdentity> locals = [.. Enumerable.Repeat(CliTypeIdentity.Primitive("i4", CliValueKind.I4), depth + 1)];
        var body = new CilMethodBody(method, 8, [.. locals.Select(static local => local.StackKind)],
            code.Local(CilOperation.LoadLocal, depth).Return().Build())
        {
            LocalSignatureTypes = locals,
        };
        var offsets = body.Instructions
            .Where(static instruction => instruction.Operation == CilOperation.BranchIfLessThanOrEqualSigned)
            .Select(static instruction => instruction.Offset).ToHashSet();
        return (LoopFixture.Validated(LoopFixture.Method(body)), offsets);
    }

    // for (counter = 1; counter <= the counter around it, or 100 at the top; counter++) the level inside it.
    private static void Level(CilBuilder code, int level, int depth)
    {
        if (level == depth)
        {
            code.Local(CilOperation.LoadLocal, depth).Local(CilOperation.LoadLocal, level - 1).Op(CilOperation.Add)
                .Local(CilOperation.StoreLocal, depth);
            return;
        }
        code.Op(CilOperation.LoadInt32, 1).Local(CilOperation.StoreLocal, level).Branch(CilOperation.Branch, $"test {level}")
            .Label($"body {level}");
        Level(code, level + 1, depth);
        code.Local(CilOperation.LoadLocal, level).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, level)
            .Label($"test {level}").Local(CilOperation.LoadLocal, level);
        _ = level == 0 ? code.Op(CilOperation.LoadInt32, 100) : code.Local(CilOperation.LoadLocal, level - 1);
        code.Branch(CilOperation.BranchIfLessThanOrEqualSigned, $"body {level}");
    }

    private sealed class NoCalls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }
}
