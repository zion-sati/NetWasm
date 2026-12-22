// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

internal sealed class TerminalFramePlanAssembler : ITerminalFramePlanAssembler
{
    public TerminalBranchValueFramePlan Assemble(StructuredIf branch, TerminalBranchPaths paths, FramedSide side,
        ImmutableHashSet<int> scalars)
    {
        var unframedPrefix = paths.Prefix.IsEmpty ? null : new StructuredSequence(paths.Prefix);
        if (paths.LeavesBeforeTail)
        {
            return new(branch.Condition, branch.WhenTrue, branch.WhenFalse, side.First, scalars)
            {
                DefersRootFrame = true,
                UnframedPrefix = unframedPrefix,
                UnframedTail = new(paths.Tail),
            };
        }
        if (paths.Early)
        {
            return new(branch.Condition,
                paths.SecondLeaves ? new([.. branch.WhenTrue.Regions, .. paths.Tail]) : branch.WhenTrue,
                paths.FirstLeaves ? new([.. branch.WhenFalse.Regions, .. paths.Tail]) : branch.WhenFalse,
                side.First,
                scalars)
            {
                DefersRootFrame = side.DefersRootFrame,
                UnframedPrefix = unframedPrefix,
            };
        }
        // One copy retains ownership; the other is explicitly an executing
        // replica, preserving the original block-accounting contract.
        var replicaTail = paths.Tail.Cast<StructuredCode>().Select(code => (StructuredRegion)(code with
        {
            Occurrence = code.Occurrence with { Role = StructuredBlockRole.ExecutingReplica },
        }));
        return new(branch.Condition,
            new([.. branch.WhenTrue.Regions, .. paths.Tail]),
            new([.. branch.WhenFalse.Regions, .. replicaTail]),
            side.First,
            scalars)
        {
            DefersRootFrame = side.DefersRootFrame,
            UnframedPrefix = unframedPrefix,
        };
    }
}
