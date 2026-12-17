// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// The locals and arguments a method's exception filters capture: each one a filter body names, and each root a
// safepoint inside a filter body reads. The filter funclet reads them from the filter environment, which the method
// fills from their frame slots, so they need frame storage. Null when the method has no filter.
internal static class FilterCapturedSlots
{
    public static ImmutableHashSet<CapturedSlot>? Find(StructuredMethod method, IExceptionGroupEnumerator exceptionGroups,
        MethodRootMap rootMap)
    {
        var slots = ImmutableHashSet.CreateBuilder<CapturedSlot>();
        var hasFilters = false;
        foreach (var clause in exceptionGroups.Enumerate(method)
                     .Select(group => method.ExceptionGroups[group])
                     .SelectMany(group => group.Clauses))
        {
            if (clause.Kind != CilExceptionRegionKind.Filter ||
                clause.FilterBlock is not { })
            {
                continue;
            }
            hasFilters = true;
            foreach (var instruction in EnumerateInstructions(method, clause.FilterBody))
            {
                bool? isArgument = instruction.Operation switch
                {
                    CilOperation.LoadArgument or CilOperation.StoreArgument or
                        CilOperation.LoadArgumentAddress => true,
                    CilOperation.LoadLocal or CilOperation.StoreLocal or
                        CilOperation.LoadLocalAddress => false,
                    _ => null,
                };
                if (isArgument is bool argument)
                {
                    slots.Add(new CapturedSlot(
                        argument,
                        CilOperandReader.GetIndex(instruction)));
                }
                if (rootMap.Safepoints.TryGetValue(instruction.Offset, out var safepoint))
                {
                    foreach (var source in safepoint.Roots.Concat(safepoint.ConstructorCallRoots))
                    {
                        CapturedSlot? root = source.Kind switch
                        {
                            RootSourceKind.Argument or RootSourceKind.ManagedAddressArgument => new(true, source.Index),
                            RootSourceKind.Local or RootSourceKind.ManagedAddressLocal => new(false, source.Index),
                            _ => null,
                        };
                        if (root is { } captured) slots.Add(captured);
                    }
                }
            }
        }
        return hasFilters ? slots.ToImmutable() : null;
    }

    // The instructions of a filter body's blocks, each block once.
    public static IEnumerable<CilInstruction> EnumerateInstructions(
        StructuredMethod method,
        StructuredSequence? sequence)
    {
        if (sequence is null)
        {
            yield break;
        }

        var seen = new HashSet<StructuredBlockId>();
        foreach (var block in EnumerateBlocks(sequence))
        {
            if (!seen.Add(block))
            {
                continue;
            }
            foreach (var instruction in method.Blocks[block].Instructions)
            {
                yield return instruction;
            }
        }
    }

    // The blocks of the sequence's occurrences in reading order, outside exception regions.
    private static List<StructuredBlockId> EnumerateBlocks(StructuredSequence sequence)
    {
        var blocks = new BlockList();
        blocks.Walk(sequence, default);
        return blocks.Blocks;
    }

    private sealed class BlockList : StructuredOccurrenceWalker<ValueTuple>
    {
        public List<StructuredBlockId> Blocks { get; } = [];

        protected override void VisitOccurrence(StructuredBlockOccurrence occurrence, ValueTuple context) =>
            Blocks.Add(occurrence.Block);
    }
}
