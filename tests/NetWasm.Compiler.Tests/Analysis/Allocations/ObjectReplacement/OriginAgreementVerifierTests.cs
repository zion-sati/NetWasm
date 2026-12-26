// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class OriginAgreementVerifierTests
{
    private readonly OriginAgreementVerifier _verifier = new();

    private static LocalOrigin Made(int allocation) => new(allocation, default);

    private static LocalOrigin At(int block) => new(null, new(block, 0));

    private bool Verify(params (int Block, LocalOrigin[] From)[] origins) =>
        _verifier.Verify(origins.ToDictionary(static start => new BlockLocal(start.Block, 0), static start => start.From.ToImmutableArray()));

    [Fact]
    public void OneAllocationAgreesAroundALoop()
    {
        Assert.True(Verify());
        Assert.True(Verify((1, [Made(3), At(2)]), (2, [At(1)])));
        Assert.True(Verify((1, [Made(3), Made(3)])));
    }

    [Fact]
    public void TwoDisagreeWhereTheyMeet()
    {
        Assert.False(Verify((1, [Made(0), Made(1)])));
        // Brought together by the blocks between, and by a loop's end.
        Assert.False(Verify((1, [Made(0)]), (2, [Made(1)]), (3, [At(1), At(2)])));
        Assert.False(Verify((1, [Made(0), At(2)]), (2, [Made(1)])));
        Assert.True(Verify((1, [Made(0)]), (2, [Made(1)])));
    }

    // Nothing comes from a start nothing reaches.
    [Fact]
    public void AStartNothingReachesAgreesWithAny() => Assert.True(Verify((1, []), (2, [At(1), Made(4)]), (3, [At(3)])));

    [Fact]
    public void MissingInputsAreRefused() => Assert.Throws<ArgumentNullException>(() => _verifier.Verify(null!));
}
