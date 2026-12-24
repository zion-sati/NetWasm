// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IBranchOperandCounter
{
    // How many branch operands name each offset. Unlike BranchEntryCounter it does not count exception region boundaries.
    IReadOnlyDictionary<int, int> Count(ImmutableArray<CilInstruction> instructions);
}
