// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.LeaveChains;

namespace NetWasm.Compiler.Metadata.Tests.LeaveChains;

public sealed class ScopeRangeTests
{
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(4, true)]
    [InlineData(5, false)]
    public void HoldsTheOffsetsFromItsStartUpToButNotItsEnd(int offset, bool held) =>
        Assert.Equal(held, new ScopeRange(2, 5).Contains(offset));

    [Theory]
    [InlineData(0, 5, true)]
    [InlineData(2, 5, true)]
    [InlineData(2, 6, false)]
    [InlineData(5, 7, false)]
    public void HoldsAScopeThatEndsNoLaterThanItself(int start, int end, bool held) =>
        Assert.Equal(held, new ScopeRange(0, 5).Holds(new ScopeRange(start, end)));
}
