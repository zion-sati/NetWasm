// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Fusion.Queries;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Queries;

public sealed class RemovedObjectGainReaderTests
{
    private readonly Made _made = new();

    [Theory]
    [InlineData("1a", "", true)]
    [InlineData("1a 1a", "1a", true)]
    [InlineData("1a 1b", "1a 1c 1c", true)]
    [InlineData("1a", "1a 1b", false)]
    [InlineData("", "", false)]
    [InlineData("1a", "2a", true)]
    [InlineData("1a 2a", "1a", false)]
    public void AQueryThatMakesFewerObjectsOfAClassGained(string body, string fused, bool gained)
    {
        var before = _made.By(body);

        Assert.Equal([gained], new RemovedObjectGainReader(_made).Read(before, before, _made.By(fused), [[1]]));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var body = _made.By("");

        Assert.Throws<ArgumentNullException>("made", () => new RemovedObjectGainReader(null!));
        Assert.Throws<ArgumentNullException>("body", () => new RemovedObjectGainReader(_made).Read(null!, body, body, []));
        Assert.Throws<ArgumentNullException>("fused", () => new RemovedObjectGainReader(_made).Read(body, body, null!, []));
    }
}
