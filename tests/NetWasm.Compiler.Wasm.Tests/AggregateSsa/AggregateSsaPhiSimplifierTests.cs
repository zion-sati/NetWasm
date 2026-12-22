// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;
using Xunit;
using static NetWasm.Compiler.Wasm.Tests.AggregateSsa.SsaFixtures;

namespace NetWasm.Compiler.Wasm.Tests.AggregateSsa;

public sealed class AggregateSsaPhiSimplifierTests
{
    private static ManagedAggregateSsaPhi Phi(int result, params int[] incoming) => new(Id(1), Lane(0), Value(result),
        incoming.Select((value, index) => (value, index)).ToImmutableDictionary(pair => Id(pair.index), pair => Value(pair.value)));

    // A phi of one value and itself is that value, also through a phi that was one itself.
    [Fact]
    public void DropsThePhisThatMergeOneValue()
    {
        var phis = new AggregateSsaPhiSimplifier().Simplify([Phi(4, 3, 4), Phi(3, 1, 1), Phi(5, 4, 2), Phi(6, 6, 6)]);

        Assert.Equal([Value(5), Value(6)], phis.Phis.Select(phi => phi.Result));
        Assert.Equal(Value(1), phis.Replacements[Value(3)]);
        Assert.Equal(Value(3), phis.Replacements[Value(4)]);
        Assert.Equal(Value(1), phis.Phis[0].Incoming[Id(0)]);
        Assert.Equal(Value(2), phis.Phis[0].Incoming[Id(1)]);
    }
}
