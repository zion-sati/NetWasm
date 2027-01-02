// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Fusion.Paths;
using NetWasm.Compiler.Analysis.Fusion.Queries;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Queries;

using static QueryBodies;

public sealed class JoinedObjectReaderTests
{
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private static readonly ITypedStackValidator Stacks = ValidatedStacks.Create();

    // Two paths of one call's body each make an object, as an operator does that knows several kinds of source.
    [Fact]
    public void TheObjectsOfOneLineAreOneQuery()
    {
        var body = Lined(new CilBuilder().Op(CilOperation.Nop).Op(CilOperation.Nop).Op(CilOperation.Nop).Return(), 40, 50, 40);

        var queries = new JoinedObjectReader(Graphs, Stacks, new Joins(0, 1, 2)).Read(body);

        Assert.Equal(["0,2 at 40", "1 at 50"], queries.Select(static query => $"{string.Join(',', query.Calls.Order())} at {string.Join(',', query.Lines)}"));
    }

    [Fact]
    public void ABodyWhereNoObjectMeetsAnotherValueHasNone() =>
        Assert.Empty(new JoinedObjectReader(Graphs, Stacks, new Joins()).Read(Lined(new CilBuilder().Return(), 0)));

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>("graphs", () => new JoinedObjectReader(null!, Stacks, new Joins()));
        Assert.Throws<ArgumentNullException>("stacks", () => new JoinedObjectReader(Graphs, null!, new Joins()));
        Assert.Throws<ArgumentNullException>("joins", () => new JoinedObjectReader(Graphs, Stacks, null!));
        Assert.Throws<ArgumentNullException>("body", () => new JoinedObjectReader(Graphs, Stacks, new Joins()).Read(null!));
    }

    private sealed class Joins(params int[] ends) : IJoinedAllocationFinder
    {
        public ImmutableArray<JoinedAllocation> Find(ValidatedControlFlowGraph validated) => [.. ends.Select(static end => new JoinedAllocation(end, 3))];
    }
}
