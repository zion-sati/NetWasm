// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IArrayIndexGuardReader
{
    // The bound the block's last instruction gives along one of its edges, and that edge's block; null if it gives none.
    ArrayIndexGuard? Read(ValidatedControlFlowGraph controlFlow, BasicBlock block, IReadOnlySet<Slot> exposed);
}
