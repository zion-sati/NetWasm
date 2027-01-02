// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.StateThreading.Entries;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading.Entries;

using static SequenceMachines;

public sealed class BusyLocalAnalyzerTests
{
    private const int First = 0;
    private const int Second = 1;
    private const int Another = 2;

    // Stores a null, which gives the handler nothing to do, or a value of argument 0, which does.
    private static IntegerCode Null(IntegerCode code, int local) => code.Op(CilOperation.LoadNull).Store(local);

    private static IntegerCode Something(IntegerCode code, int local) => code.Load(Another).Store(local);

    // The locals that are busy where the block at each label starts, or null where nothing leads there.
    private static int[]?[] Busy(IntegerCode code, params string[] labels) => Busy(code, static _ => [], labels);

    private static int[]?[] Busy(IntegerCode code, Func<IntegerCode, CilExceptionRegion[]> regions, string[] labels)
    {
        var graph = Graphs.Build(code.Op(CilOperation.Return).Body([CliValueKind.ManagedReference, CliValueKind.ManagedReference, CliValueKind.ManagedReference], regions));
        var instructions = graph.MethodBody.Instructions;
        var idle = instructions.Where((instruction, index) => index > 0 && instruction.Operation == CilOperation.StoreLocal &&
            instructions[index - 1].Operation == CilOperation.LoadNull).Select(static store => store.Offset).ToImmutableHashSet();

        var busy = new BusyLocalAnalyzer().Analyze(graph, new([First, Second], idle, Clears: false));

        return [.. labels.Select(label => busy.GetValueOrDefault(graph.GetBlockAtOffset(code[label]).Index)?.Order().ToArray())];
    }

    // The method may be entered with anything in them. A local the handler does not test is none of them.
    [Fact]
    public void ALocalIsBusyFromAStoreOfSomethingToOneOfNothing()
    {
        var code = Something(Null(Null(new IntegerCode().Go(CilOperation.Branch, "start").Label("start"), First), Second).Go(CilOperation.Branch, "idle").Label("idle"), Second);
        code = Null(Null(code.Go(CilOperation.Branch, "busy").Label("busy"), Second), Another).Go(CilOperation.Branch, "again").Label("again");

        Assert.Equal([[First, Second], [], [Second], []], Busy(code, "start", "idle", "busy", "again"));
    }

    // One way to the join stores something, and the loop brings what its end stored back to its start.
    [Fact]
    public void ALocalIsBusyWhereAnyWayLeavesItSo()
    {
        var code = Null(Null(new IntegerCode(), First), Second).Go(CilOperation.Branch, "loop").Label("loop").Arg(0).Go(CilOperation.BranchIfTrue, "join");
        code = Something(Something(code, First).Go(CilOperation.Branch, "join").Label("join"), Second).Arg(1).Go(CilOperation.BranchIfTrue, "loop").Label("end");

        Assert.Equal([[First, Second], [First, Second], [First, Second]], Busy(code, "loop", "join", "end"));
    }

    // Each of two ways stores something to one of them.
    [Fact]
    public void EveryWayAddsItsOwn()
    {
        var code = Null(Null(new IntegerCode(), First), Second).Arg(0).Go(CilOperation.BranchIfTrue, "other");
        code = Something(Something(code, First).Go(CilOperation.Branch, "join").Label("other"), Second).Go(CilOperation.Branch, "join").Label("join");

        Assert.Equal([[First, Second]], Busy(code, "join"));
    }

    // The exception may come from before the stores, so what the handler goes on to may find anything.
    [Fact]
    public void AHandlerMayFindEveryLocalBusy()
    {
        var code = Null(Null(new IntegerCode().Op(CilOperation.Nop).Label("try"), First), Second).Go(CilOperation.Leave, "end").Label("catch").Op(CilOperation.Pop)
            .Go(CilOperation.Leave, "end").Label("handled").Op(CilOperation.Nop).Label("end");

        Assert.Equal([[First, Second], [First, Second]], Busy(code, static code => [Region(CilExceptionRegionKind.Catch, code, "try", "catch", "handled") with
        {
            CatchType = new EntityKey(new AssemblyIdentity("fixture"), 0x02000003),
        }], ["catch", "end"]));
    }

    [Fact]
    public void CodeNothingLeadsToHasNoAnswer() =>
        Assert.Equal([null], Busy(new IntegerCode().Go(CilOperation.Branch, "end").Label("dead").Op(CilOperation.Nop).Label("end"), "dead"));

    [Fact]
    public void AGraphIsRequired() => Assert.Throws<ArgumentNullException>(() => new BusyLocalAnalyzer().Analyze(null!, default));
}
