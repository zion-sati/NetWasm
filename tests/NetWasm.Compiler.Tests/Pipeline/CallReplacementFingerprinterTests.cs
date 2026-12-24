// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.CallReplacements;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Tests.Pipeline;

public sealed class CallReplacementFingerprinterTests
{
    private readonly CallReplacementFingerprinter _fingerprinter = new();

    [Fact]
    public void ListsThatDifferHaveTheirOwnFingerprints()
    {
        var replacement = new CallReplacement(new("app", Guid.NewGuid(), 0x06000001), 5, new("other", Guid.NewGuid(), 0x06000002));
        var listed = _fingerprinter.Fingerprint([replacement]);

        Assert.Equal("", _fingerprinter.Fingerprint([]));
        Assert.Equal("", _fingerprinter.Fingerprint(default));
        Assert.NotEqual("", listed);
        Assert.Equal(listed, _fingerprinter.Fingerprint([replacement with { }]));
        Assert.NotEqual(listed, _fingerprinter.Fingerprint([replacement with { IlOffset = 6 }]));
        Assert.NotEqual(listed, _fingerprinter.Fingerprint([replacement, replacement]));
    }
}
