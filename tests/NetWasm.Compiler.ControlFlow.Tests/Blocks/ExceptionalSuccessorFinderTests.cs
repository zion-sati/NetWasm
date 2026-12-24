// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ControlFlow.Blocks;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.Blocks.BlockFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Blocks;

public sealed class ExceptionalSuccessorFinderTests
{
    private readonly ExceptionalSuccessorFinder _finder = new(new ExceptionalTransferClassifier());

    private int[][] Successors(CutBlocks cut, params CilExceptionRegion[] regions)
    {
        var body = Method([.. cut.Blocks.SelectMany(block => block.Instructions)]) with { ExceptionRegions = [.. regions] };
        return [.. _finder.Find(body, cut).Select(x => x.ToArray())];
    }

    // Blocks: 0 the try (offsets 0 and 1), then three one-instruction blocks to jump to.
    private static CutBlocks Throwing() => Cut(
        [I(0, CilOperation.Nop), I(1, CilOperation.Throw)],
        [I(2, CilOperation.Nop)],
        [I(3, CilOperation.Nop)],
        [I(4, CilOperation.Nop)]);

    [Fact]
    public void ABlockThatMayThrowGoesToItsHandler() =>
        Assert.Equal([1], Successors(Throwing(), Catch(0, 2, 2))[0]);

    [Fact]
    public void AFilterIsEnteredBeforeItsHandler() =>
        Assert.Equal([2], Successors(Throwing(), Filtered(0, 2, 3, 4))[0]);

    [Fact]
    public void HandlersAreDistinctAndInOrder() =>
        Assert.Equal([1, 3], Successors(Throwing(), Catch(0, 2, 4), Catch(1, 1, 2), Catch(1, 1, 4))[0]);

    [Fact]
    public void ATryThatEndsBeforeTheThrowingInstructionReachesNothing() =>
        Assert.Empty(Successors(Throwing(), Catch(0, 1, 2))[0]);

    [Fact]
    public void ATryThatStartsAfterTheThrowingInstructionReachesNothing()
    {
        var cut = Cut([I(0, CilOperation.Throw), I(1, CilOperation.Nop)], [I(2, CilOperation.Nop)]);

        Assert.Empty(Successors(cut, Catch(1, 1, 2))[0]);
    }

    [Fact]
    public void ABlockThatCannotThrowReachesNothingAndATryEndsWithItsRange()
    {
        var successors = Successors(Throwing(), Catch(0, 2, 2), Catch(2, 1, 3));

        Assert.Empty(successors[1]);
        Assert.Empty(successors[2]);
    }
}
