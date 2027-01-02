// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal interface IGuardStatementWriter
{
    // The body up to its last condition, with everything the iteration does ahead of each.
    GuardStatements Write(CilInstruction[] body, IReadOnlyList<LoopGuard> guards);
}
