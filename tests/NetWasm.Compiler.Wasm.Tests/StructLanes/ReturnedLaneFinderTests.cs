// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;
using static NetWasm.Compiler.Wasm.Tests.StructLanes.StructLaneFixtures;

namespace NetWasm.Compiler.Wasm.Tests.StructLanes;

public sealed class ReturnedLaneFinderTests
{
    private static readonly CliValueKind[] AValue = [CliValueKind.ValueType];

    // Two blocks return, each its own local.
    [Fact]
    public void EachReturningBlocksLocalLivesInLanes()
    {
        var method = Entered(Method([Pair, Pair], Block(0, Return(1), Load(0)), Block(1, Return(11), Load(10, 1))), (1, AValue), (11, AValue));
        var accesses = new Accesses(static local => new([local + 100], ImmutableDictionary<int, int>.Empty.Add(local + 200, 1),
            ImmutableDictionary<int, int>.Empty.Add(local + 300, 0), [local + 400]));

        var plan = Find(method, accesses);

        Assert.NotNull(plan);
        Assert.Same(PairShape, plan.Shape);
        Assert.Equal([0, 1], plan.Locals.Order());
        Assert.Equal([0, 10], plan.WholeLoads.Order());
        Assert.Equal([1, 11], plan.Returns.Order());
        Assert.Equal([100, 101], plan.Addresses.Order());
        Assert.Equal([200, 201], plan.Stores.Keys.Order());
        Assert.Equal([300, 301], plan.Loads.Keys.Order());
        Assert.Equal([400, 401], plan.Clears.Order());
    }

    // The block leaves otherwise, is empty, ends in no load, is never entered, or returns another stack; its local is no
    // value type, is captured, is named in another block, or has an access that is no lane's.
    [Fact]
    public void AnyOtherBlocksLocalKeepsItsStorage()
    {
        var accesses = new Accesses(static _ => new([], [], [], []));
        Assert.Null(Find(Method([Pair], Block(0, new StructuredTerminalExit(At(1, CilOperation.Throw)), Load(0))), accesses));
        Assert.Null(Find(Method([Pair], Block(0, new StructuredBranchExit(1, new(0)), Load(0))), accesses));
        Assert.Null(Find(Entered(Method([Pair], Block(0, Return(1))), (1, AValue)), accesses));
        Assert.Null(Find(Entered(Method([Pair], Block(0, Return(1), Value(0))), (1, AValue)), accesses));
        Assert.Null(Find(Method([Pair], Block(0, Return(1), Load(0))), accesses));
        Assert.Null(Find(Entered(Method([Pair], Block(0, Return(1), Load(0))), (1, [CliValueKind.I4])), accesses));
        Assert.Null(Find(Entered(Method([IntType], Block(0, Return(1), Load(0))), (1, AValue)), accesses));
        Assert.Null(Find(Entered(Method([Pair], Block(0, Return(1), Load(0))), (1, AValue)), accesses, 0));
        Assert.Null(Find(Entered(Method([Pair], Block(0, Return(1), Load(0)), Block(1, Return(11), Address(10))), (1, AValue)), accesses));
        Assert.Equal(0, accesses.Count);
        Assert.Null(Find(Entered(Method([Pair], Block(0, Return(1), Load(0))), (1, AValue)), new Accesses(static _ => null)));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new ReturnedLaneFinder(new Accesses(static _ => null));
        var method = Method([Pair], Block(0, Return(0)));
        var references = new Dictionary<int, LocalReferences>();
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, PairShape, references, Locals()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(method, null!, references, Locals()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(method, PairShape, null!, Locals()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(method, PairShape, references, null!));
    }

    private static ReturnLanePlan? Find(StructuredMethod method, Accesses accesses, params int[] captured) =>
        new ReturnedLaneFinder(accesses).Find(method, PairShape, new LocalReferenceReader().Read(method), Locals(captured));

    private sealed class Accesses(Func<int, ReturnedLaneAccesses?> plan) : IReturnedLaneAccessPlanner
    {
        public int Count { get; private set; }

        public ReturnedLaneAccesses? Plan(ImmutableArray<CilInstruction> instructions, int local, StructResultShape shape)
        {
            Count++;
            return plan(local);
        }
    }
}
