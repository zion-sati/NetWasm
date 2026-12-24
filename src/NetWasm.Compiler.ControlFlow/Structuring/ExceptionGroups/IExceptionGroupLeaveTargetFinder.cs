// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// Each group's normal leave targets, in order.
internal interface IExceptionGroupLeaveTargetFinder
{
    IReadOnlyDictionary<ExceptionGroupSource, int[]> Find(ControlFlowStructuringState state, ExceptionGroupTree tree);
}
