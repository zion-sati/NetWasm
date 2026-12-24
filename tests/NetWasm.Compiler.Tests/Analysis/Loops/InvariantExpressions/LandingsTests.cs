// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.InvariantExpressions;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantExpressions;

public sealed class LandingsTests
{
    // A run from 3 is asked whether a branch from outside it lands at 5.
    [Theory]
    [InlineData(new[] { 1 }, true)]
    [InlineData(new[] { 5 }, true)]
    [InlineData(new[] { 8 }, true)]
    [InlineData(new[] { 3, 4 }, false)]
    [InlineData(new[] { 4, 7 }, true)]
    public void SeesABranchFromOutsideARun(int[] sources, bool outside) =>
        Assert.Equal(outside, Landings.Of(new() { [5] = [.. sources] }, 9).FromOutside(5, 3));

    [Fact]
    public void AnInstructionNothingBranchesToIsNotLandedOn() => Assert.False(Landings.Of([], 9).FromOutside(5, 3));
}
