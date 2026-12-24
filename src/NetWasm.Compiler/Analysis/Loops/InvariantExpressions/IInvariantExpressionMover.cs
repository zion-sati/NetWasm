// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantExpressions;

internal interface IInvariantExpressionMover
{
    // Appends a copy of the run from first to last to prefix, keeping its value in local, and replaces the run with a
    // load of that local.
    void Move(
        List<CilInstruction> prefix,
        List<CilInstruction>[] replacements,
        ImmutableArray<CilInstruction> instructions,
        int[] targets,
        int first,
        int last,
        int local);
}
