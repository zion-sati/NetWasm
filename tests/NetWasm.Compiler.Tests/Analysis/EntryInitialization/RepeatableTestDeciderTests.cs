// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.EntryInitialization;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.EntryInitialization.EntryInitializationFixture;

namespace NetWasm.Compiler.Tests.Analysis.EntryInitialization;

public sealed class RepeatableTestDeciderTests
{
    private static readonly CilInstruction Load = Op(CilOperation.LoadLocal);

    [Fact]
    public void ATestOfValuesItPushesItselfIsRepeatable()
    {
        Assert.True(Decide(Load, Branch(CilOperation.BranchIfTrue, 0)));
        Assert.True(Decide(Load, Op(CilOperation.LoadArgument), Branch(CilOperation.BranchIfLessThanSigned, 0)));
        Assert.True(Decide(Load, Op(CilOperation.Duplicate), Op(CilOperation.Add), Op(CilOperation.ConvertInt64), Branch(CilOperation.BranchIfFalse, 0)));
        Assert.True(Decide(Load, Op(CilOperation.LoadNull), Op(CilOperation.CompareEqual), Branch(CilOperation.BranchIfTrue, 0)));
    }

    [Theory]
    [InlineData(CilOperation.StoreLocal)]
    [InlineData(CilOperation.Divide)]
    [InlineData(CilOperation.LoadStaticFieldAddress)]
    [InlineData(CilOperation.Call)]
    public void ATestThatWritesThrowsOrReadsMoreIsNot(CilOperation operation) =>
        Assert.False(Decide(Load, Load, Op(operation), Branch(CilOperation.BranchIfTrue, 0)));

    [Fact]
    public void ATestThatTakesOrLeavesAValueIsNot()
    {
        Assert.False(Decide(Branch(CilOperation.BranchIfTrue, 0)));
        Assert.False(Decide(Load, Load, Branch(CilOperation.BranchIfTrue, 0)));
    }

    [Fact]
    public void AHeaderIsRequired() => Assert.Throws<ArgumentNullException>("header", () => new RepeatableTestDecider().IsRepeatable(null!));

    private static bool Decide(params CilInstruction[] header) => new RepeatableTestDecider().IsRepeatable(header);
}
