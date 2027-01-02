// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Virtual calls, by the overrides the types the program makes give them.
internal sealed class DispatchedMethodReader(IProgramItemHasher hasher) : ICalledMethodReader
{
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

    public IEnumerable<CalledMethod> Read(ReachableMethodAnalysis analysis, AnalyzedSites sites, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(metadata);
        var facts = analysis.Instructions;
        var calls = facts.CallSites.ToLookup(static site => site.Key.InstructionOffset);
        return facts.Dispatches.Where(static dispatch => dispatch.Declaration.Operation == CilOperation.CallVirtual).SelectMany(dispatch =>
            calls[dispatch.Declaration.IlOffset].Select(site => _hasher.Hash(ProgramItemKinds.CallSites, ProgramItemNames.Of(site)))
                .Prepend(_hasher.Hash(ProgramItemKinds.Dispatches, ProgramItemNames.Of(dispatch.Declaration)))
                .SelectMany(item => sites.DispatchCallSites[dispatch.Key].Targets.Select(static target => target.Method).DistinctBy(static method => method.CanonicalName)
                    .Select(method => new CalledMethod(item, method.Definition, method.IsConstructed ? method : null))));
    }
}
