// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.Loops.InvariantSlots;
using Xunit;
using static NetWasm.Compiler.Tests.LoopInvariantSlotPlannerTests;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantSlots;

public sealed class UnprovenSlotAccessFilterTests
{
    private static int[] Kept(Proves objects, Proves addresses, params CheckedSlotAccess[] accesses)
    {
        var flow = Flow([Arg(0), Pop(), Arg(1), Pop(), Ret()]);
        var filter = new UnprovenSlotAccessFilter(objects, addresses);
        var list = accesses.ToList();
        filter.Filter(flow, list);
        return [.. list.Select(x => x.Index)];
    }

    [Fact]
    public void RemovesWhatEitherProofProves() =>
        Assert.Equal([1, 3], Kept(new Proves(0), new Proves(2),
            new(0, (true, 0), false), new(1, (true, 1), false), new(2, (true, 0), true), new(3, (true, 1), true)));

    [Fact]
    public void AsksAProofOnlyForTheAccessesItProves()
    {
        var objects = new Proves(0);
        var addresses = new Proves(0);

        Kept(objects, addresses, new CheckedSlotAccess(1, (true, 0), false));
        Kept(objects, addresses, new CheckedSlotAccess(1, (true, 0), true));

        Assert.Equal((1, 1), (objects.Asked, addresses.Asked));
    }

    private sealed class Proves(params int[] offsets) : IObjectNullCheckPlanner, IByRefNullCheckPlanner
    {
        public int Asked { get; private set; }

        public ImmutableHashSet<int> Plan(ValidatedControlFlowGraph controlFlow)
        {
            Asked++;
            return [.. offsets];
        }
    }
}
