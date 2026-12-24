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

public sealed class RootFrameEntryEmitterTests
{
    private sealed class RecordingLazyFrames : ILazyRootFrameEmitter
    {
        public List<(LazyRootFrameStep Step, IReadOnlySet<int>? Published)> Calls { get; } = [];

        public void Emit(IWasmInstructionWriter code, LazyRootFrameStep step, MethodEmissionContext context,
            StructuredExceptionGroupId? group = null, IReadOnlySet<int>? publishedSlots = null)
        {
            Calls.Add((step, publishedSlots));
            code.Write(RootPublicationFixtures.Marker((int)step + 100));
        }
    }

    private static RootPublicationSite Site(ImmutableHashSet<int>? entered)
    {
        var (context, safepoint) = RootPublicationFixtures.Safepoint(RootPublicationFixtures.A);
        context = context with { LazyRootFrame = entered is null ? null : new LazyRootFramePlan([], entered) };
        return RootPublicationFixtures.Site(context, safepoint, [RootPublicationFixtures.A]);
    }

    private static (RootFrameEntry Entry, RecordingLazyFrames Frames, RecordingInstructionWriter Code) Emit(
        ImmutableHashSet<int>? entered, StoredRootSlots stored)
    {
        var frames = new RecordingLazyFrames();
        var code = new RecordingInstructionWriter();
        return (new RootFrameEntryEmitter(frames).Emit(code, Site(entered), stored), frames, code);
    }

    [Fact]
    public void AMethodThatEntersItsFrameOnEntryNeedsNothing()
    {
        var (entry, frames, code) = Emit(null, new(new HashSet<int> { 0 }, true));

        Assert.Equal(RootFrameEntry.Unguarded, entry);
        Assert.Empty(frames.Calls);
        Assert.Empty(code.ToInstructions());
    }

    [Fact]
    public void AFrameAlreadyEnteredHereNeedsNothing()
    {
        var (entry, frames, code) = Emit([0], new(new HashSet<int> { 0 }, true));

        Assert.Equal(RootFrameEntry.Unguarded, entry);
        Assert.Empty(frames.Calls);
        Assert.Empty(code.ToInstructions());
    }

    [Fact]
    public void ALiveRootEntersTheFrameFirstLeavingTheSlotsItStoresUnzeroed()
    {
        var stored = new StoredRootSlots(new HashSet<int> { 0, 2 }, true);

        var (entry, frames, code) = Emit([], stored);

        Assert.Equal(RootFrameEntry.Unguarded, entry);
        var call = Assert.Single(frames.Calls);
        Assert.Equal(LazyRootFrameStep.Ensure, call.Step);
        Assert.Same(stored.Slots, call.Published);
        Assert.Equal([RootPublicationFixtures.Marker((int)LazyRootFrameStep.Ensure + 100)], code.ToInstructions());
    }

    [Fact]
    public void AnEnteredFrameWithNothingToStoreIsNotEnteredForIt()
    {
        var (entry, frames, code) = Emit([], new(new HashSet<int>(), false));

        Assert.Equal(RootFrameEntry.NothingToPublish, entry);
        Assert.Empty(frames.Calls);
        Assert.Empty(code.ToInstructions());
    }

    [Fact]
    public void ClearsOnlyRunInAFrameTheMethodHasEntered()
    {
        var (entry, frames, code) = Emit([], new(new HashSet<int> { 1 }, false));

        Assert.Equal(RootFrameEntry.Guarded, entry);
        Assert.Equal(LazyRootFrameStep.Test, Assert.Single(frames.Calls).Step);
        Assert.Equal(
            [RootPublicationFixtures.Marker((int)LazyRootFrameStep.Test + 100),
                WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType))],
            code.ToInstructions());
    }

    [Fact]
    public void RejectsAMissingFrameEmitter() =>
        Assert.Throws<ArgumentNullException>(() => new RootFrameEntryEmitter(null!));
}
