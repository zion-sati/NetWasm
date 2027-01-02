// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

internal sealed class InternalLoopFinder : IInternalLoopFinder
{
    public LoopRegion? Find(ExceptionGroupInputs inputs, ExceptionGroupSource group, int target)
    {
        var graph = inputs.State.Graph;
        var tryEntry = graph.GetBlockAtOffset(group.TryOffset).Index;
        var targetBlock = graph.GetBlockAtOffset(target).Index;
        // A continuation that stays inside the parent's protected code is
        // structured inside that parent, so it cannot use the labels of a loop
        // that encloses the parent: reaching them means leaving the parent.
        var enclosingParent = inputs.Tree.Placements.TryGetValue(group, out var placement) &&
            placement.Scope.Kind == ExceptionScopeKind.Protected &&
            IsInProtectedCode(graph, placement.Parent, targetBlock)
                ? placement.Parent
                : null;
        return inputs.State.LoopsByHeader.Values
            .Where(loop =>
                // The condition-exit extension executes after leaving the
                // loop. Only protected regions in the body can route their
                // continuations through this loop's break/continue labels.
                loop.BodyComponent.Contains(tryEntry) &&
                // A dispatcher that owns the header lays the loop's blocks out as its own cases
                // (DispatcherSequenceStepExecutor), so the loop has no labels: a goto out of two loops joins the
                // inner loop's ways out only after the outer one, and one dispatcher takes both.
                !inputs.State.DispatchersByNode.ContainsKey(loop.Header) &&
                !IsInProtectedCode(graph, group, loop.Header) &&
                (loop.Component.Contains(targetBlock) ||
                    loop.Exit == targetBlock) &&
                (enclosingParent is null ||
                    IsInProtectedCode(graph, enclosingParent, loop.Header)))
            .OrderBy(loop => loop.Component.Count)
            .FirstOrDefault();
    }

    // A loop whose header is in the group's protected code lies inside it, as a while (true) loop that is the first
    // statement of a using block does: it breaks out of itself, not out of the group, so the group's continuations
    // cannot use its labels, even where the loop's exit is a continuation's target. Its layout may hold the try's entry
    // all the same: a way out that goes on around an enclosing loop comes back to it. A branch from outside to the
    // try's first instruction, and a catch's leave into its own try, go to an entry point the try reentry lowerer
    // puts just before the try, so a loop around a try has its header before it (Roslyn's starts at a nop there).
    private static bool IsInProtectedCode(ControlFlowGraph graph, ExceptionGroupSource group, int block)
    {
        var offset = graph.GetBlock(block).StartOffset;
        return offset >= group.TryOffset && offset < group.TryEnd;
    }
}
