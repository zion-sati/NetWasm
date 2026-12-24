// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.ByRefEffects;

namespace NetWasm.Compiler.GarbageCollection.Tests.ByRefEffects;

public sealed class ByRefBodyAnalyzerTests
{
    [Fact]
    public void ABodyWithExceptionRegionsMayWriteAndKeepItsCandidates()
    {
        var method = ByRefFixtures.Body(new Methods(), ByRefFixtures.Method(1, ByRefFixtures.Void), [],
            [new(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null)],
            ByRefFixtures.I(0, CilOperation.Leave, ByRefFixtures.Target(2)),
            ByRefFixtures.I(1, CilOperation.EndFinally),
            ByRefFixtures.I(2, CilOperation.Return));
        var instructions = new Recorder();

        var found = Analyze(method, instructions, 0, 3);

        ByRefFixtures.AssertEffects(found.Effects, [0, 3], [0, 3], []);
        Assert.Empty(found.Callees);
        Assert.Empty(instructions.Seen);
    }

    [Fact]
    public void AnInstructionSeesTheOriginsBeforeItAndWhatItConsumes()
    {
        var method = ByRefFixtures.Body(new Methods(), ByRefFixtures.Method(1, ByRefFixtures.Void, ByRefFixtures.Int, ByRefFixtures.Int),
            ByRefFixtures.I(0, CilOperation.LoadArgument, ByRefFixtures.Index(0)),
            ByRefFixtures.I(1, CilOperation.LoadArgument, ByRefFixtures.Index(1)),
            ByRefFixtures.I(2, CilOperation.Duplicate),
            ByRefFixtures.I(3, CilOperation.Add),
            ByRefFixtures.I(4, CilOperation.Pop),
            ByRefFixtures.I(5, CilOperation.Pop),
            ByRefFixtures.I(6, CilOperation.Return));
        var instructions = new Recorder();

        var found = Analyze(method, instructions);

        // Each instruction's result has its own offset as its origin.
        Assert.Equal(["0: | ", "1: 0 | ", "2: 0 1 | ", "3: 0 1 2 | 1 2", "4: 0 3 | 3", "5: 0 | 0", "6: | "], instructions.Seen);
        ByRefFixtures.AssertEffects(found.Effects, [0, 1, 2, 3, 4, 5, 6], [], []);
        Assert.Equal(["Callee"], found.Callees);
    }

    [Fact]
    public void OnlyAnAddressLocalKeepsTheOriginsStoredInIt()
    {
        var method = ByRefFixtures.Body(new Methods(), ByRefFixtures.Method(1, ByRefFixtures.Void, ByRefFixtures.PairAddress, ByRefFixtures.Int),
            [ByRefFixtures.PairAddress, ByRefFixtures.Int], [],
            ByRefFixtures.I(0, CilOperation.LoadArgument, ByRefFixtures.Index(0)),
            ByRefFixtures.I(1, CilOperation.StoreLocal, ByRefFixtures.Index(0)),
            ByRefFixtures.I(2, CilOperation.LoadArgument, ByRefFixtures.Index(1)),
            ByRefFixtures.I(3, CilOperation.StoreLocal, ByRefFixtures.Index(1)),
            ByRefFixtures.I(4, CilOperation.Return));
        var instructions = new Recorder();

        Analyze(method, instructions);

        Assert.Equal("0;", instructions.Locals[^1]);
    }

    [Fact]
    public void ALoopIsReadAgainUntilItsOriginsStopGrowing()
    {
        var method = ByRefFixtures.Body(new Methods(),
            ByRefFixtures.Method(1, ByRefFixtures.Void, ByRefFixtures.PairAddress, ByRefFixtures.Int), [ByRefFixtures.PairAddress], [],
            ByRefFixtures.I(0, CilOperation.LoadArgument, ByRefFixtures.Index(0)),
            ByRefFixtures.I(1, CilOperation.StoreLocal, ByRefFixtures.Index(0)),
            ByRefFixtures.I(2, CilOperation.LoadArgument, ByRefFixtures.Index(1)),
            ByRefFixtures.I(3, CilOperation.BranchIfFalse, ByRefFixtures.Target(7)),
            ByRefFixtures.I(4, CilOperation.LoadArgument, ByRefFixtures.Index(0)),
            ByRefFixtures.I(5, CilOperation.StoreLocal, ByRefFixtures.Index(0)),
            ByRefFixtures.I(6, CilOperation.Branch, ByRefFixtures.Target(2)),
            ByRefFixtures.I(7, CilOperation.Return));
        var instructions = new Recorder();

        Analyze(method, instructions);

        Assert.Equal("0 4", instructions.Locals[instructions.Seen.FindLastIndex(seen => seen.StartsWith("7:", StringComparison.Ordinal))]);
        Assert.Equal(2, instructions.Seen.Count(seen => seen.StartsWith("4:", StringComparison.Ordinal)));
    }

    [Fact]
    public void RejectsMissingDependencies()
    {
        Assert.Throws<ArgumentNullException>(() => new ByRefBodyAnalyzer(null!, new ProducedValueCounter(new Methods())));
        Assert.Throws<ArgumentNullException>(() => new ByRefBodyAnalyzer(new Recorder(), null!));
    }

    private static ByRefBodyEffects Analyze(ManagedMethodBody method, Recorder instructions, params int[] candidates) =>
        new ByRefBodyAnalyzer(instructions, new ProducedValueCounter(new Methods())).Analyze(ByRefFixtures.Request(method, candidates));

    // Marks each instruction's offset written, and gives it as the origin of what it leaves.
    private sealed class Recorder : IByRefInstructionApplier
    {
        public List<string> Seen { get; } = [];
        public List<string> Locals { get; } = [];

        public ImmutableHashSet<int> Apply(AliasState state, ByRefEffectMarks marks)
        {
            Seen.Add($"{state.Instruction.Offset}: {Show(" ", state.Stack)}{(state.Stack.Count == 0 ? "" : " ")}| {Show(" ", state.Consumed)}");
            Locals.Add(Show(";", state.Locals));
            marks.Write([state.Instruction.Offset]);
            marks.Callees.Add("Callee");
            return [state.Instruction.Offset];
        }

        private static string Show(string separator, IReadOnlyList<ImmutableHashSet<int>> values) =>
            string.Join(separator, values.Select(origins => string.Join(" ", origins.Order())));
    }
}
