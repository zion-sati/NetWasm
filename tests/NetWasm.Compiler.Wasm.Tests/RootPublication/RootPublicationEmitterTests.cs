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

public sealed class RootPublicationEmitterTests
{
    private readonly List<string> _calls = [];

    private static readonly StoredRootSlots Stored = new(new HashSet<int> { 0, 2 }, true);

    private RootPublicationEmitter Create(
        ImmutableArray<RootSource?>? bound = null,
        StoredRootSlots? stored = null,
        RootFrameEntry entry = RootFrameEntry.Unguarded) =>
        new(new FakeSlotBinder(bound ?? [RootPublicationFixtures.A, null, RootPublicationFixtures.B], _calls),
            new FakeFilterRoots(_calls),
            new FakeSlotSelector(stored ?? Stored, _calls),
            new FakeFrameEntry(entry, _calls),
            new FakeSlotStores(_calls));

    private static InstructionEmissionRequest Request(params RootSource[] roots)
    {
        var (context, safepoint) = RootPublicationFixtures.Safepoint(roots);
        return CreateInstructionRequest(CilOperation.Call, context: context with
        {
            RootMap = context.RootMap with
            {
                Safepoints = ImmutableDictionary<int, SafepointRootMap>.Empty
                    .Add(0, safepoint with { ConstructorCallRoots = [.. roots.Take(1)] }),
            },
        });
    }

    [Fact]
    public void AnInstructionWithNoSafepointPublishesNothing()
    {
        var request = CreateInstructionRequest(CilOperation.Call);

        Create().Emit(request, new RecordingInstructionWriter());

        Assert.Empty(_calls);
    }

    [Fact]
    public void ASafepointWithNoRootsInAMethodWithNoSlotsPublishesNothing()
    {
        var request = CreateInstructionRequest(CilOperation.Call, context: CreateMethodEmissionContext() with
        {
            RootMap = new(EntryKey, [], ImmutableDictionary<int, SafepointRootMap>.Empty.Add(0, new(0, [], []))),
        });

        Create().Emit(request, new RecordingInstructionWriter());

        Assert.Empty(_calls);
    }

    [Fact]
    public void AConstructorCallWithNoConstructorRootsPublishesOnlyTheFilterEnvironment()
    {
        var (context, safepoint) = RootPublicationFixtures.Safepoint(RootPublicationFixtures.A);
        var request = CreateInstructionRequest(CilOperation.Call, context: context);

        Create().Emit(request, new RecordingInstructionWriter(), constructorCall: true);

        Assert.Equal(["filter"], _calls);
        Assert.Empty(safepoint.ConstructorCallRoots);
    }

    [Fact]
    public void BindsThenPublishesTheFilterEnvironmentThenStoresEachSelectedSlot()
    {
        Create().Emit(Request(RootPublicationFixtures.A, RootPublicationFixtures.B), new RecordingInstructionWriter());

        Assert.Equal(["bind", "filter", "select", "enter", "store 0 Argument", "store 2 Local"], _calls);
    }

    [Fact]
    public void ASlotWithNoSourceIsStoredAsNone()
    {
        Create(stored: new(new HashSet<int> { 1 }, false)).Emit(Request(RootPublicationFixtures.A), new RecordingInstructionWriter());

        Assert.Equal(["bind", "filter", "select", "enter", "store 1 none"], _calls);
    }

    [Fact]
    public void AConstructorCallPublishesTheConstructorRoots()
    {
        Create().Emit(Request(RootPublicationFixtures.A, RootPublicationFixtures.B), new RecordingInstructionWriter(), constructorCall: true);

        Assert.Equal("bind", _calls[0]);
        Assert.Equal(6, _calls.Count);
    }

    [Fact]
    public void WhereTheFramesNotEnteredNothingIsStored()
    {
        Create(entry: RootFrameEntry.NothingToPublish).Emit(Request(RootPublicationFixtures.A), new RecordingInstructionWriter());

        Assert.Equal(["bind", "filter", "select", "enter"], _calls);
    }

    [Fact]
    public void AGuardedPublicationEndsItsBlock()
    {
        var code = new RecordingInstructionWriter();

        Create(entry: RootFrameEntry.Guarded).Emit(Request(RootPublicationFixtures.A), code);

        Assert.Equal([WasmInstruction.NoOperand(WasmOpcodes.End)], code.ToInstructions());
        Assert.Equal("store 2 Local", _calls[^1]);
    }

    [Fact]
    public void AnUnguardedPublicationWritesNoBlockEnd()
    {
        var code = new RecordingInstructionWriter();

        Create().Emit(Request(RootPublicationFixtures.A), code);

        Assert.Empty(code.ToInstructions());
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var bound = new FakeSlotBinder([], _calls);
        var filter = new FakeFilterRoots(_calls);
        var selector = new FakeSlotSelector(Stored, _calls);
        var frames = new FakeFrameEntry(RootFrameEntry.Unguarded, _calls);
        var stores = new FakeSlotStores(_calls);

        Assert.Throws<ArgumentNullException>(() => new RootPublicationEmitter(null!, filter, selector, frames, stores));
        Assert.Throws<ArgumentNullException>(() => new RootPublicationEmitter(bound, null!, selector, frames, stores));
        Assert.Throws<ArgumentNullException>(() => new RootPublicationEmitter(bound, filter, null!, frames, stores));
        Assert.Throws<ArgumentNullException>(() => new RootPublicationEmitter(bound, filter, selector, null!, stores));
        Assert.Throws<ArgumentNullException>(() => new RootPublicationEmitter(bound, filter, selector, frames, null!));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void TheFactoryComposesAnEmitterThatStoresALiveRootIntoItsSlot(WasmTarget target)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var emitter = RootPublicationEmitterFactory.Create(layouts, new FakeFilterRoots(_calls), CreateValueFrameAddresses(layouts),
            new StackStorageAnchorValueEmitter(layouts, CreateValueFrameAddresses(layouts)),
            new LazyRootFrameEmitter(layouts, WasmRuntimeImports.CreateCatalog()));
        var code = new RecordingInstructionWriter();

        emitter.Emit(Request(RootPublicationFixtures.A), code);

        Assert.Equal(["filter"], _calls);
        Assert.Single(code.ToInstructions(), instruction =>
            instruction.Opcode == (target == WasmTarget.Wasm32 ? WasmOpcodes.I32Store : WasmOpcodes.I64Store));
    }
}
