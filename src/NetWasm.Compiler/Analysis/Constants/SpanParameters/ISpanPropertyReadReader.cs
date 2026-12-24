// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.SpanParameters;

internal interface ISpanPropertyReadReader
{
    // The character span property (get_Length or get_IsEmpty) the call after the ldarga at position reads, or null.
    string? Read(ImmutableArray<CilInstruction> instructions, int position);
}
