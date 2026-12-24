// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

internal interface IByRefLoopExitFinder
{
    // Where control goes on leaving the loop: past its back edge, and the targets of its branches out.
    List<int> Find(ImmutableArray<CilInstruction> instructions, Dictionary<int, int> indices, int head, int back);
}
