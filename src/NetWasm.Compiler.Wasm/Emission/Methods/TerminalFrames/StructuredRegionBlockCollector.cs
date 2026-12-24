// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

internal sealed class StructuredRegionBlockCollector : IStructuredRegionBlockCollector
{
    // The blocks an arm or the tail runs, or false for a region the plan does not take. A branch to a label goes
    // only to one the same arm opened (a flattened else-if chain's, or a switch table's): a framed arm releases its
    // frame where it ends, and a branch to a label outside it would leave without doing so.
    public bool Collect(StructuredRegion region, HashSet<StructuredBlockId> blocks) =>
        Walk(region, blocks, []);

    // A region's blocks and labels are recorded before its children's, in reading order; the first region the plan does
    // not take ends the walk. The regions whose children are still being walked wait in a heap stack.
    private static bool Walk(StructuredRegion region, HashSet<StructuredBlockId> blocks,
        HashSet<StructuredBlockId> labels)
    {
        var walking = new Stack<IEnumerator<StructuredRegion>>();
        if (!Enter(region, blocks, labels, walking))
        {
            return false;
        }

        while (walking.TryPeek(out var children))
        {
            if (!children.MoveNext())
            {
                walking.Pop().Dispose();
            }
            else if (!Enter(children.Current, blocks, labels, walking))
            {
                return false;
            }
        }

        return true;
    }

    // Records the region's own blocks and labels, and queues its children; false for a region the plan does not take.
    private static bool Enter(StructuredRegion region, HashSet<StructuredBlockId> blocks,
        HashSet<StructuredBlockId> labels, Stack<IEnumerator<StructuredRegion>> walking)
    {
        IEnumerable<StructuredRegion> children;
        switch (region)
        {
            case StructuredCode code:
                blocks.Add(code.Occurrence.Block);
                return true;
            case StructuredSequence sequence:
                children = sequence.Regions;
                break;
            case StructuredIf branch:
                blocks.Add(branch.Condition.Block);
                children = [branch.WhenTrue, branch.WhenFalse];
                break;
            case StructuredLoop loop:
                if (loop.Condition is { } condition)
                {
                    blocks.Add(condition.Block);
                }
                children = [loop.Body, loop.ContinueBody, loop.ExitBody];
                break;
            case StructuredPostTestLoop loop:
                blocks.Add(loop.Condition.Block);
                children = [loop.Body, loop.ContinueBody, loop.ExitBody];
                break;
            case StructuredDispatcher dispatcher:
                blocks.UnionWith(dispatcher.Blocks.Select(block => block.Occurrence.Block));
                children = dispatcher.Exits.Select(exit => exit.Body);
                break;
            case StructuredLabeledBlock labeled:
                labels.Add(labeled.Next);
                children = [labeled.Body];
                break;
            case StructuredLabeledLoop loop:
                labels.Add(loop.Header);
                children = [loop.Body];
                break;
            case StructuredLabelBranch branch:
                return labels.Contains(branch.Target);
            case StructuredSwitch table:
                blocks.Add(table.Head.Block);
                blocks.UnionWith(table.Chain.Select(block => block.Block));
                return table.Cases.All(labels.Contains) && labels.Contains(table.Default);
            case StructuredLoopBreak or StructuredLoopContinue or StructuredDispatcherContinue:
                return true;
            default:
                return false;
        }
        walking.Push(children.GetEnumerator());
        return true;
    }
}
