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

public sealed class FixedCheckCollectorTests
{
    private readonly FixedCheckCollector _collector = new();
    private readonly LoopCheckSet _set = new();

    [Fact]
    public void RidesAConstantIndexAlong()
    {
        Assert.True(_collector.Collect(Candidate(Constant(50), Read(Length)), _set));

        Assert.Equal(50, _set.FixedRanges[Length]);
        Assert.Equal(Check, Assert.Single(_set.FixedChecks));
        Assert.Empty(_set.Checks);
    }

    public static TheoryData<int?, int, bool, int, CilOperation> Declined => new()
    {
        // A signed compare, a read local, no constant, a negative one and a length that may change.
        { null, 5, true, -1, CilOperation.BranchIfLessThanSigned },
        { Counter, 5, true, -1, CilOperation.BranchIfLessThanUnsigned },
        { null, 5, false, -1, CilOperation.BranchIfLessThanUnsigned },
        { null, -1, true, -1, CilOperation.BranchIfLessThanUnsigned },
        { null, 5, true, Length, CilOperation.BranchIfLessThanUnsigned },
    };

    [Theory]
    [MemberData(nameof(Declined))]
    public void DeclinesAnyOtherCheck(int? local, int offset, bool constant, int changing, CilOperation operation)
    {
        var index = new ValueOrigin(local, offset, constant);

        Assert.False(_collector.Collect(
            Candidate(index, Read(Length), operation, stored: [changing]), _set));

        Assert.Empty(_set.Tested);
    }

    [Fact]
    public void DeclinesACheckAgainstNoLength() =>
        Assert.False(_collector.Collect(Candidate(Constant(5), Constant(4)), _set));
}
