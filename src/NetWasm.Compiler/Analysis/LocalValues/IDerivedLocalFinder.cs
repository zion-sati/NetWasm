// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.LocalValues;

internal interface IDerivedLocalFinder
{
    // The loads, by offset, of the locals whose every load another local gives.
    IReadOnlyDictionary<int, DerivedLoad> Find(LocalMethod method);
}
