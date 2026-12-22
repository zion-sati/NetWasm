// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

internal sealed class FramedSideSelector(IUnframedRootDecider unframedRoots) : IFramedSideSelector
{
    private readonly IUnframedRootDecider _unframedRoots = unframedRoots ?? throw new ArgumentNullException(nameof(unframedRoots));

    public FramedSide? Select(TerminalFrameFacts facts, TerminalBranchPaths paths)
    {
        var (firstArm, secondArm, common, required) = (paths.FirstArm, paths.SecondArm, paths.Common, facts.Required);
        var rootedBlocks = facts.Rooted.Blocks;
        // The root frame moves only where every root-holding safepoint is on the framed side.
        var deferRoots = facts.Roots.SlotCount != 0 && !rootedBlocks.Overlaps(common) &&
            ((rootedBlocks.IsSubsetOf(firstArm) && !rootedBlocks.Overlaps(secondArm) && !required.Overlaps(secondArm)) ||
             (rootedBlocks.IsSubsetOf(secondArm) && !rootedBlocks.Overlaps(firstArm) && !required.Overlaps(firstArm)));
        // A frame left before the tail can hold only roots: nothing copies a value frame's
        // contents back into the locals the tail would read.
        if (paths.LeavesBeforeTail && (!deferRoots || facts.Layout.Size != 0))
        {
            return null;
        }
        var framed = new HashSet<StructuredBlockId>(required);
        if (deferRoots)
        {
            framed.UnionWith(rootedBlocks);
        }
        if (framed.Count == 0 || framed.Overlaps(common) || (facts.Layout.Size == 0 && !deferRoots))
        {
            return null;
        }
        var frameFirst = framed.IsSubsetOf(firstArm) && !framed.Overlaps(secondArm);
        var frameSecond = framed.IsSubsetOf(secondArm) && !framed.Overlaps(firstArm);
        if (!frameFirst && !frameSecond)
        {
            return null;
        }

        var unframed = (frameFirst ? secondArm : firstArm).Concat(common).ToHashSet();
        return deferRoots || _unframedRoots.Decide(facts, unframed) ? new(frameFirst, deferRoots) : null;
    }
}
