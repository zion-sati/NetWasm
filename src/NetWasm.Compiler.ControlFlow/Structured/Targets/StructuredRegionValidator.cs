// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structured.Targets;

internal sealed class StructuredRegionValidator(
    IStructuredOccurrenceValidator occurrences,
    IStructuredTransferEndValidator transfers) : IStructuredRegionValidator
{
    private readonly IStructuredOccurrenceValidator _occurrences =
        occurrences ?? throw new ArgumentNullException(nameof(occurrences));
    private readonly IStructuredTransferEndValidator _transfers =
        transfers ?? throw new ArgumentNullException(nameof(transfers));

    public void Validate(StructuredRegion region, StructuredMethod method, StructuredValidationScope scope)
    {
        switch (region)
        {
            case StructuredIf conditional:
                _occurrences.Validate(conditional.Condition, method, scope.ActiveGroup, allowConditional: true);
                method.RequireConditional(conditional.Condition.Block);
                break;
            case StructuredLoop loop:
                if (loop.Condition is { } condition)
                {
                    _occurrences.Validate(condition, method, scope.ActiveGroup, allowConditional: true);
                    method.RequireConditional(condition.Block);
                }
                else if (!loop.ContinueBody.Regions.IsEmpty || !loop.ExitBody.Regions.IsEmpty)
                {
                    throw new InvalidOperationException("An unconditional structured loop has a continuation or exit body.");
                }
                break;
            case StructuredPostTestLoop loop:
                _occurrences.Validate(loop.Condition, method, scope.ActiveGroup, allowConditional: true);
                method.RequireConditional(loop.Condition.Block);
                break;
            case StructuredLabeledBlock block:
                // Leaving the body's end reaches Next's code, which follows.
                RequireLabel(block.Next, block.Origin, method);
                break;
            case StructuredLabeledLoop loop:
                RequireLabel(loop.Header, loop.Origin, method);
                _transfers.Validate(loop.Body, method);
                break;
            // A walk enters only a region with bodies, and the last kind of those is a dispatcher.
            default:
                var dispatcher = (StructuredDispatcher)region;
                var blocks = dispatcher.Blocks.Select(block => block.Occurrence.Block).ToHashSet();
                var exits = dispatcher.Exits.Select(exit => exit.Target).ToHashSet();
                if (dispatcher.EntryBlock is { } entry && !blocks.Contains(entry) && !exits.Contains(entry))
                    throw new InvalidOperationException("A dispatcher entry has no block or exit.");
                foreach (var block in dispatcher.Blocks)
                {
                    _occurrences.Validate(block.Occurrence, method, scope.ActiveGroup, allowConditional: true);
                    ValidateDispatcherTarget(block.WhenTrue, blocks, exits);
                    ValidateDispatcherTarget(block.WhenFalse, blocks, exits);
                }
                break;
        }
    }

    private static void ValidateDispatcherTarget(
        StructuredBlockId? target,
        HashSet<StructuredBlockId> blocks,
        HashSet<StructuredBlockId> exits)
    {
        if (target is { } value && !blocks.Contains(value) && !exits.Contains(value))
            throw new InvalidOperationException("A dispatcher transition has no block or exit.");
    }

    // A label names a block of the method, or a copy of one that splitting an irreducible cycle made, which is
    // numbered apart from the method's blocks and names the block it copies, or
    // the end of code laid out with labels, numbered so too, which names the
    // block that code starts at.
    private static void RequireLabel(StructuredBlockId label, StructuredBlockId? origin, StructuredMethod method)
    {
        if (origin is not { } copied)
        {
            method.RequireBlock(label);
            return;
        }
        if (method.Blocks.ContainsKey(label))
            throw new InvalidOperationException("A copied block's label is the number of a block of the method.");
        method.RequireBlock(copied);
    }
}
