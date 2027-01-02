// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// The state decides the form: loops as loops with the code after each protected block after it, or a dispatcher per scope.
internal sealed class StructuredMethodLayoutBuilder(
    IControlFlowStructuringStateBuilder stateBuilder,
    IExceptionGroupStructurer exceptionGroups,
    IStructuredControlFlowBuilder structuredControlFlow,
    IPlacedExceptionGroupSelector placedExceptionGroups,
    IReducibleControlFlowStructurer? reducibleControlFlow = null,
    IDispatcherLabeler? dispatcherLabels = null) : IStructuredMethodLayoutBuilder
{
    private readonly IControlFlowStructuringStateBuilder _stateBuilder =
        stateBuilder ?? throw new ArgumentNullException(nameof(stateBuilder));
    private readonly IExceptionGroupStructurer _exceptionGroups =
        exceptionGroups ?? throw new ArgumentNullException(nameof(exceptionGroups));
    private readonly IStructuredControlFlowBuilder _structuredControlFlow =
        structuredControlFlow ?? throw new ArgumentNullException(nameof(structuredControlFlow));
    private readonly IPlacedExceptionGroupSelector _placedExceptionGroups =
        placedExceptionGroups ?? throw new ArgumentNullException(nameof(placedExceptionGroups));

    public StructuredMethodLayout Build(ValidatedControlFlowGraph validated)
    {
        ArgumentNullException.ThrowIfNull(validated);

        var state = _stateBuilder.Build(validated);
        var exceptionGroups = _exceptionGroups.Structure(
            state,
            validated.Graph.MethodBody.ExceptionRegions);
        state.ExceptionGroupsByEntry = exceptionGroups.ToDictionary(
            group => state.Graph.GetBlockAtOffset(group.TryOffset).Index);
        var body = _structuredControlFlow.Build(
            state,
            validated.Graph.Entry.Index,
            stop: null,
            allowed: validated.Graph.ReachableBlocks,
            new HashSet<int>());
        // A dispatcher routes every transition through a program counter;
        // reducible control flow needs none.
        if (reducibleControlFlow is not null &&
            StructuredDispatcherDrafts.Contains(body) &&
            reducibleControlFlow.Structure(validated) is { } labeled)
        {
            body = labeled;
        }
        else if (dispatcherLabels is not null)
        {
            body = dispatcherLabels.Label(validated, body);
        }

        return new(body, _placedExceptionGroups.Select(state, validated, exceptionGroups, body));
    }
}
