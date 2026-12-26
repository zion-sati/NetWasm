// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants.SpanParameters;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.SpanLengths;

// ReadOnlySpan<T>.Empty and Span<T>.Empty, where the property is not inlined.
internal sealed class EmptySpanPropertyReader : ISpanLengthSourceReader
{
    public SpanLengthSource? Read(ImmutableArray<CilInstruction> block, int position, MethodInstanceModel? target) =>
        block[position].Operation == CilOperation.Call && target is { Definition.Name: "get_Empty" } &&
        SpanTypes.IsSpan(target.DeclaringType)
            ? new SpanLengthSource(0, 0)
            : null;
}
