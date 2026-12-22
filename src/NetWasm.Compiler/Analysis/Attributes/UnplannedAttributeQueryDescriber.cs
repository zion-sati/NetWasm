// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Attributes;

// Builder: the words of an NW1019 report. The reference as a person reads it (the call, its target and filter where the
// compile knows them), why the compile did not answer it, and what would let it.
internal sealed class UnplannedAttributeQueryDescriber(
    ISymbolFormatter symbols,
    IAttributeQueryPhraser queries,
    IAttributeQueryFallbackExplainer explanations) : IUnplannedAttributeQueryDescriber
{
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private readonly IAttributeQueryPhraser _queries = queries ?? throw new ArgumentNullException(nameof(queries));
    private readonly IAttributeQueryFallbackExplainer _explanations =
        explanations ?? throw new ArgumentNullException(nameof(explanations));

    public UnplannedAttributeQuery Describe(ManagedMethodBody holder, AttributeQueryReference reference,
        AttributeQueryFallback fallback)
    {
        ArgumentNullException.ThrowIfNull(holder);
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(fallback);
        var explanation = _explanations.Explain(fallback);
        return new(_symbols.Format(holder.Method.Definition), reference.Instruction.SourceOffset,
            _queries.Phrase(reference), explanation.Reason, explanation.Outcome, explanation.Remedy);
    }
}
