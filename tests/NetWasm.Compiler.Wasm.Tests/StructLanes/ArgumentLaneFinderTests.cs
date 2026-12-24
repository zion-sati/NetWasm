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

public sealed class ArgumentLaneFinderTests
{
    private static readonly MethodSignatureModel TakesIntAndPair = new(IntType, [IntType, Pair]);

    // An instance call's first argument is its receiver, which no struct fills.
    [Theory]
    [InlineData(true, CilOperation.Call, 1)]
    [InlineData(false, CilOperation.CallVirtual, 2)]
    public void ATemporaryPassedWholeLivesInLanes(bool isStatic, CilOperation operation, int argument)
    {
        var plan = Find(Method([Pair], Block(0, Return(9), Value(0), Load(1), Call(2, TakesIntAndPair, isStatic, operation))),
            new Temporaries(new([10, 11], [(12, 1)], 13)));

        Assert.Same(PairShape, plan.Locals[0]);
        Assert.Equal([10, 11], plan.Addresses.Order());
        Assert.Equal((0, 1), plan.Stores[12]);
        Assert.Equal(0, plan.Clears[13]);
        Assert.Equal(0, plan.WholeLoads[1]);
        Assert.Equal([KeyValuePair.Create((2, argument), 0)], plan.Arguments);
    }

    // The argument has no known producer, or one that loads no local; its parameter has no shape or is of another type than
    // the local; the local is captured or named in another block; or the call has no body of its own.
    [Fact]
    public void AnyOtherArgumentKeepsItsStorage()
    {
        var temporaries = new Temporaries(new([], [], 13));
        Assert.Same(ArgumentLanePlan.Empty, Find(Passing([Pair], Pair, At(0, CilOperation.Nop)), temporaries, producer: null));
        Assert.Same(ArgumentLanePlan.Empty, Find(Passing([Pair], Pair, Value(0)), temporaries));
        Assert.Same(ArgumentLanePlan.Empty, Find(Passing([Other], Other, Load(0)), temporaries));
        Assert.Same(ArgumentLanePlan.Empty, Find(Passing([Other], Pair, Load(0)), temporaries));
        Assert.Same(ArgumentLanePlan.Empty, Find(Passing([Pair], Pair, Load(0)), temporaries, captured: 0));
        Assert.Same(ArgumentLanePlan.Empty, Find(Passing([Pair], Pair, Load(0), Block(1, Return(11), Load(10))), temporaries));
        Assert.Same(ArgumentLanePlan.Empty, Find(Passing([Pair], Pair, Load(0)), temporaries, hasBody: false));
        Assert.Same(ArgumentLanePlan.Empty, Find(Method([Pair], Block(0, Return(2), Load(0), At(1, CilOperation.Call))), temporaries));
        Assert.Equal(0, temporaries.Count);
        Assert.Same(ArgumentLanePlan.Empty, Find(Passing([Pair], Pair, Load(0)), new Temporaries(null)));
    }

    // Both arguments trace to one load of the local: the second finds it in lanes already.
    [Fact]
    public void ALocalIsPlannedForOneArgument()
    {
        var temporaries = new Temporaries(new([], [], 13));

        var plan = Find(Method([Pair], Block(0, Return(9), Load(0), Call(1, new(IntType, [Pair, Pair])))), temporaries, producer: 0);

        Assert.Equal([(1, 0)], plan.Arguments.Keys);
        Assert.Equal(1, temporaries.Count);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new ArgumentLaneFinder(new PairShapes(), new CallsThatHaveBodies(true), new Producers(null), new Temporaries(null));
        var method = Method([Pair], Block(0, Return(0)));
        var references = new Dictionary<int, LocalReferences>();
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, references, Locals()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(method, null!, Locals()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(method, references, null!));
    }

    private static StructuredMethod Passing(ImmutableArray<CliTypeIdentity> locals, CliTypeIdentity parameter, CilInstruction producer,
        params StructuredBlockDefinition[] others) =>
        Method(locals, [Block(0, Return(2), producer, Call(1, new(IntType, [parameter]))), .. others]);

    private static ArgumentLanePlan Find(StructuredMethod method, Temporaries temporaries, bool hasBody = true, int? producer = -1,
        params int[] captured) =>
        new ArgumentLaneFinder(new PairShapes(), new CallsThatHaveBodies(hasBody), new Producers(producer), temporaries)
            .Find(method, new LocalReferenceReader().Read(method), Locals(captured));

    // Each value is pushed by an instruction of its own just before the call, unless one producer is given for all.
    private sealed class Producers(int? producer) : IArgumentProducerFinder
    {
        public int? Find(ImmutableArray<CilInstruction> instructions, int call, int depth) =>
            producer == -1 ? call - 1 - depth : producer;
    }

    private sealed class Temporaries(TemporaryLanes? lanes) : ITemporaryLanePlanner
    {
        public int Count { get; private set; }

        public TemporaryLanes? Plan(ImmutableArray<CilInstruction> instructions, int local, int load, int call, StructResultShape shape)
        {
            Assert.Same(PairShape, shape);
            Count++;
            return lanes;
        }
    }
}
