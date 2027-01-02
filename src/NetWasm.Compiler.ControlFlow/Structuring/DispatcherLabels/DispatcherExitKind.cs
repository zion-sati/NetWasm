// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;

internal enum DispatcherExitKind
{
    // Its code only goes on to what follows the dispatcher, or ends the method's.
    Leaves,

    // Its code, a loop of the dispatcher's kept out of its table, goes back into it.
    GoesBack,

    // Only a dispatcher can have it.
    NeedsDispatcher,
}
