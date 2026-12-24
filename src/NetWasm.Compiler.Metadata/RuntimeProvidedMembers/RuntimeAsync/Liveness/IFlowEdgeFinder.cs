// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Liveness;

// Finds one kind of the ways control goes from an instruction to another, by position. The node after the last
// instruction is where the end of a finally or fault handler goes, on to every leave target: one shared node rather
// than an edge from each end to each target.
internal interface IFlowEdgeFinder
{
    IReadOnlyList<(int Source, int Target)> Find(CilMethodBody body, IReadOnlyDictionary<int, int> positions);
}
