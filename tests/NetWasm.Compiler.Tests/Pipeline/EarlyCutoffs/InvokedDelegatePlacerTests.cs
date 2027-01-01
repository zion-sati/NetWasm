// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// The functions of the edit's methods end at 11.
public sealed class InvokedDelegatePlacerTests
{
    private static readonly MethodInstanceModel First = Invoke("First", 0x06000011);
    private static readonly MethodInstanceModel Second = Invoke("Second", 0x06000012);
    private static readonly MethodInstanceModel Had = Invoke("Had", 0x06000013);

    [Fact]
    public void EachTypeTakesTwoFunctionsAfterThoseOfTheMethods()
    {
        Assert.True(Place(Kept(16), Second, Had, First).Holds(out var placed, out _));

        Assert.Equal([First, Second], placed!.InvokedDelegates);
        Assert.Equal([new(First.DeclaringType.CanonicalName, CompiledMethodKey.Of(First), 12, 14), new(Second.DeclaringType.CanonicalName, CompiledMethodKey.Of(Second), 13, 15)],
            placed.Facts.PatchLedger!.Delegates);
        Assert.Equal((16, 11), (placed.Facts.PatchLedger.NextFunction, placed.AppendedFrom));
        Assert.Equal([3, 11, 12, 13, 14, 15], placed.Facts.SlottedFunctions);
        Assert.Equal(new WasmFunctionIndex(13), placed.Plans.Target.FunctionIndices.DelegateInvokeHelpers[Second.DeclaringType.CanonicalName]);
        Assert.Equal(new WasmFunctionIndex(14), placed.Plans.Target.FunctionIndices.DelegateMulticastHelpers[First.DeclaringType.CanonicalName]);
    }

    // The first functions that the edit adds are then these.
    [Fact]
    public void AnEditMayAddNoMethod()
    {
        var kept = Kept(14);

        Assert.True(Place(kept with { AppendedFrom = int.MaxValue }, First).Holds(out var placed, out _));

        Assert.Equal(12, placed!.AppendedFrom);
    }

    [Fact]
    public void AProgramThatHasTheFunctionsKeepsThem()
    {
        var kept = Kept(16);

        Assert.True(Place(kept, Had).Holds(out var placed, out _));
        Assert.Same(kept, placed);
        Assert.True(Place(kept = kept with { Facts = kept.Facts with { PatchLedger = null } }, First).Holds(out placed, out _));
        Assert.Same(kept, placed);
    }

    [Fact]
    public void WhatHasNoPlaceIsAnObstacle()
    {
        Assert.False(Place(Kept(15), First, Second).Holds(out _, out var obstacle));
        Assert.Equal("the room for the functions of edits is full", obstacle);
        Assert.False(new InvokedDelegatePlacer(new Methods(null), new Invoked([First]), new AppendedDelegateJoiner()).Place(Kept(16), Written(Edited()), EditedMethodFixtures.Metadata())
            .Holds(out _, out obstacle));
        Assert.Equal("no place", obstacle);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (methods, invoked, joiner) = (new Methods(Kept(16)), new Invoked([]), new AppendedDelegateJoiner());
        var placer = new InvokedDelegatePlacer(methods, invoked, joiner);

        Assert.Throws<ArgumentNullException>("written", () => placer.Place(Kept(16), null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => placer.Place(Kept(16), Written(Edited()), null!));
        Assert.Throws<ArgumentNullException>("methods", () => new InvokedDelegatePlacer(null!, invoked, joiner));
        Assert.Throws<ArgumentNullException>("invoked", () => new InvokedDelegatePlacer(methods, null!, joiner));
        Assert.Throws<ArgumentNullException>("joiner", () => new InvokedDelegatePlacer(methods, invoked, null!));
    }

    private static CutoffFinding<KeptCompilation> Place(KeptCompilation kept, params MethodInstanceModel[] invoked) =>
        new InvokedDelegatePlacer(new Methods(kept), new Invoked(invoked), new AppendedDelegateJoiner()).Place(kept, Written(Edited(EditedMethodFixtures.Analysis(First))), EditedMethodFixtures.Metadata());

    private static MethodInstanceModel Invoke(string type, int token) => Method(token) with { DeclaringType = CliTypeIdentity.Named(App, "", type, false) };

    private static KeptCompilation Kept(int end)
    {
        var plans = Plans(Program());
        var functions = plans.Target.FunctionIndices with { DelegateInvokeHelpers = ImmutableDictionary<string, WasmFunctionIndex>.Empty.Add(Had.DeclaringType.CanonicalName, new(2)) };
        return new(new([], [], [], []), new("", 96, StageFixtures.Manifest, [], [], null, false, null, null)
        {
            SlottedFunctions = [3, 11],
            PatchLedger = new PatchLedger(0, 0, 1, 12, end),
        }, plans with { Target = plans.Target with { FunctionIndices = functions } }, new(new(UnitStore.Empty), new(Last())), new(new Dictionary<string, int>(), 0))
        { AppendedFrom = 11 };
    }

    private sealed class Methods(KeptCompilation? placed) : IAppendedMethodPlacer
    {
        public CutoffFinding<KeptCompilation> Place(KeptCompilation kept, WrittenMethods written, ProgramMetadataServices metadata) =>
            placed is null ? CutoffFinding<KeptCompilation>.Blocked("no place") : placed;
    }

    private sealed class Invoked(MethodInstanceModel[] invokes) : IInvokedDelegateReaderFactory, IInvokedDelegateReader
    {
        public IInvokedDelegateReader Create(ITypeRepository types, IMethodRepository methods, ITypeClassifier typeClassifier) => this;

        public IEnumerable<MethodInstanceModel> Read(IEnumerable<CilInstruction> instructions)
        {
            Assert.NotEmpty(instructions);
            return invokes;
        }
    }
}
