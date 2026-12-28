// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal interface IGuardComparisonReader
{
    // What holds, all of it, in the iterations a guard lets through, whose instructions start at `start`.
    IReadOnlyList<GuardComparison> Read(CilInstruction[] body, int start, LoopGuard guard);
}
