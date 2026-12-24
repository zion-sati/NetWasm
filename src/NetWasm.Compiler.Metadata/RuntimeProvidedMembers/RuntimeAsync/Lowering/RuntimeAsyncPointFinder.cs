// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncPointFinder : IRuntimeAsyncPointFinder
{
    // Each branch back to an earlier instruction makes a loop from its target to the branch (the decoder has lowered every
    // switch into branches), and each protected block that holds an await makes one from its start; points that start at
    // one offset merge.
    public ImmutableArray<RuntimeAsyncPoint> Find(CilMethodBody body, ImmutableArray<RuntimeAsyncSite> sites)
    {
        var latches = new Dictionary<int, int>();
        foreach (var instruction in body.Instructions)
        {
            if (instruction.Operand is CilOperand.BranchTarget { Offset: var target } && target <= instruction.Offset)
                latches[target] = Math.Max(latches.GetValueOrDefault(target, instruction.Offset), instruction.Offset);
        }
        var protectedStarts = new HashSet<int>();
        foreach (var region in body.ExceptionRegions)
        {
            var last = region.TryOffset + region.TryLength - 1;
            latches[region.TryOffset] = Math.Max(latches.GetValueOrDefault(region.TryOffset, last), last);
            protectedStarts.Add(region.TryOffset);
        }
        var offsets = RuntimeAsyncSiteOffsets.Of(sites);
        var heads = new Lazy<CilLoopHeads>(() => new CilLoopHeads(body));
        var points = latches
            .Where(pair => RuntimeAsyncSiteOffsets.Any(offsets, pair.Key, pair.Value + 1))
            .Select(pair => protectedStarts.Contains(pair.Key)
                ? new RuntimeAsyncPoint(pair.Key, pair.Value, true, pair.Key)
                : new RuntimeAsyncPoint(pair.Key, pair.Value, false, heads.Value.HeadOf(pair.Key, pair.Value)))
            .ToArray();
        // Loops entered at one place (one inside the other, both entered by a branch to it) keep their starts, where the
        // dispatch passes through one at a time.
        return points.Select(point => point.Head).Distinct().Count() == points.Length
            ? [.. points]
            : [.. points.Select(point => point with { Head = point.Start })];
    }
}
