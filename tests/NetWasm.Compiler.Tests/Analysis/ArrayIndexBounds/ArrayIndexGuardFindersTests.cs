// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ArrayIndexBounds.ArrayIndexBoundsFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ArrayIndexBounds;

public sealed class ArrayIndexGuardFindersTests
{
    private readonly ValidatedControlFlowGraph _flow = Guarded(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 6);

    [Fact]
    public void GivesEachFindersGuards()
    {
        var (first, second) = (new ArrayIndexGuard(1, ArgumentBound), new ArrayIndexGuard(2, ArgumentBound));
        IReadOnlyList<BasicBlock> reached = [Block(_flow, 4)];
        var (one, other) = (new Finder(new() { [0] = first }), new Finder(new() { [3] = second }));

        var found = new ArrayIndexGuardFinders([one, other]).Find(_flow, reached);

        Assert.Equal(new Dictionary<int, ArrayIndexGuard> { [0] = first, [3] = second }, found);
        Assert.Equal([(_flow, reached)], one.Asked);
        Assert.Equal([(_flow, reached)], other.Asked);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var finders = new ArrayIndexGuardFinders([]);

        Assert.Throws<ArgumentNullException>(() => new ArrayIndexGuardFinders(null!));
        Assert.Throws<ArgumentNullException>(() => finders.Find(null!, []));
        Assert.Throws<ArgumentNullException>(() => finders.Find(_flow, null!));
    }

    private sealed class Finder(Dictionary<int, ArrayIndexGuard> guards) : IArrayIndexGuardFinder
    {
        public List<(ValidatedControlFlowGraph, IReadOnlyList<BasicBlock>)> Asked { get; } = [];

        public IReadOnlyDictionary<int, ArrayIndexGuard> Find(ValidatedControlFlowGraph controlFlow, IReadOnlyList<BasicBlock> reached)
        {
            Asked.Add((controlFlow, reached));
            return guards;
        }
    }
}
