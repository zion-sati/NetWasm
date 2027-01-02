// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals.FieldLocalsKit;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals;

public sealed class CaughtInstructionFinderTests
{
    // The loop's jump is instruction 2 and its last branch instruction 13.
    [Theory]
    [InlineData("no block", "")]
    [InlineData("a block in the loop", "4 5", 4, 2)]
    [InlineData("two blocks in the loop", "4 5 7", 4, 2, 7, 1)]
    [InlineData("a block in another", "4 5 6 7", 4, 4, 5, 1)]
    [InlineData("a block around the loop", "", 0, 15)]
    [InlineData("a block that is the loop", "", 2, 12)]
    [InlineData("a block around the loop and one in it", "6", 0, 15, 6, 1)]
    [InlineData("a block from ahead of the loop into it", "3 4", 1, 4)]
    [InlineData("a block from the loop on past it", "12 13", 12, 3)]
    [InlineData("a block ahead of the loop", "", 0, 2)]
    [InlineData("a block after the loop", "", 14, 1)]
    public void AnInstructionIsCaughtByABlockThatDoesNotHoldTheLoop(string shape, string expected, params int[] blocks)
    {
        var body = Body(static code => code.Loop(2, static inner => inner.Of(0).Read(Count).Drop().Op(CilOperation.Nop)).Int(0).Return(),
            [.. blocks.Chunk(2).Select(static block => new CilExceptionRegion(CilExceptionRegionKind.Catch, block[0], block[1], 20, 1, null, null))]);
        var loop = new RoslynLoopFinder().Find(
            new MethodBranchLayoutReader(new NonFallthroughEntryFinder()).Read(body with { ExceptionRegions = [] })).Single();

        var caught = new CaughtInstructionFinder().Find(body, loop);

        Assert.Equal((2, 13), (loop.Jump, loop.End));
        Assert.Equal(loop.End - loop.Jump, caught.Length);
        Assert.True(expected == string.Join(' ', Enumerable.Range(0, caught.Length).Where(index => caught[index]).Select(index => index + 3)), shape);
    }

    [Fact]
    public void RejectsAMissingBody() => Assert.Throws<ArgumentNullException>(() => new CaughtInstructionFinder().Find(null!, default));
}
