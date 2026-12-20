// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;

namespace NetWasm.Compiler.Core.Tests;

// A call site key keeps the hash it was made with: keys for one site made from different copies of the caller's name
// are equal and hash alike, and the caller and the offset each tell keys apart.
public sealed class ManagedCallSiteKeyTests
{
    private const string Caller = "[Program]Program::0x06000001";

    [Fact]
    public void KeysOfOneSiteAreEqualWhicheverCopyOfTheNameMadeThem()
    {
        var left = new ManagedCallSiteKey(new ManagedMethodIdentity(Caller), 4);
        var right = new ManagedCallSiteKey(new ManagedMethodIdentity(new string(Caller.AsSpan())), 4);

        Assert.Equal(left, right);
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
        Assert.True(left == right);
    }

    [Fact]
    public void TheCallerAndTheOffsetTellKeysApart()
    {
        var key = new ManagedCallSiteKey(new ManagedMethodIdentity(Caller), 4);

        Assert.NotEqual(key, new ManagedCallSiteKey(new ManagedMethodIdentity(Caller), 5));
        Assert.NotEqual(key, new ManagedCallSiteKey(new ManagedMethodIdentity("[Program]Program::0x06000002"), 4));
    }
}
