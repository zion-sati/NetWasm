// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RvaSpans;

internal interface IRvaSpanDefinitionFinder
{
    // The span locals assigned once, from RVA data, outside any protected region or handler, by local index.
    IReadOnlyDictionary<int, RvaSpanDefinition> Find(CilMethodBody body, IReadOnlySet<int> entries);
}
