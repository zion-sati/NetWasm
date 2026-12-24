// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.InvariantSlots;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ControlFlow;
using System;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.LoopInvariantSlotPlannerTests;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantSlots;

public sealed class LoopInvariantSlotPlannerFactoryTests
{
    // Code.Sum reads an array argument: an object access, which only the object proof's planner tests.
    [Theory]
    [InlineData(false, false, 0)]
    [InlineData(true, false, 1)]
    [InlineData(false, true, 0)]
    [InlineData(true, true, 1)]
    public void TestsWhatItsProofsCover(bool objects, bool addresses, int loops)
    {
        var proves = new Nothing();
        var planner = LoopInvariantSlotPlannerFactory.Create(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()),
            new StackValueOriginAnalysis(), new Lengths(), new Untyped(), objects ? proves : null, addresses ? proves : null, null, 256);

        Assert.Equal(loops, planner.Plan(Flow(Code.Sum())).Length);
    }

    private sealed class Lengths : IObjectReferenceAccesses
    {
        public (int? Depth, bool Checks) Of(CilInstruction instruction) =>
            instruction.Operation == CilOperation.LoadArrayElement ? (2, true) : (null, false);
    }

    private sealed class Untyped : ISlotDeclaredTypeReader
    {
        public CliTypeIdentity? Read(CilMethodBody body, (bool IsArgument, int Index) slot) => null;
    }

    private sealed class Nothing : IObjectNullCheckPlanner, IByRefNullCheckPlanner
    {
        public System.Collections.Immutable.ImmutableHashSet<int> Plan(ValidatedControlFlowGraph controlFlow) => [];
    }
}

public sealed class LoopInvariantSlotPlannerGuardTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void RequiresEveryActor(int missing)
    {
        var dominance = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder());
        var origins = new StackValueOriginAnalysis();

        Assert.Throws<ArgumentNullException>(() => new LoopInvariantSlotPlanner(
            missing == 0 ? null! : new JumpEnteredLoopFinder(),
            missing == 1 ? null! : new UntestableSlotFinder(new AddressTakenVariableFinder()),
            missing == 2 ? null! : new CheckedSlotAccessFinder(origins, new ObjectReferenceAccesses(new Calls(), new Intrinsics()), true, true),
            missing == 3 ? null! : new UnprovenSlotAccessFilter(null, null),
            missing == 4 ? null! : new SlotStoreFinder(),
            missing == 5 ? null! : new LoopSlotSelector(),
            missing == 6 ? null! : new InvariantSlotDescriber(new Untyped()),
            missing == 7 ? null! : new StoreBlockIndexer(dominance),
            null, true, 256));
    }

    private sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }

    private sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return false;
        }
    }

    private sealed class Untyped : ISlotDeclaredTypeReader
    {
        public CliTypeIdentity? Read(CilMethodBody body, (bool IsArgument, int Index) slot) => null;
    }
}
