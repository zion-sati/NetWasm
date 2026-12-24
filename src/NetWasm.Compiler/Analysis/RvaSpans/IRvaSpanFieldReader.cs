// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RvaSpans;

internal interface IRvaSpanFieldReader
{
    // The name of the span's field the instruction loads (_reference or _length), or null if it loads anything else.
    string? Read(CilInstruction instruction, CilOperand.ReadOnlySpanData view);
}
