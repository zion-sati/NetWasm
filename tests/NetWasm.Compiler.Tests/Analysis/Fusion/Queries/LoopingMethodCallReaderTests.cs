// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.Fusion.Queries;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Queries;

using static QueryBodies;

public sealed class LoopingMethodCallReaderTests
{
    private static readonly QueryCalls Query = new([0], [40]);

    [Fact]
    public void AMethodThatGoesBackHasItsQueries() =>
        Assert.Equal([Query], new LoopingMethodCallReader(new Queries()).Read(
            Lined(new CilBuilder().Label("top").Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "top").Return(), 40, 41, 42)));

    [Fact]
    public void AMethodThatRunsStraightThroughHasNone() =>
        Assert.Empty(new LoopingMethodCallReader(new Queries()).Read(
            Lined(new CilBuilder().Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "end").Op(CilOperation.Nop).Label("end").Return(), 40, 41, 42, 43)));

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>("calls", () => new LoopingMethodCallReader(null!));
        Assert.Throws<ArgumentNullException>("body", () => new LoopingMethodCallReader(new Queries()).Read(null!));
    }

    private sealed class Queries : IQueryCallReader
    {
        public ImmutableArray<QueryCalls> Read(CilMethodBody body) => [Query];
    }
}
