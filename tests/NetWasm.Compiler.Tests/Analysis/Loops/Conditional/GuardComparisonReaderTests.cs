// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.Conditional;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Conditional;

public sealed class GuardComparisonReaderTests
{
    private static readonly GuardComparisonReader Reader = new(new ComparisonTestReader());

    // What comes before the start belongs to another condition, so its comparison is not this one's.
    [Theory]
    [InlineData(0, "Greater 0..1")]
    [InlineData(1, "Greater 1..1")]
    [InlineData(2, "NotEqual 2..3, against zero")]
    [InlineData(3, "NotEqual 3..3, against zero")]
    public void AComparisonAheadOfTheStartIsNotRead(int start, string expected)
    {
        CilInstruction[] body = [I(CilOperation.Nop), I(CilOperation.CompareGreaterThanSigned), I(CilOperation.Nop), I(CilOperation.BranchIfTrue)];

        var read = Assert.Single(Reader.Read(body, start, new LoopGuard(3, Taken: true)));

        Assert.Equal(expected, $"{read.Test.Relation} {read.Start}..{read.End}{(read.AgainstZero ? ", against zero" : "")}");
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new GuardComparisonReader(null!));
        Assert.Throws<ArgumentNullException>(() => Reader.Read(null!, 0, default));
    }

    private static CilInstruction I(CilOperation operation) => new(0, 1, operation, new CilOperand.None());
}
