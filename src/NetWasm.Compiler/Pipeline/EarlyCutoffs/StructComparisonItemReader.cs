// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.StructComparisons;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Code that compares or hashes a struct's fields has the comparison in its place, and what that calls comes with the edit
// (NewReceiverRoundRunner).
internal sealed class StructComparisonItemReader(IStructComparisonResolverFactory comparisons, IProgramItemHasher hasher) : IHeldItemReader
{
    private readonly IStructComparisonResolverFactory _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

    public IEnumerable<InputFingerprint> Read(ReachableMethodAnalysis analysis, AnalyzedSites sites, UnitProgramFacts program,
        ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(metadata);
        var comparisons = _comparisons.Create(metadata.Intrinsics);
        var constrained = analysis.Instructions.CallSites.Where(site => site.ConstrainedType is { IsValueType: true } && comparisons.Resolve(site.Target) is not null).ToArray();
        var compared = constrained.Select(static site => site.Target.CanonicalName).ToHashSet(StringComparer.Ordinal);
        // The method reads the fields of an object where another of its calls names no struct.
        compared.ExceptWith(analysis.Instructions.CallSites.Except(constrained).Select(static site => site.Target.CanonicalName));
        return constrained.Select(site => _hasher.Hash(ProgramItemKinds.CallSites, ProgramItemNames.Of(site)))
            .Concat(analysis.Instructions.Methods.Where(called => compared.Contains(called.Method.CanonicalName)).Select(called => _hasher.Hash(ProgramItemKinds.CalledMethods, ProgramItemNames.Of(called))));
    }
}
