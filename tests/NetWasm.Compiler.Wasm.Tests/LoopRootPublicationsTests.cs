// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods.LoopRoots;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class LoopRootPublicationsTests
{
    private static readonly LoopRootPublication Inner = Loop(2, 2, 3);
    private static readonly LoopRootPublication Outer = Loop(1, 1, 2, 3, 4);

    private static LoopRootPublication Loop(int label, params int[] blocks) =>
        new(new StructuredLabeledLoop(new(label), StructuredSequence.Empty), [.. blocks.Select(static block => new StructuredBlockId(block))],
            [new(label, new(RootSourceKind.Local, label))]);

    [Theory]
    [InlineData(1, new[] { 1 })]
    [InlineData(2, new[] { 1, 2 })]
    [InlineData(5, new int[0])]
    public void ABlockIsInEachLoopAroundIt(int block, int[] expected)
    {
        var loops = new LoopRootPublications([Inner, Outer]);

        Assert.Equal(expected, loops.ByBlock[new(block)].Select(static loop => loop.Roots[0].Slot).Order());
    }

    // The loop itself, not one that equals it.
    [Fact]
    public void ALoopsWritesAreFoundByTheLoop()
    {
        var loops = new LoopRootPublications([Inner, Outer]);

        Assert.Same(Inner, loops.ByRegion[Inner.Region]);
        Assert.Same(Outer, loops.ByRegion[Outer.Region]);
        Assert.False(loops.ByRegion.ContainsKey(new StructuredLabeledLoop(new(2), StructuredSequence.Empty)));
        Assert.Empty(LoopRootPublications.Empty.ByRegion);
    }
}
