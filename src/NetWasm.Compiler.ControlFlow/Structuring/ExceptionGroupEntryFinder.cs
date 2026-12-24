// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// The protected block a sequence lays out at a block, if one starts there. A scope laid out as one dispatcher enters the
// dispatcher first, and its protected blocks start inside that.
internal sealed class ExceptionGroupEntryFinder : IExceptionGroupEntryFinder
{
    public StructuredExceptionGroupDraft? Find(ControlFlowStructuringState state, int block)
    {
        ArgumentNullException.ThrowIfNull(state);
        var entersDispatcher = state.DispatchesScopes && state.ActiveDispatchers.Count == 0;
        return entersDispatcher ? null : state.ExceptionGroupsByEntry.GetValueOrDefault(block);
    }
}
