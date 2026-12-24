// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.FieldLoadReuse.FieldReuseFixtures;

namespace NetWasm.Compiler.Tests.Analysis.FieldLoadReuse;

public sealed class AvailableFieldReadFinderTests
{
    private readonly FieldLoadKeys _keys = new([Key(null, S)]);
    private readonly Rule _rule = new();

    // The reads of S among the instructions, where the listed ones kill it.
    private int[] Find(CilMethodBody body, int[] kills, ExceptionalFlow? flow = null)
    {
        var reads = body.Instructions.Select((instruction, index) => (instruction, index))
            .Where(pair => pair.instruction.Operation == CilOperation.LoadStaticField).Select(pair => pair.index).ToArray();
        var finder = new AvailableFieldReadFinder(_rule, new InOrder());
        return [.. finder.Find(Graph(body), flow ?? new([], [], []), body.Instructions, new Effects(kills),
            FieldLoadAvailability.None(_keys), reads.ToDictionary(index => index, _ => 0), reads).Order()];
    }

    private static CilBuilder Read(CilBuilder code) => code.Op(CilOperation.LoadStaticField, On(S));

    [Fact]
    public void AReadAfterAnotherIsAvailableUntilSomethingKillsIt()
    {
        var code = Read(Read(Read(new CilBuilder()).Op(CilOperation.Nop))).Return();

        Assert.Equal([2, 3], Find(Body(code), kills: []));
        Assert.Equal([3], Find(Body(code), kills: [1]));
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(3, false)]
    [InlineData(5, false)]
    public void AJoinHoldsWhatEveryArmLeaves(int kill, bool available)
    {
        // 0 read, 1 ldc, 2 brtrue 5, 3 nop, 4 br 6, 5 nop, 6 read, 7 ret
        var body = Body(Read(Read(new CilBuilder()).Op(CilOperation.LoadInt32, 0).Branch(CilOperation.BranchIfTrue, "other")
            .Op(CilOperation.Nop).Branch(CilOperation.Branch, "join")
            .Label("other").Op(CilOperation.Nop).Label("join")).Return());

        Assert.Equal(available ? [6] : [], Find(body, kills: [kill]));
    }

    [Fact]
    public void ALoopThatKillsLosesWhatItEnteredWith()
    {
        // 0 read, 1 read, 2 nop, 3 ldc, 4 brtrue 1
        var body = Body(Read(Read(new CilBuilder()).Label("head")).Op(CilOperation.Nop)
            .Op(CilOperation.LoadInt32, 0).Branch(CilOperation.BranchIfTrue, "head").Return());

        Assert.Equal([1], Find(body, kills: []));
        Assert.Empty(Find(body, kills: [2]));
    }

    [Fact]
    public void AHandlerAndALeaveOutOfAFinallyStartWithNothing()
    {
        // 0 read, 1 br 2, 2 read, 3 ret
        var body = Body(Read(Read(new CilBuilder()).Branch(CilOperation.Branch, "next").Label("next")).Return());
        var graph = Graph(body);
        var next = graph.Successors[graph.Entry.Index].Single();

        Assert.Equal([2], Find(body, kills: []));
        Assert.Empty(Find(body, kills: [], new([next], [], [])));
        Assert.Empty(Find(body, kills: [], new([], [(graph.Entry.Index, next)], [])));
    }

    [Theory]
    [InlineData("transfer")]
    [InlineData("order")]
    public void CollaboratorsAreRequired(string missing) => Assert.Equal(missing, Assert.Throws<ArgumentNullException>(
        () => new AvailableFieldReadFinder(
            missing == "transfer" ? null! : _rule, missing == "order" ? null! : new InOrder())).ParamName);

    // An instruction of the killing effect drops everything; a read makes its key.
    private sealed class Rule : IFieldLoadAvailabilityTransfer
    {
        public FieldLoadAvailability Transfer(
            FieldLoadAvailability available, FieldLoadAvailability nothing, FieldLoadEffect effect, int? made)
        {
            var left = effect is FieldLoadEffect.Everything ? nothing : available;
            return made is { } key ? left.With(key) : left;
        }
    }

    private sealed class Effects(int[] kills) : IFieldLoadEffects
    {
        public FieldLoadEffect Of(int index) =>
            kills.Contains(index) ? FieldLoadEffect.Everything.Instance : FieldLoadEffect.None.Instance;
    }

    private sealed class InOrder : IReversePostorderPlacer
    {
        public int[] Place(ControlFlowGraph graph, IReadOnlyList<int> roots) => [.. Enumerable.Range(0, graph.Blocks.Length)];
    }
}
