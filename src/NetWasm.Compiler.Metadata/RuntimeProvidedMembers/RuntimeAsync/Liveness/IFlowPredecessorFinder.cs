// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Liveness;

// Finds the positions control may come from, for each instruction and for the node after the last (IFlowEdgeFinder).
internal interface IFlowPredecessorFinder
{
    IReadOnlyList<IReadOnlyList<int>> Find(CilMethodBody body, IReadOnlyDictionary<int, int> positions);
}
