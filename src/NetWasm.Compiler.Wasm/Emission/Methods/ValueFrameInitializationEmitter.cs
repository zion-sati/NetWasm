// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal sealed class ValueFrameInitializationEmitter(
    ITargetLayout layouts,
    IValueLayoutProvider values,
    IValueFrameAddressEmitter addresses) : IValueFrameInitializationEmitter
{
    public void Initialize(
        IWasmInstructionWriter code,
        StructuredMethodHeader header,
        MethodEmissionContext context)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(context);

        EmitRuns(code, context, LocalRanges(header, context));
        EmitRuns(code, context, FilterLocalRanges(header, context));
        EmitRuns(code, context, context.FilterEnvironment.AnchorOffsets.Values
            .Select(offset => new StorageRange(offset, layouts.Target.AddressSize)));
        foreach (var (offset, size) in context.ValueFrameReferences.EntryClears)
            EmitRange(code, context, new StorageRange(offset, size));
    }

    // Under localsinit every local starts zeroed. Without it (SkipLocalsInit) a local starts with
    // what its frame held, as on .NET, except storage the collector traces: a local that holds a
    // reference or a byref is a root wherever its address reaches, so it starts zeroed either way.
    private IEnumerable<StorageRange> LocalRanges(
        StructuredMethodHeader header,
        MethodEmissionContext context) =>
        context.ValueLayout.LocalOffsets
            .Where(item => header.InitializesLocals || HoldsReferences(header.LocalSignatureTypes[item.Key]))
            .Select(item => new StorageRange(
                item.Value,
                GetStorageSize(header.LocalSignatureTypes[item.Key])));

    private bool HoldsReferences(CliTypeIdentity type) => type.StackKind switch
    {
        CliValueKind.ValueType => values.GetValueLayout(type) is var layout &&
            (layout.ContainsReferences || !layout.ByReferenceOffsets.IsEmpty),
        CliValueKind.ManagedReference or CliValueKind.ManagedAddress => true,
        _ => false,
    };

    private IEnumerable<StorageRange> FilterLocalRanges(
        StructuredMethodHeader header,
        MethodEmissionContext context) =>
        context.FilterEnvironment.Captures.Values
            .Where(capture => !capture.Slot.IsArgument &&
                (!context.ValueLayout.LocalOffsets.TryGetValue(
                    capture.Slot.Index,
                    out var localOffset) ||
                    localOffset != capture.Offset))
            .Select(capture => new StorageRange(
                capture.Offset,
                GetStorageSize(header.LocalSignatureTypes[capture.Slot.Index])));

    private int GetStorageSize(CliTypeIdentity type) =>
        type.StackKind == CliValueKind.ValueType
            ? values.GetValueLayout(type).Size
            : layouts.Target.GetStorageSize(type);

    // Ranges closer than this join one run: zeroing the gap costs at most one more store.
    internal const int RunGap = 16;

    // The runs these ranges are zeroed in, in frame order. Ranges that overlap, touch or lie less than RunGap bytes apart
    // join a run; farther apart, each run is zeroed on its own, so storage laid out between them (a value local without
    // localsinit, a scratch slot) keeps what its frame held however far apart inlining spreads the locals that must start
    // zeroed.
    private static IEnumerable<StorageRange> Runs(IEnumerable<StorageRange> ranges)
    {
        StorageRange? run = null;
        foreach (var range in ranges.OrderBy(range => range.Offset))
        {
            if (run is { } open && range.Offset - (open.Offset + open.Size) < RunGap)
            {
                run = open with { Size = Math.Max(open.Size, checked(range.Offset + range.Size - open.Offset)) };
                continue;
            }
            if (run is { } closed) yield return closed;
            run = range;
        }
        if (run is { } last) yield return last;
    }

    private void EmitRuns(
        IWasmInstructionWriter code,
        MethodEmissionContext context,
        IEnumerable<StorageRange> ranges)
    {
        foreach (var run in Runs(ranges))
            EmitRange(code, context, run);
    }

    private void EmitRange(
        IWasmInstructionWriter code,
        MethodEmissionContext context,
        StorageRange storage) =>
        FrameRangeZeroing.Emit(code, layouts.Target, writer => addresses.Emit(writer, context, storage.Offset), storage.Size);

    private readonly record struct StorageRange(int Offset, int Size);
}
