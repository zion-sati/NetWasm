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

public sealed class SpanRangeCheckCollectorTests
{
    private readonly SpanRangeCheckCollector _collector = new();
    private readonly LoopCheckSet _set = new();

    // start + index, in either order, within the lookahead of 1.
    [Theory]
    [InlineData(Start, Counter, 0)]
    [InlineData(Counter, Start, 1)]
    public void RangesACheckWithinTheLookahead(int local, int other, int offset)
    {
        Assert.True(_collector.Collect(Candidate(Sum(local, other, offset), Read(Length)), _set));

        Assert.Equal((Start, Length), Assert.Single(_set.Ranges));
        Assert.Equal(Check, Assert.Single(_set.Checks));
        Assert.Empty(_set.OffsetRanges);
    }

    [Theory]
    [InlineData(-1, null)]
    [InlineData(2, null)]
    [InlineData(0, 7)]
    public void RangesByOffsetACheckOutsideTheLookaheadOrWithAnUnchangingTerm(int offset, int? term)
    {
        Assert.True(_collector.Collect(Candidate(Sum(Start, Counter, offset, term), Read(Length)), _set));

        var range = Assert.Single(_set.OffsetRanges);
        Assert.Equal((Start, Length, term, false), range.Key);
        Assert.Equal((offset, offset), range.Value);
        Assert.Equal(Check, Assert.Single(_set.Checks));
        Assert.Empty(_set.Ranges);
    }

    // Such a check is of this kind, but no test can prove it.
    [Theory]
    [InlineData(Counter)]
    [InlineData(Start)]
    [InlineData(Length)]
    [InlineData(7)]
    public void ProvesNothingOfACheckWhoseTermCannotBeTested(int term)
    {
        Assert.True(_collector.Collect(
            Candidate(Sum(Start, Counter, 0, term), Read(Length), stored: [7]), _set));

        Assert.Empty(_set.Checks);
        Assert.Empty(_set.Tested);
    }

    public static TheoryData<int?, int?, int, int, CilOperation> Declined => new()
    {
        // Not a compare branch, not a sum, not a sum with the index, an index of the start that may change, a length that
        // is the start and a length that may change.
        { Start, Counter, Length, -1, CilOperation.Add },
        { Start, null, Length, -1, CilOperation.BranchIfLessThanUnsigned },
        { null, Counter, Length, -1, CilOperation.BranchIfLessThanUnsigned },
        { Start, 2, Length, -1, CilOperation.BranchIfLessThanUnsigned },
        { Start, Counter, Length, Start, CilOperation.BranchIfLessThanUnsigned },
        { Start, Counter, Start, -1, CilOperation.BranchIfLessThanUnsigned },
        { Start, Counter, Length, Length, CilOperation.BranchIfLessThanUnsigned },
    };

    [Theory]
    [MemberData(nameof(Declined))]
    public void DeclinesAnyOtherCheck(int? local, int? other, int length, int changing, CilOperation operation)
    {
        var index = new ValueOrigin(local, 0, false, false, other);

        Assert.False(_collector.Collect(
            Candidate(index, Read(length), operation, stored: [changing]), _set));

        Assert.Empty(_set.Tested);
    }

    [Fact]
    public void DeclinesACheckAgainstNoLength() =>
        Assert.False(_collector.Collect(Candidate(Sum(Start, Counter), Constant(4)), _set));
}
