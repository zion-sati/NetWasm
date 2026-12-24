// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.SpanLengths;

// A view of constant data: what a collection expression whose elements are all constants becomes. The view is pushed as
// it is, so its length is the one it was made with.
internal sealed class ConstantDataSpanReader : ISpanLengthSourceReader
{
    public SpanLengthSource? Read(ImmutableArray<CilInstruction> block, int position, MethodInstanceModel? target) =>
        block[position] is { Operation: CilOperation.CreateReadOnlySpanFromRva, Operand: CilOperand.ReadOnlySpanData data }
            ? new SpanLengthSource(0, data.ElementCount)
            : null;
}
