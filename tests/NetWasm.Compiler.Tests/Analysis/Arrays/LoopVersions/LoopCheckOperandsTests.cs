// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Arrays.LoopVersions;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Arrays.LoopVersions.LoopVersionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Arrays.LoopVersions;

public sealed class LoopCheckOperandsTests
{
    [Theory]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, true, true)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, true, true)]
    [InlineData(CilOperation.BranchIfLessThanSigned, true, false)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned, true, false)]
    [InlineData(CilOperation.Add, false, false)]
    public void TellsTheCompareBranches(CilOperation operation, bool ints, bool ofNoSign)
    {
        var candidate = Candidate(Read(0), Read(3), operation);

        Assert.Equal(ints, LoopCheckOperands.ComparesInts(candidate));
        Assert.Equal(ofNoSign, LoopCheckOperands.ComparesUnsignedInts(candidate));
    }

    [Theory]
    [InlineData(CliValueKind.I8, CliValueKind.I4)]
    [InlineData(CliValueKind.I4, CliValueKind.I8)]
    public void RequiresTwoInts(CliValueKind first, CliValueKind second) =>
        Assert.False(LoopCheckOperands.ComparesInts(Candidate(Read(0), Read(3), first: first, second: second)));

    [Fact]
    public void ReadsTheLengthLocal() => Assert.Equal(3, LoopCheckOperands.Length(Candidate(Read(0), Read(3))));

    public static TheoryData<int?, int, bool, bool, int?, int?> NotALength => new()
    {
        { null, 0, false, false, null, null },
        { 3, 1, false, false, null, null },
        { 3, 0, true, false, null, null },
        { 3, 0, false, true, null, null },
        { 3, 0, false, false, 1, null },
        { 3, 0, false, false, null, 1 },
    };

    [Theory]
    [MemberData(nameof(NotALength))]
    public void TakesOnlyALocalReadAsItIsForALength(int? local, int offset, bool constant, bool length, int? other, int? term)
    {
        var origin = new ValueOrigin(local, offset, constant, length, other, term);

        Assert.Null(LoopCheckOperands.Length(Candidate(Read(0), origin)));
    }
}
