// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.SpanLengths;

internal interface ISpanStoreReader
{
    // The span whose reference the instruction at the index stores in a local; null when its length is not stored next to it.
    SpanStore? Read(IReadOnlyList<CilInstruction> code, int store);
}
