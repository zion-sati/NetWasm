// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.FieldLocals;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals;

using static FieldLocalsKit;

public sealed class PassedAddressTests
{
    [Fact]
    public void IsTheMethodByNameAndTheArgument()
    {
        var passed = new PassedAddress(Method(2, addresses: 2), 1);

        Assert.Equal(new PassedAddress(Method(2, addresses: 2), 1), passed);
        Assert.Equal(new PassedAddress(Method(2, addresses: 2), 1).GetHashCode(), passed.GetHashCode());
        Assert.NotEqual(new PassedAddress(Method(2, addresses: 2), 0), passed);
        Assert.NotEqual(new PassedAddress(Method(3, addresses: 2), 1), passed);
    }
}
