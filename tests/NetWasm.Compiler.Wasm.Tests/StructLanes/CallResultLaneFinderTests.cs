// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Tests.FieldArguments;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;
using static NetWasm.Compiler.Wasm.Tests.StructLanes.StructLaneFixtures;

namespace NetWasm.Compiler.Wasm.Tests.StructLanes;

public sealed class CallResultLaneFinderTests
{
    [Fact]
    public void ACallsResultReadByFieldsStaysInLanes()
    {
        var reads = new Reads(Accesses((3, 4, 1), (5, 6, 0)));

        var plan = Find(Method([Pair], Block(0, Return(7), Value(0), MakePair(1), Store(2), Address(3))), reads);

        Assert.Equal((1, 0, 2), reads.Asked);
        Assert.Same(PairShape, plan.Calls[1]);
        Assert.Equal([2], plan.Stores);
        Assert.Equal([3, 5], plan.Addresses.Order());
        Assert.Equal((PairShape, 1), plan.Loads[4]);
        Assert.Equal((PairShape, 0), plan.Loads[6]);
        Assert.Equal([0], plan.Locals);
        Assert.Empty(plan.WholeStores);
    }

    // The call names no instance, returns no value type, or one by no convention or of no shape; nothing stores its result
    // in a local, or a local of another type or a captured one takes it.
    [Fact]
    public void AnyOtherResultKeepsItsStorage()
    {
        var reads = new Reads(Accesses((3, 4, 0)));
        Assert.Same(CallResultLanePlan.Empty, Find(Calling([Pair], At(0, CilOperation.Call), Store(1)), reads));
        Assert.Same(CallResultLanePlan.Empty, Find(Calling([IntType], Call(0, new(IntType, [])), Store(1)), reads));
        Assert.Same(CallResultLanePlan.Empty, Find(Calling([Pair], MakePair(0), Store(1)), reads, byConvention: false));
        Assert.Same(CallResultLanePlan.Empty, Find(Calling([Other], Call(0, new(Other, [])), Store(1)), reads));
        Assert.Same(CallResultLanePlan.Empty, Find(Calling([Pair], MakePair(0), At(1, CilOperation.Pop)), reads));
        Assert.Same(CallResultLanePlan.Empty, Find(Calling([Other], MakePair(0), Store(1)), reads));
        Assert.Same(CallResultLanePlan.Empty, Find(Calling([Pair], MakePair(0), Store(1)), reads, captured: 0));
        Assert.Null(reads.Asked);
        Assert.Same(CallResultLanePlan.Empty, Find(Calling([Pair], MakePair(0), Store(1)), new Reads(null)));
    }

    [Fact]
    public void AVirtualCallsResultStaysInLanes() =>
        Assert.Equal([0], Find(Calling([Pair], Call(0, new(Pair, []), operation: CilOperation.CallVirtual), Store(1)),
            new Reads(Accesses((3, 4, 0)))).Locals);

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new CallResultLaneFinder(new PairShapes(), new ResultsByConvention(), new Reads(null));
        var method = Method([Pair], Block(0, Return(0)));
        var references = new Dictionary<int, LocalReferences>();
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, references, Locals()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(method, null!, Locals()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(method, references, null!));
    }

    private static StructuredMethod Calling(ImmutableArray<CliTypeIdentity> locals, params CilInstruction[] instructions) =>
        Method(locals, Block(0, Return(9), instructions));

    private static CallResultLanePlan Find(StructuredMethod method, Reads reads, bool byConvention = true, params int[] captured) =>
        new CallResultLaneFinder(new PairShapes(), new ResultsByConvention(byConvention), reads)
            .Find(method, new LocalReferenceReader().Read(method), Locals(captured));

    private static LaneAccesses Accesses(params (int Address, int Load, int Lane)[] reads) => new(
        [.. reads.Select(static read => read.Address)], ImmutableDictionary<int, int>.Empty,
        reads.ToImmutableDictionary(static read => read.Load, static read => read.Lane), []);

    private sealed class Reads(LaneAccesses? reads) : ICallResultReadPlanner
    {
        public (int Call, int Local, int References)? Asked { get; private set; }

        public LaneAccesses? Plan(ImmutableArray<CilInstruction> instructions, int call, int local, int references,
            StructResultShape shape)
        {
            Assert.Same(PairShape, shape);
            Asked = (call, local, references);
            return reads;
        }
    }
}
