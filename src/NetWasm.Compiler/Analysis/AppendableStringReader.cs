// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis;

// A compile that may append a literal (PatchAppendPolicy.Missing) needs a full compile for none.
internal sealed class AppendableStringReader : IContributedStringReader
{
    public IEnumerable<string> Read(ReachableMethodAnalysis analysis)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        return [];
    }
}
