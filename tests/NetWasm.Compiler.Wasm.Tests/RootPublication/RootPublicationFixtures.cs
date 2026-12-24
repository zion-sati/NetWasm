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

internal static class RootPublicationFixtures
{
    public static readonly RootSource A = new(RootSourceKind.Argument, 0);
    public static readonly RootSource B = new(RootSourceKind.Local, 1);

    // A marker a fake writes, to tell which collaborator wrote what and in which order.
    public static WasmInstruction Marker(int value) =>
        WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(value));

    public static MethodRootMap Map(params (RootSource Source, int Slot)[] slots) =>
        new(EntryKey, slots.ToImmutableDictionary(entry => entry.Source, entry => entry.Slot),
            ImmutableDictionary<int, SafepointRootMap>.Empty);

    // A safepoint at offset 0 holding the roots, over a map that gives the n-th of them its n-th slot.
    public static (MethodEmissionContext Context, SafepointRootMap Safepoint) Safepoint(params RootSource[] roots)
    {
        var safepoint = new SafepointRootMap(0, [.. roots], []);
        var map = new MethodRootMap(EntryKey,
            roots.Select((source, slot) => (source, slot)).ToImmutableDictionary(entry => entry.source, entry => entry.slot),
            ImmutableDictionary<int, SafepointRootMap>.Empty.Add(0, safepoint));
        return (CreateMethodEmissionContext() with { RootMap = map }, safepoint);
    }

    public static RootPublicationSite Site(
        MethodEmissionContext context,
        SafepointRootMap safepoint,
        RootSource?[] bySlot,
        bool constructorCall = false) =>
        new(context, 0, safepoint, constructorCall, safepoint.Roots, [.. bySlot]);
}

// Hands back what it was configured with, and records what it was asked.
internal sealed class FakeSlotBinder(ImmutableArray<RootSource?> bound, List<string> calls) : IRootSlotBinder
{
    public ImmutableArray<RootSource?> Bind(MethodRootMap map, ImmutableArray<RootSource> roots)
    {
        calls.Add("bind");
        return bound;
    }
}

internal sealed class FakeFilterRoots(List<string> calls) : IFilterEnvironmentRootEmitter
{
    public void Emit(IWasmInstructionWriter code, MethodEmissionContext context) => calls.Add("filter");
}

internal sealed class FakeSlotSelector(StoredRootSlots stored, List<string> calls) : IStoredRootSlotSelector
{
    public StoredRootSlots Select(RootPublicationSite site)
    {
        calls.Add("select");
        return stored;
    }
}

internal sealed class FakeFrameEntry(RootFrameEntry entry, List<string> calls) : IRootFrameEntryEmitter
{
    public RootFrameEntry Emit(IWasmInstructionWriter code, RootPublicationSite site, StoredRootSlots stored)
    {
        calls.Add("enter");
        return entry;
    }
}

internal sealed class FakeSlotStores(List<string> calls) : IRootSlotStoreEmitter
{
    public void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code, int slot, RootSource? source) =>
        calls.Add($"store {slot} {(source is null ? "none" : source.Value.Kind.ToString())}");
}
