// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.StructParameters;

internal interface IDefaultStructReader
{
    // Whether the instruction at position pushes a struct's default value. The instructions are one block's, so no
    // branch enters between two of them, and locals holds the constants its locals hold there.
    bool Pushes(ImmutableArray<CilInstruction> block, int position, IReadOnlyDictionary<int, ScalarConstant> locals);
}
