// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Inlining.ArgumentUses;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.ArgumentUses;

public sealed class ExposedSlotFinderTests
{
    private static readonly CilMethodBody Addresses = Body([Point, Integer],
    [
        I(0, CilOperation.LoadLocalAddress, Local(1)), I(1, CilOperation.Pop),
        I(2, CilOperation.LoadArgumentAddress, Local(0)), I(3, CilOperation.Pop),
        I(4, CilOperation.LoadLocal, Local(0)), I(5, CilOperation.Return),
    ]);

    [Fact]
    public void AnAddressTakenExposesItsSlotUnlessItOnlyReadsAField()
    {
        Assert.Equal([(false, 1), (true, 0)], new ExposedSlotFinder(new GivenFieldReads(false)).Find(Addresses));
        var reads = new GivenFieldReads(true);
        Assert.Empty(new ExposedSlotFinder(reads).Find(Addresses));
        Assert.Equal([0, 2], reads.Asked);
    }

    [Fact]
    public void ItNeedsABody() => Assert.Throws<ArgumentNullException>(() => new ExposedSlotFinder(new GivenFieldReads(true)).Find(null!));
}
