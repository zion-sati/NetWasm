// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncSiteOffsetsTests
{
    [Theory]
    [InlineData(0, 2, 0)]
    [InlineData(2, 3, 1)]
    [InlineData(0, 6, 2)]
    [InlineData(3, 9, 2)]
    [InlineData(10, 12, 0)]
    public void CountsTheAwaitsInARange(int start, int end, int count)
    {
        var offsets = RuntimeAsyncSiteOffsets.Of([Site(1, 2), Site(2, 5), Site(3, 8)]);

        Assert.Equal(count, RuntimeAsyncSiteOffsets.Count(offsets, start, end));
        Assert.Equal(count > 0, RuntimeAsyncSiteOffsets.Any(offsets, start, end));
    }
}
