// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.RvaSpans;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IRvaSpanLocalEliminator
{
    CilMethodBody Rewrite(CilMethodBody body);
}

// A ReadOnlySpan<T> local assigned once from RVA data, before every read of it,
// holds an address and a length known when compiling. Its reference field is a
// byref, so the local would live in the value frame; reading its fields as those
// constants instead leaves it unused. Runs after inlining, which turns the span's
// indexer and length into field reads of the local.
internal sealed class RvaSpanLocalEliminator(
    IControlTargetFinder entries,
    IRvaSpanDefinitionFinder definitions,
    IRvaSpanUseFinder uses,
    IRvaSpanDominanceProver dominance,
    IRvaSpanRewriter rewriter,
    bool enabled) : IRvaSpanLocalEliminator
{
    private readonly IControlTargetFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IRvaSpanDefinitionFinder _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
    private readonly IRvaSpanUseFinder _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IRvaSpanDominanceProver _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));
    private readonly IRvaSpanRewriter _rewriter = rewriter ?? throw new ArgumentNullException(nameof(rewriter));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled) return body;
        var entryOffsets = _entries.Find(body);
        var definitionsByLocal = _definitions.Find(body, entryOffsets);
        if (definitionsByLocal.Count == 0) return body;
        var candidates = _uses.Find(body, entryOffsets, definitionsByLocal);
        if (candidates.Definitions.Count == 0) return body;
        return _rewriter.Rewrite(body, _dominance.Prove(body, candidates));
    }
}
