// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

// A field access takes part as an access of its object, held in a slot or a row: an instance method that reads several
// fields of `this` checks it once.
internal sealed class FieldReceiverRecorder : IArrayAccessRecorder
{
    public ImmutableArray<CilOperation> Operations { get; } =
        [CilOperation.LoadField, CilOperation.LoadFieldAddress, CilOperation.StoreField];

    public void Record(ArrayAccessSite site, ArrayAccessFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        var (block, instruction, stack, origins) = site;
        // The object, beneath the value for a store.
        var receiver = instruction.Operation == CilOperation.StoreField ? 2 : 1;
        if (stack.Length >= receiver && stack[^receiver] == CliValueKind.ManagedReference &&
            origins[^receiver].Slot is { } owner && !facts.Exposed.Contains(owner))
        {
            facts.Dereference(owner, instruction.Offset, block);
            facts.CheckedReferences.Add(owner);
        }
        else if (stack.Length >= receiver && stack[^receiver] == CliValueKind.ManagedReference &&
            origins[^receiver].Of is { } ownerRow && !ownerRow.Exposed(facts.Exposed))
        {
            if (!facts.CheckedRows.Add(ownerRow)) facts.NonNull.Add(instruction.Offset);
        }
    }
}
