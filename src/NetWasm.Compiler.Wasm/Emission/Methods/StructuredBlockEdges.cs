// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// The instruction offsets of a structured method's blocks, which a safepoint may sit at, and the edges into its blocks.
internal static class StructuredBlockEdges
{
    // A block's instruction offsets, its exit's (a throw, a branch, a leave, a condition) among them: a block copied
    // where a tail is duplicated shares its offsets with the original.
    public static IEnumerable<int> Offsets(StructuredBlockDefinition block) =>
        block.Instructions.Select(static instruction => instruction.Offset).Concat(block.Exit.GetOffset() is { } exit ? [exit] : []);

    // Each block's predecessors along its normal successors, a leave's target among them.
    public static Dictionary<StructuredBlockId, List<StructuredBlockId>> Predecessors(StructuredMethod method)
    {
        var predecessors = method.Blocks.Keys.ToDictionary(static id => id, static _ => new List<StructuredBlockId>());
        foreach (var (id, block) in method.Blocks)
        {
            foreach (var next in block.Exit.GetSuccessors())
            {
                predecessors[next].Add(id);
            }
        }
        return predecessors;
    }

    // Each exception group's handler entries.
    public static Dictionary<StructuredExceptionGroupId, List<StructuredBlockId>> HandlerEntries(StructuredMethod method) =>
        method.ExceptionGroups.ToDictionary(
            static pair => pair.Key,
            static pair => pair.Value.Clauses.Select(static clause => clause.HandlerBlock).ToList());
}
