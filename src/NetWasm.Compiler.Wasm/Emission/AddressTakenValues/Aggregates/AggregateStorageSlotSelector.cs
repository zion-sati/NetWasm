// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;

internal sealed class AggregateStorageSlotSelector : IAggregateStorageSlotSelector
{
    public ImmutableArray<AddressTakenAggregateStorageSlot> Select(
            int size,
            IEnumerable<KeyValuePair<int, AddressTakenAggregateProjection>> projections,
            Dictionary<int, CilOperation> operations,
            int synchronizationTouches)
    {
        var materialized = projections.ToImmutableArray();
        return EnumerateStorageLayouts(size)
            .Where(layout => materialized.All(projection =>
                Supports(layout, projection.Value)))
            .Select(layout => new
            {
                Layout = layout,
                Score = materialized.Sum(projection =>
                    ProjectionCost(
                        layout,
                        projection.Value,
                        operations[projection.Key])) +
                    synchronizationTouches * layout.Length,
            })
            .OrderBy(candidate => candidate.Score)
            .ThenBy(candidate => candidate.Layout.Length)
            .ThenBy(candidate => string.Join(
                ',',
                candidate.Layout.Select(slot => $"{slot.ByteOffset}:{slot.Size}")),
                StringComparer.Ordinal)
            .First()
            .Layout;
    }

    private static ImmutableArray<ImmutableArray<AddressTakenAggregateStorageSlot>>
        EnumerateStorageLayouts(int size)
    {
        var layouts = ImmutableArray.CreateBuilder<
            ImmutableArray<AddressTakenAggregateStorageSlot>>();
        Enumerate(0, []);
        return layouts.ToImmutable();

        void Enumerate(
            int offset,
            ImmutableArray<AddressTakenAggregateStorageSlot> slots)
        {
            if (offset == size)
            {
                layouts.Add(slots);
                return;
            }

            foreach (var storageSize in new[] { sizeof(long), sizeof(int) })
            {
                if (offset + storageSize > size)
                {
                    continue;
                }
                var slot = new AddressTakenAggregateStorageSlot(
                    offset,
                    storageSize,
                    storageSize == sizeof(long)
                        ? CliValueKind.I8
                        : CliValueKind.I4);
                Enumerate(offset + storageSize, slots.Add(slot));
            }
        }
    }

    private static bool Supports(
        ImmutableArray<AddressTakenAggregateStorageSlot> slots,
        AddressTakenAggregateProjection projection) =>
        slots.Any(slot =>
            slot.ByteOffset == projection.ByteOffset &&
            slot.Size == projection.Size &&
            slot.StackKind == projection.StackKind) ||
        projection.StackKind == CliValueKind.I8 &&
        slots.Any(slot =>
            slot.ByteOffset == projection.ByteOffset &&
            slot.StackKind == CliValueKind.I4) &&
        slots.Any(slot =>
            slot.ByteOffset == projection.ByteOffset + sizeof(int) &&
            slot.StackKind == CliValueKind.I4);

    private static int ProjectionCost(
        ImmutableArray<AddressTakenAggregateStorageSlot> slots,
        AddressTakenAggregateProjection projection,
        CilOperation operation)
    {
        var direct = slots.Any(slot =>
            slot.ByteOffset == projection.ByteOffset &&
            slot.Size == projection.Size &&
            slot.StackKind == projection.StackKind);
        return direct
            ? 1
            : operation == CilOperation.LoadField ? 6 : 7;
    }
}
