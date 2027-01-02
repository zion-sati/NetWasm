// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

internal interface ILoopEntryReadWriter
{
    // The plan's body that also runs each of the reads just before the loop it comes first in; the reads are given as
    // ILoopEntryReadFinder finds them.
    LoopEntryReads Write(FieldLoadPlan plan, IReadOnlyDictionary<int, int> reads);
}
