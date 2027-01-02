// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.SpanLengths;

// The first reader that knows the span's length. Each reads another way C# makes a span, told apart by the instruction
// that pushes it or the one before, so at most one answers and their order does not matter.
internal sealed class SpanLengthSourceReaders(IReadOnlyList<ISpanLengthSourceReader> readers) : ISpanLengthSourceReader
{
    private readonly IReadOnlyList<ISpanLengthSourceReader> _readers = readers ?? throw new ArgumentNullException(nameof(readers));

    public SpanLengthSource? Read(ImmutableArray<CilInstruction> block, int position, MethodInstanceModel? target)
    {
        foreach (var reader in _readers)
        {
            if (reader.Read(block, position, target) is { } source) return source;
        }
        return null;
    }
}
