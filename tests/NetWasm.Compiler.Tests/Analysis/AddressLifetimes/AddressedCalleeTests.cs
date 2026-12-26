// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressLifetimes;

namespace NetWasm.Compiler.Tests.Analysis.AddressLifetimes;

using static AddressLifetimesKit;

public sealed class AddressedCalleeTests
{
    [Fact]
    public void IsTheMethodByNameAndWhetherItMakesItsObject()
    {
        var callee = new AddressedCallee(Constructor(1, Int32), true);

        Assert.Equal(new AddressedCallee(Constructor(1, Int32), true), callee);
        Assert.Equal(new AddressedCallee(Constructor(1, Int32), true).GetHashCode(), callee.GetHashCode());
        Assert.NotEqual(new AddressedCallee(Constructor(1, Int32), false), callee);
        Assert.NotEqual(new AddressedCallee(Method(2, Void, [Int32]), true), callee);
    }
}
