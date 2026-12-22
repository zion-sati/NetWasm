// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;
using Xunit;
using static NetWasm.Compiler.Wasm.Tests.AggregateSsa.SsaFixtures;

namespace NetWasm.Compiler.Wasm.Tests.AggregateSsa;

public sealed class AggregateSsaEdgeCopyFinderTests
{
    [Fact]
    public void CopiesEachIncomingValueThatIsNotThePhisOwn()
    {
        var phi = new ManagedAggregateSsaPhi(Id(3), Lane(0), Value(9),
            new[] { (2, 1), (1, 9), (0, 4) }.ToImmutableDictionary(pair => Id(pair.Item1), pair => Value(pair.Item2)));
        var second = phi with { Lane = Lane(4), Result = Value(8), Block = Id(2) };

        var copies = new AggregateSsaEdgeCopyFinder().Find(new([phi, second],
            new Dictionary<ManagedAggregateSsaValue, ManagedAggregateSsaValue> { [Value(4)] = Value(9) }));

        Assert.Equal(
        [
            new(Id(0), Id(2), Lane(4), Value(9), Value(8)),
            new(Id(1), Id(2), Lane(4), Value(9), Value(8)),
            new(Id(2), Id(2), Lane(4), Value(1), Value(8)),
            new(Id(2), Id(3), Lane(0), Value(1), Value(9)),
        ], copies);
    }
}
