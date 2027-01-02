// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IReturnTailReader
{
    // The return that code going on at the instruction with this index does at once; empty where it does anything else.
    ImmutableArray<CilInstruction> Read(ImmutableArray<CilInstruction> instructions, int index);
}
