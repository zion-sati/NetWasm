// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals;

using static LoopLayouts;

public sealed class EarliestReturnFinderTests
{
    private const int None = int.MaxValue;

    [Fact]
    public void BranchesAheadCountForWhatComesBeforeThem() => Assert.Equal([1, 1, 1, 5, None, None], Find([],
        Op(CilOperation.Nop), Op(CilOperation.Nop), Int(0), To(CilOperation.BranchIfTrue, 1), To(CilOperation.Branch, 5), Op(CilOperation.Return)));

    // Every instruction of the block may go to its handler, which lies ahead of all of them here.
    [Fact]
    public void AProtectedBlockGoesToItsHandler() => Assert.Equal([1, 1, 1, 1, None, None], Find([Catch(3, 2, 1, 2)],
        To(CilOperation.Branch, 3), Op(CilOperation.Pop), To(CilOperation.Leave, 5), Op(CilOperation.Nop), To(CilOperation.Leave, 5),
        Op(CilOperation.Return)));

    [Fact]
    public void AFilterRunsBeforeItsHandler() => Assert.Equal([1, 1, 1, 1, 1, None], Find(
        [new CilExceptionRegion(CilExceptionRegionKind.Filter, 4, 2, 2, 2, null, 1)],
        To(CilOperation.Branch, 4), Op(CilOperation.EndFilter), Op(CilOperation.Pop), To(CilOperation.Leave, 4), Op(CilOperation.Nop),
        Op(CilOperation.Return)));

    [Fact]
    public void RejectsAMissingLayout() => Assert.Throws<ArgumentNullException>(() => new EarliestReturnFinder().Find(null!, []));

    private static int[] Find(CilExceptionRegion[] regions, params (CilOperation Operation, CilOperand Operand)[] code) =>
        new EarliestReturnFinder().Find(LayoutOf(regions, code), [.. regions]);
}
