// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Lays a method out by labels where the layout in place has no form for it. Where labels have none either, what the
// layout in place got wrong is the reason.
internal sealed class LabeledLayoutFallbackBuilder(
    IValidatedStructuredMethodBuilder inPlace,
    IValidatedStructuredMethodBuilder labeled) : IValidatedStructuredMethodBuilder
{
    private readonly IValidatedStructuredMethodBuilder _inPlace = inPlace ?? throw new ArgumentNullException(nameof(inPlace));
    private readonly IValidatedStructuredMethodBuilder _labeled = labeled ?? throw new ArgumentNullException(nameof(labeled));

    public StructuredMethod Build(ValidatedControlFlowGraph validated)
    {
        ArgumentNullException.ThrowIfNull(validated);
        try
        {
            return _inPlace.Build(validated);
        }
        catch (StructuredMethodValidationException)
        {
            try
            {
                return _labeled.Build(validated);
            }
            catch (StructuredMethodValidationException)
            {
            }

            throw;
        }
    }
}
