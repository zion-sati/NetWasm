// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;

namespace NetWasm.Compiler.Wasm.Tests.Origins;

public sealed class UnprojectedFieldOriginApplierTests
{
    [Fact]
    public void HasNoRuleForAFieldAccess()
    {
        var origins = new List<ImmutableHashSet<int>> { ImmutableHashSet.Create(0) };

        Assert.False(new UnprojectedFieldOriginApplier().Apply(new([]),
            new(0, 1, CilOperation.LoadField, new CilOperand.None()), origins));
        Assert.Single(origins);
    }
}
