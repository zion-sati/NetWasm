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

public sealed class CounterCheckCollectorTests
{
    private readonly CounterCheckCollector _collector = new();
    private readonly LoopCheckSet _set = new();

    [Fact]
    public void RangesACheckAtTheIndexAgainstAnotherLength()
    {
        Assert.True(_collector.Collect(Candidate(Read(Counter, 2), Read(Length)), _set));

        var range = Assert.Single(_set.OffsetRanges);
        Assert.Equal((ArrayLoopOffsetRange.NoStart, Length, (int?)null, false), range.Key);
        Assert.Equal((2, 2), range.Value);
        Assert.Equal(Check, Assert.Single(_set.Checks));
    }

    public static TheoryData<int?, int, int, int, CilOperation> Declined => new()
    {
        // Not a compare branch, not the index, below zero at the first iteration, the bound's own length (local 9) and a
        // length that may change.
        { Counter, 0, Length, -1, CilOperation.Add },
        { Start, 0, Length, -1, CilOperation.BranchIfLessThanUnsigned },
        { Counter, -1, Length, -1, CilOperation.BranchIfLessThanUnsigned },
        { Counter, 0, 9, -1, CilOperation.BranchIfLessThanUnsigned },
        { Counter, 0, Length, Length, CilOperation.BranchIfLessThanUnsigned },
    };

    [Theory]
    [MemberData(nameof(Declined))]
    public void DeclinesAnyOtherCheck(int? local, int offset, int length, int changing, CilOperation operation)
    {
        var index = new ValueOrigin(local, offset, false);

        Assert.False(_collector.Collect(
            Candidate(index, Read(length), operation, stored: [changing]), _set));

        Assert.Empty(_set.Tested);
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void DeclinesAnIndexThatIsNotTheLocalItself(bool constant, bool length, bool sum)
    {
        var index = new ValueOrigin(Counter, 0, constant, length, sum ? Start : null);

        Assert.False(_collector.Collect(Candidate(index, Read(Length)), _set));
    }

    [Fact]
    public void DeclinesACheckAgainstNoLength() =>
        Assert.False(_collector.Collect(Candidate(Read(Counter), Constant(4)), _set));
}
