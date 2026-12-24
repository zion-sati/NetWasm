// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Inlining.Expansion;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.Expansion;

public sealed class OffsetRemapperTests
{
    private static readonly Dictionary<int, int> Offsets = new() { [0] = 0, [2] = 5, [4] = 9, [6] = 11, [8] = 20 };
    private static readonly InstructionOffsetResolver Landings = new();

    [Fact]
    public void AnOffsetResolvesOnlyToAnInstruction()
    {
        Assert.Equal(5, Landings.Resolve(2, Offsets));
        Assert.Equal("Inline branch target does not identify an instruction boundary.",
            Assert.Throws<InvalidOperationException>(() => Landings.Resolve(3, Offsets)).Message);
        Assert.Throws<ArgumentNullException>(() => Landings.Resolve(0, null!));
    }

    [Fact]
    public void OnlyABranchTargetMoves()
    {
        var branches = new BranchTargetRemapper(Landings);
        Assert.Equal(Target(9), branches.Remap(Target(4), Offsets));
        Assert.Equal(Local(4), branches.Remap(Local(4), Offsets));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(4, 9)]
    public void ARegionKeepsItsCode(int? filter, int? landed)
    {
        var region = new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 2, 6, 2, null, filter);

        Assert.Equal(region with { TryLength = 5, HandlerOffset = 11, HandlerLength = 9, FilterOffset = landed },
            new ExceptionRegionRemapper(Landings).Remap(region, Offsets));
        Assert.Throws<ArgumentNullException>(() => new ExceptionRegionRemapper(Landings).Remap(null!, Offsets));
    }
}
