// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Lays a method out by labels where the layout in place repeats its protected blocks: each way on from one then holds the
// later ones again, and the code of a row of them, with the time every later step takes, would double with each. The
// layout in place is kept where labels have no form.
internal sealed class RepeatedLayoutReplacer(
    IStructuredMethodLayoutBuilder inPlace,
    IStructuredMethodLayoutBuilder labeled,
    IRepeatedProtectedBlockClassifier repeated) : IStructuredMethodLayoutBuilder
{
    private readonly IStructuredMethodLayoutBuilder _inPlace = inPlace ?? throw new ArgumentNullException(nameof(inPlace));
    private readonly IStructuredMethodLayoutBuilder _labeled = labeled ?? throw new ArgumentNullException(nameof(labeled));
    private readonly IRepeatedProtectedBlockClassifier _repeated = repeated ?? throw new ArgumentNullException(nameof(repeated));

    public StructuredMethodLayout Build(ValidatedControlFlowGraph validated)
    {
        ArgumentNullException.ThrowIfNull(validated);
        var layout = _inPlace.Build(validated);
        if (!_repeated.Classify(layout)) return layout;
        try
        {
            return _labeled.Build(validated);
        }
        catch (StructuredMethodValidationException)
        {
            return layout;
        }
    }
}
