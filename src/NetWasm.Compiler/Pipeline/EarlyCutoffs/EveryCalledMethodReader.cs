// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EveryCalledMethodReader(params IEnumerable<ICalledMethodReader> readers) : ICalledMethodReader
{
    private readonly ICalledMethodReader[] _readers = [.. readers ?? throw new ArgumentNullException(nameof(readers))];

    public IEnumerable<CalledMethod> Read(ReachableMethodAnalysis analysis, AnalyzedSites sites, ProgramMetadataServices metadata) =>
        _readers.SelectMany(reader => reader.Read(analysis, sites, metadata));
}
