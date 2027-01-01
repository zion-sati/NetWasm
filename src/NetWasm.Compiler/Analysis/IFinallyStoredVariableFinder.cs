// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IFinallyStoredVariableFinder
{
    // The locals and arguments a finally handler stores. A leave's edge goes straight to its target, past the finally handlers it
    // runs, so what they store reaches blocks the leave's block dominates unseen: nothing known of such a variable outlasts its block.
    IReadOnlySet<(bool IsArgument, int Index)> Find(CilMethodBody body);
}
