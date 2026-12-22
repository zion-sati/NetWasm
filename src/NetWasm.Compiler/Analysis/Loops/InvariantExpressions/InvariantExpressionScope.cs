// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantExpressions;

// What every run of one loop is read against: the body and its branch targets, the variables the loop writes or
// lends, the branches into each instruction, the edges of the protected regions and where each local is used.
internal sealed record InvariantExpressionScope(
    CilMethodBody Body,
    int[] Targets,
    HashSet<(bool Argument, int Index)> Written,
    Landings Landings,
    HashSet<int> Boundaries,
    LocalAccesses Accesses);
