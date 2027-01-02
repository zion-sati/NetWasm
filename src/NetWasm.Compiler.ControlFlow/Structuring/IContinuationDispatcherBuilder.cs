// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;
using System.Collections.Generic;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal interface IContinuationDispatcherBuilder
{
    // A dispatcher over the blocks the targets reach before end and before they meet, structured by the builder laying
    // out the group that needs it. Heap-recursive on the state's stack (ControlFlowStructuringState.Calls): returns the
    // ContinuationDispatch.
    IEnumerable<HeapCall<object?>> Structure(
        IStructuredControlFlowBuilder structuredControlFlow,
        ControlFlowStructuringState state,
        PendingContinuationDispatcher pending);
}

// A dispatcher built outside the builder runs to completion on the state's heap stack.
internal static class ContinuationDispatcherBuilderExtensions
{
    public static ContinuationDispatch Build(
        this IContinuationDispatcherBuilder builder,
        IStructuredControlFlowBuilder structuredControlFlow,
        ControlFlowStructuringState state,
        PendingContinuationDispatcher pending)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(state);
        return (ContinuationDispatch)state.Calls.Run(builder.Structure(structuredControlFlow, state, pending))!;
    }
}
