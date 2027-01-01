// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface ICalledMethodReader
{
    // The calls a method makes whose only need is a function of each method they may run. A method called twice is given
    // twice, and a call that may run several once for each.
    IEnumerable<CalledMethod> Read(ReachableMethodAnalysis analysis, AnalyzedSites sites, ProgramMetadataServices metadata);
}
