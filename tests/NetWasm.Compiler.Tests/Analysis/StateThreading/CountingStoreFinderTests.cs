// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.StateThreading;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading;

public sealed class CountingStoreFinderTests
{
    private static int[] Find(IntegerCode code) => [.. new CountingStoreFinder().Find(code.Zeroed().Instructions).Order()];

    [Theory]
    [InlineData(CilOperation.Add, new[] { 5 })]
    [InlineData(CilOperation.Subtract, new[] { 5 })]
    [InlineData(CilOperation.Multiply, new int[0])]
    public void AStoreOfItsOwnLocalAndAConstantCounts(CilOperation operation, int[] expected) =>
        Assert.Equal(expected, Find(new IntegerCode().Op(CilOperation.Nop).Load(1).Ld(1).Op(CilOperation.Nop).Op(operation).Store(1)));

    [Fact]
    public void AnyOtherStoreDoesNot()
    {
        Assert.Empty(Find(new IntegerCode().Load(0).Ld(1).Op(CilOperation.Add).Store(1)));
        Assert.Empty(Find(new IntegerCode().Load(1).Arg(0).Op(CilOperation.Add).Store(1)));
        Assert.Empty(Find(new IntegerCode().Arg(1).Ld(1).Op(CilOperation.Add).Store(1)));
        Assert.Empty(Find(new IntegerCode().Load(1).Ld(1).Op(CilOperation.Add).Op(CilOperation.StoreArgument, 1)));
        Assert.Empty(Find(new IntegerCode().Ld(1).Op(CilOperation.Add).Store(1)));
        Assert.Empty(new NoCountingStores().Find(new IntegerCode().Load(1).Ld(1).Op(CilOperation.Add).Store(1).Zeroed().Instructions));
    }
}
