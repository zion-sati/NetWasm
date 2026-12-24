// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

internal sealed class TerminalBranchPathReader(IStructuredRegionBlockCollector collector, IRegionLeaveDecider leaves,
    IStraightTailDecider tails) : ITerminalBranchPathReader
{
    private readonly IStructuredRegionBlockCollector _collector = collector ?? throw new ArgumentNullException(nameof(collector));
    private readonly IRegionLeaveDecider _leaves = leaves ?? throw new ArgumentNullException(nameof(leaves));
    private readonly IStraightTailDecider _tails = tails ?? throw new ArgumentNullException(nameof(tails));

    public TerminalBranchPaths? Read(TerminalFrameFacts facts, StructuredIf branch, int at)
    {
        var method = facts.Method;
        var regions = method.Body.Regions;
        var firstArm = new HashSet<StructuredBlockId>();
        var secondArm = new HashSet<StructuredBlockId>();
        _collector.Collect(branch.WhenTrue, firstArm);
        _collector.Collect(branch.WhenFalse, secondArm);
        var tail = regions.Skip(at + 1).ToImmutableArray();
        var tailBlocks = facts.RegionBlocks.Skip(at + 1).SelectMany(blocks => blocks).ToHashSet();
        var prefix = regions.Take(at).ToImmutableArray();
        var prefixBlocks = facts.RegionBlocks.Take(at).SelectMany(blocks => blocks).ToHashSet();

        // An arm that always leaves the method never reaches the tail, so the tail belongs to the
        // other arm and is not copied; otherwise each arm carries a copy of a tail that ends the
        // method in straight-line code, or the framed arm leaves its frame before the tail.
        var firstLeaves = _leaves.Decide(method, branch.WhenTrue);
        var secondLeaves = _leaves.Decide(method, branch.WhenFalse);
        var early = firstLeaves != secondLeaves;
        if (!early && firstLeaves)
        {
            return null;
        }
        var leavesBeforeTail = !early && !(facts.CopyTails && _tails.Decide(method, tail));
        if (early)
        {
            (secondLeaves ? firstArm : secondArm).UnionWith(tailBlocks);
        }
        // What runs on both paths: the regions before the if, its condition and, unless an arm leaves, the
        // tail after it.
        var common = (early ? [branch.Condition.Block] : tailBlocks.Append(branch.Condition.Block))
            .Concat(prefixBlocks).ToHashSet();
        return new(firstArm, secondArm, common, prefix, tail, firstLeaves, secondLeaves, leavesBeforeTail);
    }
}
