// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Tests.Aggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;
using static NetWasm.Compiler.Wasm.Tests.Aggregates.AggregateFixture;

namespace NetWasm.Compiler.Wasm.Tests.ByRefAggregates;

using static ByRefFixture;

public sealed class ByRefBlockOriginTrackerTests
{
    private static ByRefOriginScan Track(Steps steps, StructuredMethod method)
    {
        var scan = ByRefFixture.Scan();
        var request = new ManagedByRefAggregatePromotionRequest(method, AggregateFixture.Caller,
            Lookups.Of(ImmutableDictionary<ManagedCallSiteKey, ManagedCallSite>.Empty), true);
        new ByRefBlockOriginTracker(steps, steps, steps, steps, steps).Track(scan, request, method.Blocks[method.EntryBlock]);
        return scan;
    }

    private static StructuredMethod Body(params (CilInstruction, int)[] steps) =>
        AggregateFixture.Method([AggregateFixture.Aggregate], [steps]);

    private static CilInstruction At(int offset, CilOperation operation, int index = 0) =>
        AggregateFixture.I(offset, operation, index);

    [Fact]
    public void PushesTheCandidatesAddressAndItsDuplicates()
    {
        var steps = new Steps();

        Track(steps, Body(
            (At(0, CilOperation.LoadArgument), 0),
            (At(1, CilOperation.Duplicate), 1),
            (At(2, CilOperation.LoadArgument, 1), 2),
            (At(3, CilOperation.Add), 3)));

        Assert.Equal("{0},{0},{}", steps.Seen);
    }

    [Theory]
    [InlineData(CilOperation.StoreArgument)]
    [InlineData(CilOperation.LoadArgumentAddress)]
    public void AParameterAssignedOrAddressedCannotBePromoted(CilOperation operation)
    {
        Assert.Equal([0], Track(new Steps(), Body((At(0, operation), 0))).Rejected);
        Assert.Empty(Track(new Steps(), Body((At(0, operation, 1), 0))).Rejected);
    }

    [Theory]
    [InlineData(CilOperation.CallVirtual)]
    [InlineData(CilOperation.CallIndirect)]
    [InlineData(CilOperation.NewObject)]
    [InlineData(CilOperation.Call)]
    public void ACallThatMayReachTheAddressRejectsEveryCandidate(CilOperation operation) =>
        Assert.Equal([0], Track(new Steps(), Body((At(0, operation), 0))).Rejected);

    [Fact]
    public void APureCallDoesNot() =>
        Assert.Empty(Track(new Steps { Pure = true }, Body((At(0, CilOperation.Call), 0))).Rejected);

    [Theory]
    [InlineData(CilOperation.StoreArrayElement)]
    [InlineData(CilOperation.StoreField)]
    public void AChangeOfOtherMemoryRejectsEveryCandidateUnlessItIsAProjection(CilOperation operation)
    {
        var body = Body((At(0, operation), 0));

        Assert.Equal([0], Track(new Steps { Changes = operation, TakesFields = true }, body).Rejected);
        Assert.Empty(Track(new Steps { TakesFields = true }, body).Rejected);
        Assert.Empty(Track(new Steps { Changes = operation, Projects = true }, body).Rejected);
    }

    [Fact]
    public void ADepthThatDoesNotMatchEscapesWhatWasThereAndSoDoesTheEnd()
    {
        var mismatch = Track(new Steps(), Body((At(0, CilOperation.LoadArgument), 0), (At(1, CilOperation.LoadArgument, 1), 3)));
        var end = Track(new Steps(), Body((At(0, CilOperation.LoadArgument), 0)));

        Assert.Equal([0], mismatch.Rejected);
        Assert.Equal([0], end.Rejected);
    }

    [Fact]
    public void WhatTheAppliersTakeIsNotJudgedAgain()
    {
        var steps = new Steps { TakesFields = true };

        Track(steps, Body((At(0, CilOperation.LoadField), 0), (At(1, CilOperation.LoadObject), 0)));

        Assert.Equal("", steps.Seen);
    }

    [Fact]
    public void AnUnreachableBlockIsNotWalked()
    {
        var method = Body((At(0, CilOperation.StoreArgument), 0));

        Assert.Empty(Track(new Steps(), method with
        {
            InstructionEntryStacks = method.InstructionEntryStacks.Remove(0),
        }).Rejected);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var s = new Steps();
        Assert.Throws<ArgumentNullException>(() => new ByRefBlockOriginTracker(null!, s, s, s, s));
        Assert.Throws<ArgumentNullException>(() => new ByRefBlockOriginTracker(s, null!, s, s, s));
        Assert.Throws<ArgumentNullException>(() => new ByRefBlockOriginTracker(s, s, null!, s, s));
        Assert.Throws<ArgumentNullException>(() => new ByRefBlockOriginTracker(s, s, s, null!, s));
        Assert.Throws<ArgumentNullException>(() => new ByRefBlockOriginTracker(s, s, s, s, null!));
    }

    private sealed class Steps : IByRefFieldOriginApplier, IByRefObjectOriginApplier, IByRefCallPurityDecider,
        IByRefMemoryChangeDecider, IUnmodeledInstructionApplier
    {
        public bool Pure { get; init; }
        public bool TakesFields { get; init; }
        public bool Projects { get; init; }
        public CilOperation? Changes { get; init; }
        public string Seen { get; private set; } = "";

        public bool Decide(CilInstruction instruction) => instruction.Operation == Changes;

        public bool Apply(ByRefOriginScan scan, CilInstruction instruction, List<ImmutableHashSet<ByRefOrigin>> origins)
        {
            if (Projects) scan.Projections.Add(instruction.Offset, Lane().Projection!);
            return Projects || TakesFields && instruction.Operation is CilOperation.LoadField or CilOperation.StoreField;
        }

        public bool Apply(ByRefOriginScan scan, StructuredMethodHeader header, CilInstruction instruction,
            List<ImmutableHashSet<ByRefOrigin>> origins) => TakesFields && instruction.Operation == CilOperation.LoadObject;

        public bool Decide(ManagedByRefAggregatePromotionRequest request, CilInstruction instruction) => Pure;

        public void Apply<TOrigin>(StructuredMethod method, ImmutableArray<CilInstruction> instructions, int index,
            List<ImmutableHashSet<TOrigin>> origins, Action<ImmutableHashSet<TOrigin>> escape)
        {
            if (instructions[index].Operation == CilOperation.Add)
                Seen = Show((IEnumerable<ImmutableHashSet<ByRefOrigin>>)(object)origins);
        }
    }
}
