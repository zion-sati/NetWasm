// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Inlining;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// An edited method's calls pair, in offset order, with the calls the last compile planned for it.
public sealed class EditedFlowCallPairerTests
{
    private static readonly MethodInstanceModel Caller = EditedMethodFixtures.Method(0x06000001);
    private static readonly MethodInstanceModel Virtual = EditedMethodFixtures.Method(0x06000002, isVirtual: true);
    private static readonly MethodInstanceModel Direct = EditedMethodFixtures.Method(0x06000003);

    [Fact]
    public void CallsTheFlowDispatchesPairInOffsetOrder()
    {
        var later = Site(9, Virtual);
        var first = Site(4, Virtual);

        Assert.True(Pair([later, Site(6, Direct), first], [new(2, Virtual.CanonicalName), new(3, Direct.CanonicalName),
            new(5, Virtual.CanonicalName)]).Holds(out var calls, out _));

        Assert.Equal([new(first, $"{Caller.CanonicalName}@00000002"), new(later, $"{Caller.CanonicalName}@00000005")], calls.Calls);
    }

    [Fact]
    public void AMethodWithoutCallsPairsNothing()
    {
        Assert.True(Pair([], []).Holds(out var calls, out _));
        Assert.Empty(calls.Calls);
    }

    [Fact]
    public void AnotherNumberOfCallsDoesNotPair()
    {
        Assert.False(Pair([Site(4, Virtual)], []).Holds(out _, out var obstacle));
        Assert.Equal($"{Caller.CanonicalName} has 1 dispatched calls, where the last compile had 0", obstacle);
    }

    [Fact]
    public void ACallToAnotherDeclarationDoesNotPair()
    {
        Assert.False(Pair([Site(4, Virtual)], [new(4, "Other")]).Holds(out _, out var obstacle));
        Assert.Equal($"{Caller.CanonicalName}'s dispatched call 0 calls {Virtual.CanonicalName}, where the last compile's called Other",
            obstacle);
    }

    private static DispatchCallSiteModel Site(int offset, MethodInstanceModel declaration) =>
        new(Caller.CanonicalName, offset, declaration, []);

    private static CutoffFinding<EditedFlowCalls> Pair(DispatchCallSiteModel[] sites, ImmutableArray<FlowSiteRecord> before) =>
        new EditedFlowCallPairer().Pair(EditedMethodFixtures.Edited(sites, EditedMethodFixtures.Analysis(Caller)),
            new Dictionary<string, MethodContributionRecord>
            {
                [Caller.CanonicalName] = new("App", 0x06000001, default) { FlowSites = before },
            },
            Preparation());

    private static CompilationPreparation Preparation() => new(
        ComponentBoundaryContract.Empty, new(Caller.Definition, []), [], ReachabilityRoots.Empty, null, null,
        new WasmOptimizationSettings(FinalWasmOptimization.O0, ManagedOptimizationMode.Development,
            WasmInlineAnnotationSelection.SizeAware, WasmInlineAnnotationSelection.SizeAware)
        { ReceiverFlowDispatch = ReceiverFlowDispatchPolicy.EveryVirtualCall },
        PlatformWorldCapabilities.Of(false, false, false));
}
