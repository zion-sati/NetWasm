// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.RepeatedTests;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.RepeatedTests;

public sealed class SharedRegionDeciderTests
{
    // Protected block 1 to 2, its handler 3 to 4.
    [Theory]
    [InlineData(0, 5, true)]
    [InlineData(1, 2, true)]
    [InlineData(3, 4, true)]
    [InlineData(0, 1, false)]
    [InlineData(2, 3, false)]
    [InlineData(4, 5, false)]
    public void RegionsAreSharedWhereBothLieInTheSameOnes(int one, int other, bool shared)
    {
        var body = new IntegerCode().Ld(0).Op(CilOperation.Return)
            .Body(regions: static _ => [new(CilExceptionRegionKind.Finally, 1, 2, 3, 2, null, null)]);

        Assert.Equal(shared, new SharedRegionDecider().Share(body, one, other));
    }

    [Fact]
    public void ABodyIsRequired() =>
        Assert.Throws<ArgumentNullException>(() => new SharedRegionDecider().Share(null!, 0, 1));
}
