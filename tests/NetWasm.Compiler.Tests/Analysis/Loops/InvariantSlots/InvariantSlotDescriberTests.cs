// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.Loops.InvariantSlots;
using Xunit;
using static NetWasm.Compiler.Tests.LoopInvariantSlotPlannerTests;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantSlots;

public sealed class InvariantSlotDescriberTests
{
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    private static InvariantSlot? Address(CliTypeIdentity? declared)
    {
        var describer = new InvariantSlotDescriber(new Declared(declared));
        return describer.Describe(Flow([Ret()]).Graph.MethodBody, (true, 0), true,
            new Dictionary<Slot, List<int>>(), () => throw new InvalidOperationException(), 0);
    }

    [Fact]
    public void RequiresTheTypeReader() => Assert.Throws<ArgumentNullException>(() => new InvariantSlotDescriber(null!));

    [Fact]
    public void GivesAnAddressItsElement()
    {
        var byRef = CliTypeIdentity.ManagedByReference(Int32);

        Assert.Equal(new InvariantSlot(true, 0, Int32, false), Address(byRef));
        Assert.Equal(new InvariantSlot(true, 0, Int32, false), Address(CliTypeIdentity.Modified(byRef, Int32, true)));
    }

    [Fact]
    public void LeavesAnAddressWhoseElementNoMarkCanName()
    {
        Assert.Null(Address(null));
        Assert.Null(Address(Int32));
        Assert.Null(Address(CliTypeIdentity.ManagedByReference(CliTypeIdentity.GenericParameter(false, 0))));
        Assert.Null(Address(CliTypeIdentity.ManagedByReference(CliTypeIdentity.UnmanagedPointer(Int32))));
    }

    [Fact]
    public void AnObjectSlotNothingStoresIsNotStoredPast()
    {
        var describer = new InvariantSlotDescriber(new Declared(null));

        var test = describer.Describe(Flow([Ret()]).Graph.MethodBody, (false, 2), false,
            new Dictionary<Slot, List<int>>(), () => throw new InvalidOperationException(), 0);

        Assert.Equal(new InvariantSlot(false, 2, null, false), test);
    }

    // Blocks: 0 the condition, 1 after it, which stores slot 2; slot 3 is stored only in the condition's block.
    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void AnObjectSlotStoredInABlockTheConditionDominatesIsStoredPast(int local, bool past)
    {
        var flow = Flow([(CilOperation.Branch, new CilOperand.BranchTarget(1)), Ret()]);
        var dominance = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder());
        var walk = DominatorTreeWalk.Of(flow.Graph, dominance.Analyze(flow.Graph, 0, flow.Graph.ReachableBlocks));
        var positions = new Dictionary<Slot, int[]> { [(false, 2)] = [walk.Position(1)], [(false, 3)] = [walk.Position(0)] };
        var stores = new Dictionary<Slot, List<int>> { [(false, 2)] = [1], [(false, 3)] = [0] };
        var describer = new InvariantSlotDescriber(new Declared(null));

        var test = describer.Describe(flow.Graph.MethodBody, (false, local), false, stores, () => new(walk, positions), 0);

        Assert.Equal(new InvariantSlot(false, local, null, past), test);
    }

    private sealed class Declared(CliTypeIdentity? type) : ISlotDeclaredTypeReader
    {
        public CliTypeIdentity? Read(CilMethodBody body, Slot slot) => type;
    }
}
