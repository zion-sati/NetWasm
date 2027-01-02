// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class TargetPublicationClassifierTests
{
    [Fact]
    public void ACallWithAnIdleTargetLeavesItsRootsToItsTargets()
    {
        Assert.True(Leaves(Context("idle")));
        Assert.False(Leaves(Context()));
        Assert.False(Leaves(CreateMethodEmissionContext()));
    }

    // A handler or a filter of the method could see the frame's roots when the call throws.
    [Fact]
    public void ACallWhoseThrowIsSeenHereDoesNot()
    {
        var context = Context("idle");

        Assert.False(Leaves(context with { ActiveExceptionGroup = new(new(0), null, 0, 1, [], [], [], null, null) }));
        Assert.False(Leaves(context with { IsFilterFunclet = true }));
        Assert.False(Leaves(context with { FilterEnvironment = context.FilterEnvironment with { RootSlotCount = 1 } }));
    }

    // An inline string allocation leaves them to its fallback, and only calls emitted in these two ways have such a branch.
    [Fact]
    public void AnInlineStringAllocationLeavesItsRootsToItsFallback()
    {
        var context = CreateMethodEmissionContext() with { StringAllocations = [0] };

        Assert.True(Leaves(context, CallEmissionKind.RuntimeIntrinsic));
        Assert.False(Leaves(context, CallEmissionKind.VirtualDispatch));
        Assert.False(Leaves(context, CallEmissionKind.Direct));
        Assert.False(Leaves(context with { StringAllocations = [1] }, CallEmissionKind.RuntimeIntrinsic));
        Assert.False(Leaves(Context("idle"), CallEmissionKind.Direct));
    }

    [Fact]
    public void NeedsARequest() =>
        Assert.Throws<ArgumentNullException>(() => new TargetPublicationClassifier().Leaves(null!, CallEmissionKind.VirtualDispatch));

    private static bool Leaves(MethodEmissionContext context, CallEmissionKind kind = CallEmissionKind.VirtualDispatch) =>
        new TargetPublicationClassifier().Leaves(
            CreateInstructionRequest(CilOperation.CallVirtual, [CliValueKind.ManagedReference], new CilOperand.Entity(EntryKey), context), kind);

    private static MethodEmissionContext Context(params string[] idle) => CreateMethodEmissionContext() with
    {
        RootMap = new(EntryKey, [], ImmutableDictionary<int, SafepointRootMap>.Empty.Add(0,
            new(0, [new(RootSourceKind.Local, 0)], []) { IdleTargets = [.. idle] })),
    };
}
