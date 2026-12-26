// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis;

// The program lays its literals out together, so each one a method names moves others.
internal sealed class ProgramStringReader : IContributedStringReader
{
    public IEnumerable<string> Read(ReachableMethodAnalysis analysis)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        return analysis.Instructions.Strings;
    }
}
