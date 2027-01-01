// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// A type the program makes objects of is laid out and registered, and every question about the program's types and
// Type objects counts it: a method that is the first to name it adds nothing.
internal sealed class AllocatedTypeItemReader(IProgramItemHasher hasher) : IHeldItemReader
{
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

    public IEnumerable<InputFingerprint> Read(ReachableMethodAnalysis analysis, AnalyzedSites sites, UnitProgramFacts program,
        ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(metadata);
        var facts = analysis.Instructions;
        var named = facts.RuntimeTypes.Select(static type => (Kind: ProgramItemKinds.RuntimeTypes, Type: type))
            .Concat(facts.TypeObjects.Select(static type => (Kind: ProgramItemKinds.TypeObjects, Type: type)))
            .Concat(facts.ConstructedTypes.Select(static type => (Kind: ProgramItemKinds.ConstructedTypes, Type: type)))
            .Concat(facts.AllocatedTypes.Select(static type => (Kind: ProgramItemKinds.AllocatedTypes, Type: type))).ToArray();
        if (named.Length == 0) return [];
        var allocated = program.AllocatedTypes.ToHashSet();
        return named.Where(item => allocated.Contains(item.Type)).Select(item => _hasher.Hash(item.Kind, item.Type.CanonicalName));
    }
}
