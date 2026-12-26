// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Core.Tests.Types;

public sealed class FunctionPointerKeyTests
{
    private static readonly CliTypeIdentity Int = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    private static readonly CliTypeIdentity Long = CliTypeIdentity.FromStackKind(CliValueKind.I8);

    [Fact]
    public void KeysAreEqualWhenEveryPartIs()
    {
        var key = new FunctionPointerKey(9, 0, 1, new(Int, [Long]));

        Assert.Equal(key, new FunctionPointerKey(9, 0, 1, new(Int, [Long])));
        Assert.Equal((9, 0, 1, new TypeInstantiationKey(Int, [Long])), (key.Header, key.GenericArity, key.RequiredParameterCount, key.Types));
        Assert.All(new FunctionPointerKey[]
        {
            new(0, 0, 1, new(Int, [Long])),
            new(9, 1, 1, new(Int, [Long])),
            new(9, 0, 0, new(Int, [Long])),
            new(9, 0, 1, new(Long, [Long])),
            new(9, 0, 1, new(Int, [Int])),
        }, other => Assert.NotEqual(key, other));
    }
}
