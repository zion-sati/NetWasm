// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal interface ILoopCrossedPartFinder
{
    // The groups in whose protected code a loop is laid out with code from before and after a nested group's try.
    IReadOnlySet<ExceptionGroupSource> Find(ControlFlowStructuringState state, IReadOnlyList<NestedFlowGroup> groups);
}
