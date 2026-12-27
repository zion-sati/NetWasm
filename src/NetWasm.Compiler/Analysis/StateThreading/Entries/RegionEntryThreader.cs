// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

// A protected block entered with the state known on each way in, as that of an iterator that loops over another sequence
// is, is taken apart where it is entered, so that each path leads to its part and the state is not tested again. A split
// that lets the threader decide nothing is dropped.
internal sealed class RegionEntryThreader(
    IControlFlowGraphBuilder graphs, IRegionEntrySplitPlanner splits, IRegionSplitWriter writer, IMethodRewriteRule threader) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IRegionEntrySplitPlanner _splits = splits ?? throw new ArgumentNullException(nameof(splits));
    private readonly IRegionSplitWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    private readonly IMethodRewriteRule _threader = threader ?? throw new ArgumentNullException(nameof(threader));

    // Trying one takes a walk over the whole method, as threading a machine does (LocalStateThreader), so the number tried
    // keeps the work in proportion to the method's size.
    private const int MaximumSplits = 8;

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // The proofs name instructions by their offsets.
        if (body.ArrayBoundsProof is not null || body.IntegerCheckProof is not null) return body;
        var current = _threader.Rewrite(body);
        var tried = 0;
        while (Next(current, ref tried) is { } next) current = next;
        return current;
    }

    private CilMethodBody? Next(CilMethodBody body, ref int tried)
    {
        if (!body.ExceptionRegions.Any(static region => region.Kind == CilExceptionRegionKind.Fault)) return null;
        foreach (var split in _splits.Plan(_graphs.Build(body)))
        {
            if (tried++ == MaximumSplits) return null;
            var apart = _writer.Write(split);
            var threaded = _threader.Rewrite(apart);
            if (!ReferenceEquals(threaded, apart)) return threaded;
        }
        return null;
    }
}
