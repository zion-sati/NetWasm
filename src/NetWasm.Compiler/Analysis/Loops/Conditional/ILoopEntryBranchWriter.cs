// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal interface ILoopEntryBranchWriter
{
    // The body with a branch in front of each loop that the code before it runs into.
    EnteredLoops Write(CilMethodBody body);
}

// A body and the indices of the branches written into it.
internal sealed record EnteredLoops(CilMethodBody Body, IReadOnlySet<int> Written);
