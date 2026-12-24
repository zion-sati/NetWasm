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

public sealed class LoopCheckSetTests
{
    private readonly LoopCheckSet _set = new();

    [Theory]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, Increment)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, Throw)]
    public void KeepsATestedCheckWithWhereItPasses(CilOperation operation, int passing)
    {
        _set.Test(Candidate(Read(0), Read(3), operation), 3);

        Assert.Equal(new ArrayLoopCheck(1, 3, passing), Assert.Single(_set.Tested).Value);
        Assert.Empty(_set.Checks);
    }

    [Fact]
    public void ProvesACheckItAlsoTests()
    {
        _set.Prove(Candidate(Read(0), Read(3)), 3);

        Assert.Equal(Check, Assert.Single(_set.Checks));
        Assert.Equal(Check, Assert.Single(_set.Tested).Key);
    }

    [Fact]
    public void WidensAnOffsetRangeToEveryIndexAdded()
    {
        var key = (1, 3, (int?)null, false);

        _set.Widen(key, 2);
        _set.Widen(key, -1);
        _set.Widen(key, 5);

        Assert.Equal((-1, 5), _set.OffsetRanges[key]);
    }

    [Fact]
    public void KeepsTheHighestConstantOfALength()
    {
        _set.Fix(Candidate(Constant(5), Read(3)), 3, 5);
        _set.Fix(Candidate(Constant(2), Read(3)), 3, 2);

        Assert.Equal(5, _set.FixedRanges[3]);
        Assert.Equal([Check, Check], _set.FixedChecks);
        Assert.Single(_set.Tested);
        Assert.Empty(_set.Checks);
    }
}
