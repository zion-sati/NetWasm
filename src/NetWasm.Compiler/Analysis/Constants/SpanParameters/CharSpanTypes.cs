// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Constants.SpanParameters;

// The canonical names of the character spans.
internal static class CharSpanTypes
{
    internal const string ReadOnlyCharSpan = "[NetWasm.CoreLib]System.ReadOnlySpan`1<primitive:char>";
    internal const string CharSpan = "[NetWasm.CoreLib]System.Span`1<primitive:char>";
}
