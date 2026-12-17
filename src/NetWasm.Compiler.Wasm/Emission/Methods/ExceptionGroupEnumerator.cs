// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// Each exception group once, depth first from the top-level groups: a group, then the groups in its protected parts,
// its handlers and filters, its continuations and its continuation dispatcher, in that order. The groups and sequences
// still to enumerate wait in a heap stack, each pushed after the ones that follow it, so structured code of any depth
// costs no stack frame per level and each group is yielded once, not passed up through every level.
internal sealed class ExceptionGroupEnumerator : IExceptionGroupEnumerator
{
    public IEnumerable<StructuredExceptionGroupId> Enumerate(StructuredMethod method)
    {
        var seen = new HashSet<StructuredExceptionGroupId>();
        var pending = new Stack<Pending>();
        for (var index = method.TopLevelExceptionGroups.Length - 1; index >= 0; index--)
        {
            pending.Push(new(method.TopLevelExceptionGroups[index], null));
        }

        while (pending.TryPop(out var next))
        {
            if (next.Sequence is { } sequence)
            {
                PushRegions(sequence, pending);
                continue;
            }

            var id = next.Group;
            if (!seen.Add(id))
            {
                continue;
            }

            if (!method.ExceptionGroups.TryGetValue(id, out var group))
            {
                throw new InvalidOperationException(
                    $"structured exception group '{id.Value}' is not defined");
            }

            yield return id;
            PushCode(group, pending);
        }
    }

    // The group's code, to enumerate in order: its protected parts, each clause's handler then filter, its
    // continuations and its continuation dispatcher.
    private static void PushCode(StructuredExceptionGroup group, Stack<Pending> pending)
    {
        if (group.ContinuationDispatcher is { } dispatcher)
        {
            pending.Push(new(default, new StructuredSequence([dispatcher])));
        }

        for (var index = group.NormalContinuations.Length - 1; index >= 0; index--)
        {
            pending.Push(new(default, group.NormalContinuations[index].Body));
        }

        for (var index = group.Clauses.Length - 1; index >= 0; index--)
        {
            var clause = group.Clauses[index];
            if (clause.FilterBody is { } filterBody)
            {
                pending.Push(new(default, filterBody));
            }

            pending.Push(new(default, clause.HandlerBody));
        }

        for (var index = group.ProtectedParts.Length - 1; index >= 0; index--)
        {
            switch (group.ProtectedParts[index])
            {
                case StructuredNestedExceptionGroup nested:
                    pending.Push(new(nested.Group, null));
                    break;
                case StructuredExceptionCode code:
                    pending.Push(new(default, code.Body));
                    break;
            }
        }
    }

    // The sequence's exception regions and nested bodies, to enumerate in reading order.
    private static void PushRegions(StructuredSequence sequence, Stack<Pending> pending)
    {
        for (var index = sequence.Regions.Length - 1; index >= 0; index--)
        {
            switch (sequence.Regions[index])
            {
                case StructuredExceptionRegion exception:
                    pending.Push(new(exception.Group, null));
                    break;
                case StructuredIf conditional:
                    pending.Push(new(default, conditional.WhenFalse));
                    pending.Push(new(default, conditional.WhenTrue));
                    break;
                case StructuredLoop loop:
                    pending.Push(new(default, loop.ExitBody));
                    pending.Push(new(default, loop.ContinueBody));
                    pending.Push(new(default, loop.Body));
                    break;
                case StructuredPostTestLoop loop:
                    pending.Push(new(default, loop.ExitBody));
                    pending.Push(new(default, loop.ContinueBody));
                    pending.Push(new(default, loop.Body));
                    break;
                case StructuredLabeledBlock labeled:
                    pending.Push(new(default, labeled.Body));
                    break;
                case StructuredLabeledLoop labeled:
                    pending.Push(new(default, labeled.Body));
                    break;
                case StructuredDispatcher dispatcher:
                    for (var exit = dispatcher.Exits.Length - 1; exit >= 0; exit--)
                    {
                        pending.Push(new(default, dispatcher.Exits[exit].Body));
                    }
                    break;
            }
        }
    }

    // A group to enumerate, or a sequence whose groups to enumerate.
    private readonly record struct Pending(StructuredExceptionGroupId Group, StructuredSequence? Sequence);
}
