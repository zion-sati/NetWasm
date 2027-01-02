// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

// `do { p.X |= a[i]; } while (++i < n);` has X in a local from the first iteration on, but not when it starts: a store
// ahead of the loop may have changed it, so every iteration reads it. Read just before the loop as well, which changes
// nothing as the loop reads it first, it is in the local for all of them. Which loops keep the value is for the planner to
// say: each loop's read is tried ahead of it, and one that the loop still has to make goes away again.
internal sealed class LoopEntryReadAdder(ILoopEntryReadFinder finder, ILoopEntryReadWriter writer, IFieldLoadPlanner planner)
    : ILoopEntryReadAdder
{
    private readonly ILoopEntryReadFinder _finder = finder ?? throw new ArgumentNullException(nameof(finder));
    private readonly ILoopEntryReadWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    private readonly IFieldLoadPlanner _planner = planner ?? throw new ArgumentNullException(nameof(planner));

    public FieldLoadPlan Add(FieldLoadPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var reads = _finder.Find(plan.Body, [.. plan.Reads.Keys.Where(read => !plan.Reused.Contains(read))]);
        if (reads.Count == 0) return plan;
        var tried = _writer.Write(plan, reads);
        var added = _planner.Plan(tried.Body);
        var spared = reads.Where(pair => added.Reused.Contains(tried.Reads[pair.Key])).ToDictionary();
        return spared.Count == reads.Count ? added
            : spared.Count == 0 ? plan
            : _planner.Plan(_writer.Write(plan, spared).Body);
    }
}
