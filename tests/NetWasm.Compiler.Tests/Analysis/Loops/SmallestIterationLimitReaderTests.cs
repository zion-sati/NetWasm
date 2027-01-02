// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

public sealed class SmallestIterationLimitReaderTests
{
    [Theory]
    [InlineData(3L, 7L, 3L)]
    [InlineData(7L, 3L, 3L)]
    [InlineData(null, 7L, 7L)]
    [InlineData(null, null, null)]
    public void TheLowestThatIsKnownIsTheLimit(long? first, long? second, long? limit) =>
        Assert.Equal(limit, new SmallestIterationLimitReader([new FixedLimit(first), new FixedLimit(second)]).Read(0, 1));
}
