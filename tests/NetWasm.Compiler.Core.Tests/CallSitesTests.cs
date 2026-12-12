// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Core.Tests;

public sealed class CallSitesTests
{
    [Fact]
    public void ADecodedCallIsKeyedByItsOffsetAndNeverByNone()
    {
        Assert.Equal(1, CallSites.Decoded(0));
        Assert.Equal(95, CallSites.Decoded(94));
        Assert.Equal((long)int.MaxValue + 1, CallSites.Decoded(int.MaxValue));
    }

    [Fact]
    public void AnInlinedCallIsKeyedByTheCallItWasInlinedAtAndItsOwnKey()
    {
        var first = CallSites.Inlined(CallSites.Decoded(4), CallSites.Decoded(10));

        // The same instance is the same call; another call's instance, or another call of the same instance, is not.
        Assert.Equal(first, CallSites.Inlined(CallSites.Decoded(4), CallSites.Decoded(10)));
        Assert.NotEqual(first, CallSites.Inlined(CallSites.Decoded(5), CallSites.Decoded(10)));
        Assert.NotEqual(first, CallSites.Inlined(CallSites.Decoded(4), CallSites.Decoded(11)));
        Assert.NotEqual(CallSites.Inlined(CallSites.Decoded(10), CallSites.Decoded(4)), first);
        // Inlined keys have the top bit set: none is a key the method's own IL gives a call, nor none.
        Assert.True(first < 0);
        Assert.True(CallSites.Inlined(1, 1) < 0);
        Assert.NotEqual(first, CallSites.Inlined(first, CallSites.Decoded(10)));
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(5, 0)]
    [InlineData(0, 0)]
    public void ACallInlinedWhereEitherKeyIsUnknownHasNone(long call, long callee) =>
        Assert.Equal(0, CallSites.Inlined(call, callee));
}
