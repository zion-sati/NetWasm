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

public sealed class BoundedCheckCollectorTests
{
    private readonly BoundedCheckCollector _collector = new();
    private readonly LoopCheckSet _set = new();

    [Fact]
    public void TestsAnyCheckAgainstAnUnchangingLength()
    {
        Assert.True(_collector.Collect(Candidate(ValueOrigin.Unknown, Read(Length)), _set));

        Assert.Equal(Check, Assert.Single(_set.Tested).Key);
        Assert.Empty(_set.Checks);
    }

    [Theory]
    [InlineData(CilOperation.BranchIfLessThanSigned, -1)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, Length)]
    public void DeclinesASignedCompareAndAChangingLength(CilOperation operation, int changing) =>
        Assert.False(_collector.Collect(
            Candidate(ValueOrigin.Unknown, Read(Length), operation, stored: [changing]), _set));

    [Fact]
    public void DeclinesACheckAgainstNoLength() =>
        Assert.False(_collector.Collect(Candidate(ValueOrigin.Unknown, ValueOrigin.Unknown), _set));
}
