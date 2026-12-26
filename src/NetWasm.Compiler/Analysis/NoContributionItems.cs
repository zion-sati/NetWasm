// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis;

/// <summary>
/// No item, for the method fingerprints of a hot-reload build: an edit is checked against the program's items one by one
/// (MissingProgramItemFinder), so a method that adds others is not a changed one.
/// </summary>
internal sealed class NoContributionItems : IMethodContributionItemReader
{
    public void Read(ReachableMethodAnalysis analysis, Action<int, IReadOnlyList<string>> give)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(give);
    }
}
