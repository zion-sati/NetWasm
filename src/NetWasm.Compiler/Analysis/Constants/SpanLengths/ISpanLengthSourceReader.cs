// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.SpanLengths;

internal interface ISpanLengthSourceReader
{
    // The span of a known length the instruction at position pushes, or null for anything else. The instructions are one
    // block's, so no branch enters between two of them; target is the method the instruction calls, if it calls one.
    SpanLengthSource? Read(ImmutableArray<CilInstruction> block, int position, MethodInstanceModel? target);
}
