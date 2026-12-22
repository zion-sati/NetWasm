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
internal sealed class ExceptionGroupEnumerator(
    IExceptionGroupCodeReader groupCode,
    ISequenceRegionReader regions) : IExceptionGroupEnumerator
{
    private readonly IExceptionGroupCodeReader _groupCode = groupCode ?? throw new ArgumentNullException(nameof(groupCode));
    private readonly ISequenceRegionReader _regions = regions ?? throw new ArgumentNullException(nameof(regions));

    public IEnumerable<StructuredExceptionGroupId> Enumerate(StructuredMethod method)
    {
        var seen = new HashSet<StructuredExceptionGroupId>();
        var pending = new Stack<ExceptionGroupWork>();
        for (var index = method.TopLevelExceptionGroups.Length - 1; index >= 0; index--)
        {
            pending.Push(ExceptionGroupWork.OfGroup(method.TopLevelExceptionGroups[index]));
        }

        while (pending.TryPop(out var next))
        {
            if (next.Sequence is { } sequence)
            {
                PushInOrder(pending, _regions.Read(sequence));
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
            PushInOrder(pending, _groupCode.Read(group));
        }
    }

    // The work, pushed last first, so that it pops in the order given.
    private static void PushInOrder(Stack<ExceptionGroupWork> pending, IReadOnlyList<ExceptionGroupWork> work)
    {
        for (var index = work.Count - 1; index >= 0; index--)
        {
            pending.Push(work[index]);
        }
    }
}
