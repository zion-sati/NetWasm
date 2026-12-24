// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

internal sealed class ByRefAccessRecorder(INonNullSlotRecorder nonNullSlots) : IByRefAccessRecorder
{
    private readonly INonNullSlotRecorder _nonNullSlots = nonNullSlots ?? throw new ArgumentNullException(nameof(nonNullSlots));

    public void Record(BasicBlock block, int index, ImmutableArray<CliValueKind> stack, ByRefBlockState state, ByRefEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(block);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(evidence);
        var instruction = block.Instructions[index];
        var origins = state.Stack;
        // An unaligned access is not checked, so it needs no proof and gives none.
        var depths = CilAddressAccesses.IsUnaligned(block.Instructions, index) ? [] : CilAddressAccesses.Depths(instruction.Operation)
            .Where(depth => stack[^depth] == CliValueKind.ManagedAddress)
            .ToArray();
        if (depths.Length == 0) return;
        Classify(block.Index, instruction.Offset, depths.Select(depth => Proven(origins[^depth], state.Witnesses)), evidence);
        // An access through a null address throws, so past it the slot it read holds a non-null one.
        foreach (var depth in depths)
        {
            switch (origins[^depth])
            {
                // A slot this block stored holds the address the access went through, now known non-null, as a
                // ref local foreach sets is read for each field.
                case { Kind: AddressOriginKind.Stored, Slot: var written }:
                    state.Stored[written] = AddressOrigin.NonNull;
                    break;
                case { Kind: AddressOriginKind.Loaded, Slot: var slot }:
                    state.Dereferenced.Add(slot);
                    _nonNullSlots.Record(slot, block.Index, evidence);
                    break;
            }
        }
        if (!Reaches(instruction)) return;
        foreach (var depth in depths)
        {
            if (origins[^depth].Value is { } address) state.Witnesses = state.Witnesses.With(address);
        }
    }

    // An address an access before it reached, the same slots' value up to 64 KiB below, is non-null.
    private static AddressOrigin Proven(AddressOrigin address, AddressWitnesses witnesses) =>
        address.Kind != AddressOriginKind.NonNull && address.Value is { } value && !witnesses.IsEmpty && witnesses.Proves(value)
            ? AddressOrigin.NonNull
            : address;

    // An access that shows its address reached: one that reads or writes bytes at the address itself, of a type that has
    // some, a primitive (a native int too) or a vector. A field's access reads past the address it checks, and a type of
    // unknown size may have no bytes to read.
    private static bool Reaches(CilInstruction instruction) =>
        instruction.Operation is CilOperation.LoadObject or CilOperation.StoreObject or CilOperation.InitializeObject or
            CilOperation.CopyObject &&
        ((CilOperand.TypeIdentity)instruction.Operand!).Value is var type &&
        (KnownSizeRewriter.Size(type) is not null || type.CanonicalName is "primitive:nativeint" or "primitive:nativeuint");

    private static void Classify(int block, int offset, IEnumerable<AddressOrigin> addresses, ByRefEvidence evidence)
    {
        var slots = new List<Slot>();
        foreach (var address in addresses)
        {
            switch (address.Kind)
            {
                case AddressOriginKind.NonNull:
                    continue;
                case AddressOriginKind.Loaded:
                    slots.Add(address.Slot);
                    continue;
                default:
                    return;
            }
        }
        if (slots.Count == 0) evidence.Proven.Add(offset);
        else evidence.Unproven.Add((block, offset, slots));
    }
}
