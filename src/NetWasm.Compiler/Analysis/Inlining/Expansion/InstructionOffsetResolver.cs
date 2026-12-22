// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

internal sealed class InstructionOffsetResolver : IInstructionOffsetResolver
{
    public int Resolve(int offset, IReadOnlyDictionary<int, int> offsets)
    {
        ArgumentNullException.ThrowIfNull(offsets);
        return offsets.TryGetValue(offset, out var mapped)
            ? mapped
            : throw new InvalidOperationException("Inline branch target does not identify an instruction boundary.");
    }
}
