// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class ContributedExceptionRegionReaderTests
{
    private static readonly CilMethodBody Body = new(ValidationTestData.Method(), 0, [], [])
    {
        ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null)],
    };

    [Fact]
    public void ACompileThatLaysThemOutOnceReadsEach() => Assert.Equal(Body.ExceptionRegions, new ContributedExceptionRegionReader().Read(Body));

    [Fact]
    public void OneThatMayAppendReadsNone() => Assert.Empty(new NoContributedExceptionRegions().Read(Body));

    [Fact]
    public void NeedsABody()
    {
        Assert.Throws<ArgumentNullException>("body", () => new ContributedExceptionRegionReader().Read(null!));
        Assert.Throws<ArgumentNullException>("body", () => new NoContributedExceptionRegions().Read(null!));
    }
}
