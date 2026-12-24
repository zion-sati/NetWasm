// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests.RootPublication;

public sealed class PromotedRootLaneFinderTests
{
    private sealed class FixedCallLane(int? lane) : ICallArgumentLaneFinder
    {
        public int? Find(InstructionEmissionRequest request, RootSource source) => lane;
    }

    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(new AssemblyIdentity("RootPublicationTests"), "Test", "Pair", true);

    private static StructResultShape Shape()
    {
        var int32 = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        return new(Pair, [new(0, 4, int32, CliValueKind.I4), new(4, 4, int32, CliValueKind.I4)], 8);
    }

    private static int? Find(RootSource source, int? callLane = null, MethodEmissionContext? context = null) =>
        new PromotedRootLaneFinder(new FixedCallLane(callLane))
            .Find(CreateInstructionRequest(CilOperation.Call, context: context), source);

    [Fact]
    public void ALaneOfAStructTheCallTakesFromLanesWins() =>
        Assert.Equal(9, Find(new(RootSourceKind.EvaluationStack, 0, 4), callLane: 9));

    [Fact]
    public void AFieldOfAnArgumentReadInPlaceIsInTheParameterHoldingIt()
    {
        var context = CreateMethodEmissionContext() with
        {
            InPlaceFieldArguments = ImmutableDictionary<int, FieldArgument>.Empty.Add(2, new(Shape(), FirstParameter: 10)),
        };

        Assert.Equal(11, Find(new(RootSourceKind.Argument, 2, 4), context: context));
    }

    [Fact]
    public void AnInPlaceArgumentWithNoFieldAtTheRootsOffsetIsRejected()
    {
        var context = CreateMethodEmissionContext() with
        {
            InPlaceFieldArguments = ImmutableDictionary<int, FieldArgument>.Empty.Add(2, new(Shape(), FirstParameter: 10)),
        };

        var failure = Assert.Throws<InvalidOperationException>(() => Find(new(RootSourceKind.Argument, 2, 8), context: context));

        Assert.Contains("Argument 2 in place has no field at 8", failure.Message);
    }

    [Fact]
    public void AFieldOfAPromotedAggregateIsInItsLaneLocal()
    {
        var context = CreateMethodEmissionContext() with
        {
            ManagedAggregateValues = new(ManagedAggregateSsaPlan.Empty, ImmutableDictionary<ManagedAggregateSsaLane, int>.Empty
                .Add(new(new(ManagedAggregateStorageKind.Argument, 3), 8), 40)
                .Add(new(new(ManagedAggregateStorageKind.Local, 3), 8), 41)),
        };

        Assert.Equal(40, Find(new(RootSourceKind.Argument, 3, 8), context: context));
        Assert.Equal(41, Find(new(RootSourceKind.Local, 3, 8), context: context));
    }

    [Fact]
    public void AnythingElseHasNoPromotedLane()
    {
        var context = CreateMethodEmissionContext() with
        {
            ManagedAggregateValues = new(ManagedAggregateSsaPlan.Empty, ImmutableDictionary<ManagedAggregateSsaLane, int>.Empty
                .Add(new(new(ManagedAggregateStorageKind.Local, 3), 8), 41)),
        };

        // A field at another offset, a value held whole, and a source that is neither an argument nor a local.
        Assert.Null(Find(new(RootSourceKind.Local, 3, 12), context: context));
        Assert.Null(Find(new(RootSourceKind.Local, 3), context: context));
        Assert.Null(Find(new(RootSourceKind.EvaluationStack, 3, 8), context: context));
    }

    [Fact]
    public void RejectsAMissingCallArgumentLaneFinder() =>
        Assert.Throws<ArgumentNullException>(() => new PromotedRootLaneFinder(null!));
}
