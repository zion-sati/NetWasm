// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Draft = NetWasm.Compiler.ControlFlow.Draft;
using System;
using Final = NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal sealed class ValidatedStructuredMethodBuilder(
    IStructuredMethodLayoutBuilder layouts,
    Draft.IExceptionRegionOwnershipProjectorDraft exceptionRegionOwnership,
    Draft.IStructuredControlFlowOwnershipResolverDraft ownership,
    Draft.IStructuredControlFlowValidatorDraft validator,
    Final.IStructuredMethodCompleter completer) : IValidatedStructuredMethodBuilder
{
    private readonly IStructuredMethodLayoutBuilder _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly Draft.IExceptionRegionOwnershipProjectorDraft _exceptionRegionOwnership =
        exceptionRegionOwnership ?? throw new ArgumentNullException(nameof(exceptionRegionOwnership));
    private readonly Draft.IStructuredControlFlowOwnershipResolverDraft _ownership =
        ownership ?? throw new ArgumentNullException(nameof(ownership));
    private readonly Draft.IStructuredControlFlowValidatorDraft _validator =
        validator ?? throw new ArgumentNullException(nameof(validator));
    private readonly Final.IStructuredMethodCompleter _completer =
        completer ?? throw new ArgumentNullException(nameof(completer));

    public Final.StructuredMethod Build(ValidatedControlFlowGraph validated)
    {
        ArgumentNullException.ThrowIfNull(validated);
        var layout = _layouts.Build(validated);
        var draft = _ownership.Resolve(_exceptionRegionOwnership.Project(new Draft.StructuredMethodDraft(
            validated,
            layout.Body,
            layout.Groups,
            [])));
        _validator.Validate(draft);
        return _completer.Complete(draft);
    }
}
