// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis;

internal interface IMethodContributionItemReader
{
    // Gives what the method's analysis adds to the whole program, a kind at a time: the program is the union of what its
    // methods add, so a method that adds only what the program has changes nothing outside itself. Items may repeat and are
    // in no order; the list is the reader's own and is used again after the call.
    void Read(ReachableMethodAnalysis analysis, Action<int, IReadOnlyList<string>> give);
}
