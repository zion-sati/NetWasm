// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// A call every method of which has a function, whatever called them so far.
internal sealed class CalledFunctionItemReader(ICalledMethodReader calls) : IHeldItemReader
{
    private readonly ICalledMethodReader _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    public IEnumerable<InputFingerprint> Read(ReachableMethodAnalysis analysis, AnalyzedSites sites, UnitProgramFacts program,
        ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(metadata);
        return _calls.Read(analysis, sites, metadata.Methods).GroupBy(static call => call.Item)
            .Where(item => item.All(call => program.Has(call.Method.Key, call.Constructed))).Select(static item => item.Key);
    }
}
