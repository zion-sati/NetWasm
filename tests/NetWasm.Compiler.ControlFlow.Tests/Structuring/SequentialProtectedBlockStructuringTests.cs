// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

using static ControlFlowTestSupport;

// A row of protected blocks, each of whose catch leaves to code that jumps to the method's shared exit, past the blocks
// after it: each block's continuations need a dispatcher over the code to the method's end, which holds the later blocks.
// Only the first block's is laid out; the others are laid out inside it. Building every block's dispatcher before
// knowing that, and listing every block to the method's end for each continuation, made structuring cost the square
// of the row's length: 1,000 blocks took 8.5 s, against 0.5 s now.
public sealed class SequentialProtectedBlockStructuringTests
{
    [Fact]
    public void ARowOfBlocksWhoseContinuationsRunToTheMethodsEndStructuresInLinearTime()
    {
        const int blocks = 3_000;
        var body = Row(blocks);
        var started = System.Diagnostics.Stopwatch.StartNew();

        var method = Structurize(body);

        Assert.InRange(started.Elapsed.TotalSeconds, 0, 20);
        Assert.Equal(blocks, method.TopLevelExceptionGroups.Length);
    }

    // Twice the row structures with about twice the allocation. Each domain's dominance analysis gathered every
    // handler's first block from all of the method's exception regions, so a row of n handlers cost n times n.
    [Fact]
    public void DoublingTheRowAboutDoublesTheStructuringWork()
    {
        Allocated(16);
        var shorter = Allocated(1_000);
        var longer = Allocated(2_000);

        Assert.InRange((double)longer / shorter, 1.5, 2.5);
    }

    private static long Allocated(int blocks)
    {
        var body = Row(blocks);
        var before = GC.GetAllocatedBytesForCurrentThread();
        Structurize(body);
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    // Block k: try { if (x != 0) goto Early; } catch { } goto Next; Early: goto Exit; Next: nop, then block k + 1.
    // Exit: return.
    private static CilMethodBody Row(int blocks)
    {
        const int size = 8;
        var exit = blocks * size;
        var instructions = new List<CilInstruction>(exit + 1);
        var regions = ImmutableArray.CreateBuilder<CilExceptionRegion>(blocks);
        for (var block = 0; block < blocks; block++)
        {
            var start = block * size;
            var next = start + 7;
            instructions.Add(I(start, CilOperation.LoadArgument, new CilOperand.Index(0)));
            instructions.Add(I(start + 1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(start + 3)));
            instructions.Add(I(start + 2, CilOperation.Leave, new CilOperand.BranchTarget(start + 6)));
            instructions.Add(I(start + 3, CilOperation.Leave, new CilOperand.BranchTarget(next)));
            instructions.Add(I(start + 4, CilOperation.Pop));
            instructions.Add(I(start + 5, CilOperation.Leave, new CilOperand.BranchTarget(next)));
            instructions.Add(I(start + 6, CilOperation.Branch, new CilOperand.BranchTarget(exit)));
            instructions.Add(I(next, CilOperation.Nop));
            regions.Add(new CilExceptionRegion(CilExceptionRegionKind.Catch, start, 4, start + 4, 2, Key(0x02000002), null));
        }
        instructions.Add(I(exit, CilOperation.Return));
        return Body(CliValueKind.Void, 1, [], [.. instructions]) with { ExceptionRegions = regions.ToImmutable() };
    }
}
