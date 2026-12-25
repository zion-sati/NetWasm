// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

internal interface ILoopEntryReadFinder
{
    // Those of the reads that come first in a loop the method runs on into, by the index of the loop's first instruction.
    IReadOnlyDictionary<int, int> Find(CilMethodBody body, IReadOnlyCollection<int> reads);
}
