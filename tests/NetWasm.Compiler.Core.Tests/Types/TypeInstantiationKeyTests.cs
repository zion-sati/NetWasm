// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Core.Tests.Types;

public sealed class TypeInstantiationKeyTests
{
    private static readonly CliTypeIdentity Int = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    private static readonly CliTypeIdentity Long = CliTypeIdentity.FromStackKind(CliValueKind.I8);
    private static readonly TypeInstantiationKey Key = new(Int, [Int, Long]);

    [Fact]
    public void KeysOfTheSameIdentitiesAreEqual()
    {
        var same = new TypeInstantiationKey(Int, [Int, Long]);

        Assert.True(Key.Equals(same));
        Assert.Equal(Key.GetHashCode(), same.GetHashCode());
    }

    [Fact]
    public void AnyOtherIdentityMakesAnotherKey() => Assert.All(new TypeInstantiationKey[]
    {
        new(Long, [Int, Long]),
        new(Int, [Int]),
        new(Int, [Long, Long]),
        new(Int, [Int, Int]),
        new(Int, [Int, Long.WithStackKind(CliValueKind.I4)]),
    }, static other => Assert.False(Key.Equals(other)));
}
