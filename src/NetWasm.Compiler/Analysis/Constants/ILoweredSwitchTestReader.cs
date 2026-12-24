// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface ILoweredSwitchTestReader
{
    // The test that starts at the index, or null where none does: the first right after the switched-on value, which no
    // branch enters, or a later one, which only the test before it enters (its bne.un). entries has how many branches
    // enter each offset (IBranchOperandCounter).
    LoweredSwitchTest? Read(ImmutableArray<CilInstruction> instructions, int at, IReadOnlyDictionary<int, int> entries, bool first);
}
