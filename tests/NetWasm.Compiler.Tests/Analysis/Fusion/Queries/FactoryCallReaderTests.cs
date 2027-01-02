// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.Fusion.Queries;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Queries;

using static QueryBodies;

public sealed class FactoryCallReaderTests
{
    [Fact]
    public void AGroupsCallsHaveTheirLines()
    {
        var body = Lined(new CilBuilder().Op(CilOperation.Nop).Op(CilOperation.Nop).Op(CilOperation.Nop).Return(), 40, 50, 60);

        var queries = new FactoryCallReader(new Groups([0, 2], [1])).Read(body);

        Assert.Equal(["0,2 at 40,60", "1 at 50"], queries.Select(static query => $"{string.Join(',', query.Calls.Order())} at {string.Join(',', query.Lines.Order())}"));
    }

    [Fact]
    public void ABodyWithoutCallsHasNone() => Assert.Empty(new FactoryCallReader(new Groups()).Read(Lined(new CilBuilder().Return(), 0)));

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>("factories", () => new FactoryCallReader(null!));
        Assert.Throws<ArgumentNullException>("body", () => new FactoryCallReader(new Groups()).Read(null!));
    }

    private sealed class Groups(params int[][] groups) : IObjectFactoryCallFinder
    {
        public ImmutableArray<ImmutableHashSet<int>> Find(CilMethodBody body) => [.. groups.Select(static group => group.ToImmutableHashSet())];
    }
}
