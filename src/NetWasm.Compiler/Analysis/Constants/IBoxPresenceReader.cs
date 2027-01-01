// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IBoxPresenceReader
{
    // Whether the box at the index of a block's operations, without its Nops, gives an object; null for a box of a
    // reference or an open type, which only the value itself tells.
    BoxPresence? Read(ImmutableArray<CilInstruction> operations, int box);
}
