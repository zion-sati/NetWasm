// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Reachability.Draining;

internal interface ICanonicalBatchTaker
{
    // Moves what the queue holds into the batch, smaller first and then by name; the count moved.
    int Take<T>(Queue<T> queue, List<T> batch, Func<T, int> size, Comparison<T> byName);
}
