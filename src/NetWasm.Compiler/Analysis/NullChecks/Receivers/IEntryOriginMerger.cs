// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.NullChecks.Receivers;

internal interface IEntryOriginMerger
{
    // What a block starts with on its stack, from what its predecessors left.
    List<ReceiverOrigin> Merge(ValidatedControlFlowGraph controlFlow, BasicBlock block, IReadOnlyDictionary<int, List<ReceiverOrigin>> exits);
}
