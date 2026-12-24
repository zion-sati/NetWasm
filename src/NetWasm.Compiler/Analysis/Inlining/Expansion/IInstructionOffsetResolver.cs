// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

internal interface IInstructionOffsetResolver
{
    // Where the instruction at the offset landed; an offset that is no instruction's fails.
    int Resolve(int offset, IReadOnlyDictionary<int, int> offsets);
}
