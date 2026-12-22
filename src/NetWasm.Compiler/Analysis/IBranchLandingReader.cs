// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IBranchLandingReader
{
    // The branches that land on each instruction, given the index of every instruction by its offset.
    BranchLandings Read(ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, int> indices);
}
