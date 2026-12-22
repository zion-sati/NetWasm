// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Quotients;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Quotients;

public sealed class ReusableRemainderFinderTests
{
    private static readonly (CilOperation, CilOperand?)[] Divide = QuotientBodies.Apply(CilOperation.Divide);
    private static readonly (CilOperation, CilOperand?)[] Remainder = QuotientBodies.Apply(CilOperation.Remainder);

    [Fact]
    public void ARemainderAfterTheDivisionTakesItsQuotient()
    {
        Assert.Equal([6, 10], Find([.. Divide, .. Remainder, .. Remainder, QuotientBodies.Return]));
        Assert.Empty(Find([.. Remainder, .. Divide, QuotientBodies.Return]));
    }

    [Fact]
    public void AStoreToAnOperandEndsTheQuotient()
    {
        Assert.Empty(Find([.. Divide, .. QuotientBodies.Store(0), .. Remainder, QuotientBodies.Return]));
        Assert.Empty(Find([.. Divide, .. QuotientBodies.Store(1), .. Remainder, QuotientBodies.Return]));
        Assert.Equal([8], Find([.. Divide, .. QuotientBodies.Store(2), .. Remainder, QuotientBodies.Return]));
        Assert.Equal([8], Find([.. Divide, QuotientBodies.Store(0)[0], (CilOperation.StoreArgument, new CilOperand.Index(0)), .. Remainder, QuotientBodies.Return]));
        Assert.Equal([10], Find([.. QuotientBodies.Store(0), .. QuotientBodies.Store(1), .. Divide, .. Remainder, QuotientBodies.Return]));
    }

    // Both arms divide, or one does.
    [Fact]
    public void EveryPathMustDivide()
    {
        Assert.Equal([13], Find([QuotientBodies.Load(0), QuotientBodies.Branch(CilOperation.BranchIfTrue, 7),
            .. Divide, QuotientBodies.Branch(CilOperation.Branch, 11), .. Divide, .. Remainder, QuotientBodies.Return]));
        Assert.Empty(Find([QuotientBodies.Load(0), QuotientBodies.Branch(CilOperation.BranchIfTrue, 6), .. Divide, .. Remainder, QuotientBodies.Return]));
    }

    // The store at the loop's end reaches the remainder at its head on the second turn.
    [Fact]
    public void ALoopsLaterTurnsCount()
    {
        (CilOperation, CilOperand?)[] Loop(int stored) => [.. Divide, .. Remainder, .. QuotientBodies.Store(stored),
            QuotientBodies.Load(0), QuotientBodies.Branch(CilOperation.BranchIfTrue, 4), QuotientBodies.Return];
        Assert.Empty(Find(Loop(1)));
        Assert.Equal([6], Find(Loop(2)));
    }

    [Fact]
    public void AHandlerStartsWithNone()
    {
        var body = QuotientBodies.Body([.. Divide, QuotientBodies.Branch(CilOperation.Leave, 10), .. Remainder, (CilOperation.EndFinally, null), .. Remainder, QuotientBodies.Return]);
        Assert.Equal([12], Find(body with { ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 5, 5, 5, null, null)] }));

        var filtered = QuotientBodies.Body([.. Divide, QuotientBodies.Branch(CilOperation.Leave, 13),
            (CilOperation.Pop, null), .. Remainder, (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), (CilOperation.EndFilter, null),
            (CilOperation.Rethrow, null), QuotientBodies.Return]);
        Assert.Empty(Find(filtered with { ExceptionRegions = [new(CilExceptionRegionKind.Filter, 0, 5, 12, 1, null, 5)] }));
    }

    [Fact]
    public void ARemainderNoPathReachesTakesNone() => Assert.Empty(Find([.. Divide, QuotientBodies.Return, .. Remainder, QuotientBodies.Return]));

    [Fact]
    public void RejectsMissingInputs()
    {
        var body = QuotientBodies.Body(QuotientBodies.Return);
        Assert.Throws<ArgumentNullException>(() => new ReusableRemainderFinder().Find(null!, QuotientBodies.Candidates(body)));
        Assert.Throws<ArgumentNullException>(() => new ReusableRemainderFinder().Find(QuotientBodies.Graph(body), null!));
    }

    private static IReadOnlyCollection<int> Find((CilOperation, CilOperand?)[] code) => Find(QuotientBodies.Body(code));

    private static IReadOnlyCollection<int> Find(CilMethodBody body) =>
        new ReusableRemainderFinder().Find(QuotientBodies.Graph(body), QuotientBodies.Candidates(body));
}
