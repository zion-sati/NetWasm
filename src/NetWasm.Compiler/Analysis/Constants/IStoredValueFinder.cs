// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IStoredValueFinder
{
    // The instruction whose value a field store takes, or null where the instructions before the store do not show it.
    // It holds only where no branch enters after that instruction, up to the store.
    int? Find(ImmutableArray<CilInstruction> instructions, int store);
}
