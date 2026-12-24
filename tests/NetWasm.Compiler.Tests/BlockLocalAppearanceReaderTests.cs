// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.SlotSharingFixtures;

namespace NetWasm.Compiler.Tests;

// The blocks each candidate local appears in, and the candidates a block reads before it writes.
public sealed class BlockLocalAppearanceReaderTests
{
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();

    // Block 0 writes and reads local 0 and writes local 1; block 1 (after the branch) writes local 0 again.
    [Fact]
    public void EachCandidateIsListedByTheBlocksItAppearsIn()
    {
        var code = new CilBuilder()
            .Op(CilOperation.LoadInt32, 1).Local(CilOperation.StoreLocal, 0).Local(CilOperation.LoadLocal, 0).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Branch(CilOperation.BranchIfFalse, "other")
            .Return()
            .Label("other")
            .Op(CilOperation.LoadInt32, 2).Local(CilOperation.StoreLocal, 0).Local(CilOperation.LoadLocal, 0).Return()
            .Build();
        var body = Body([IntType, IntType, IntType], code);

        var read = Reader().Read(body, Locals(true, true, true));

        Assert.Equal([true, true, true], read.Candidates);
        Assert.Equal([0, 2], read.Blocks[0]);
        Assert.Equal([0], read.Blocks[1]);
        Assert.Null(read.Blocks[2]);
    }

    [Fact]
    public void ALocalReadBeforeItIsWrittenStopsBeingACandidate()
    {
        var code = new CilBuilder()
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.Pop)
            .Op(CilOperation.LoadInt32, 1).Local(CilOperation.StoreLocal, 1).Local(CilOperation.LoadLocal, 1).Return()
            .Build();

        var read = Reader().Read(Body([IntType, IntType], code), Locals(true, true));

        Assert.Equal([false, true], read.Candidates);
        Assert.Null(read.Blocks[0]);
        Assert.Equal([0], read.Blocks[1]);
    }

    [Fact]
    public void ALocalThatIsNoCandidateIsLeftAlone()
    {
        var code = new CilBuilder()
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.Pop)
            .Op(CilOperation.LoadInt32, 1).Local(CilOperation.StoreLocal, 0).Return()
            .Build();

        var read = Reader().Read(Body([IntType, IntType], code), Locals(false, true));

        Assert.Equal([false, true], read.Candidates);
        Assert.Null(read.Blocks[0]);
    }

    [Fact]
    public void TheCandidatesItWasGivenAreNotChanged()
    {
        var code = new CilBuilder().Local(CilOperation.LoadLocal, 0).Op(CilOperation.Pop).Return().Build();
        var locals = Locals(true, true);

        _ = Reader().Read(Body([IntType, IntType], code), locals);

        Assert.Equal([true, true], locals.Candidates);
    }

    [Fact]
    public void RejectsMissingDependenciesAndArguments()
    {
        var body = Body([IntType], new CilBuilder().Return().Build());

        Assert.Throws<ArgumentNullException>(() => new BlockLocalAppearanceReader(null!));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!, Locals(true)));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(body, null!));
    }

    private static BlockLocalAppearanceReader Reader() => new(Graphs);

    private static ShareableLocals Locals(params bool[] candidates) =>
        new(candidates, [.. candidates.Select(_ => (CliValueKind.I4, IntType))]);
}
