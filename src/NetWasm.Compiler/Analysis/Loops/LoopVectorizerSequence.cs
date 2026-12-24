// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// The pipeline's vectorizer: loops whose iterations all do the same, then loops with one condition. No loop is both, and
// neither takes the vector loops the other adds, whose bodies load no single elements.
internal sealed class LoopVectorizerSequence(IElementwiseLoopVectorizer elementwise, IConditionalLoopVectorizer conditional) :
    IElementwiseLoopVectorizer
{
    private readonly IElementwiseLoopVectorizer _elementwise = elementwise ?? throw new ArgumentNullException(nameof(elementwise));
    private readonly IConditionalLoopVectorizer _conditional = conditional ?? throw new ArgumentNullException(nameof(conditional));

    public CilMethodBody Rewrite(CilMethodBody body) => _conditional.Rewrite(_elementwise.Rewrite(body));
}
