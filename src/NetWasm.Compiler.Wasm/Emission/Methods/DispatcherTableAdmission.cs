// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// Whether a dispatcher is worth a branch table: its targets are non-negative and dense enough for a table indexed by target,
// and it has either many cases, or a few in an acyclic dispatcher whose transitions mostly branch directly.
internal sealed class DispatcherTableAdmission : IDispatcherTableAdmission
{
    private const int MinimumCaseCount = 32;
    private const int MinimumAcyclicCaseCount = 8;

    public bool Admits(StructuredDispatcher dispatcher, ImmutableArray<DispatcherCandidate> candidates, bool isAcyclic)
    {
        ArgumentNullException.ThrowIfNull(dispatcher);
        if (candidates.Any(candidate => candidate.Target < 0))
        {
            return false;
        }

        var maximumTarget = candidates.Max(candidate => candidate.Target);
        if ((long)maximumTarget + 1 > (long)candidates.Length * 4)
        {
            return false;
        }

        var blockTargets = dispatcher.Blocks
            .Select(block => block.Occurrence.Block)
            .ToHashSet();
        var emptyExitTargets = dispatcher.Exits
            .Where(exit => exit.Body.Regions.IsEmpty)
            .Select(exit => exit.Target)
            .ToHashSet();
        var directableTransitionCount = isAcyclic
            ? dispatcher.Blocks.Sum(block =>
                CountDirectable(block.WhenTrue) + CountDirectable(block.WhenFalse))
            : 0;
        return candidates.Length >= MinimumCaseCount ||
            (candidates.Length >= MinimumAcyclicCaseCount &&
             isAcyclic &&
             directableTransitionCount >= (candidates.Length + 1) / 2);

        int CountDirectable(StructuredBlockId? target) =>
            target is { } successor &&
            (blockTargets.Contains(successor) || emptyExitTargets.Contains(successor))
                ? 1
                : 0;
    }
}
