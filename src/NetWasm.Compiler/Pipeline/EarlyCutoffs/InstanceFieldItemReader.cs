// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// An instance field has its place in the objects whether code names it or not. What else a program knows of one is that nothing
// writes it, or that it is never null, and a hot-reload build finds out neither. So the first code that reads or writes it adds nothing.
internal sealed class InstanceFieldItemReader(IProgramItemHasher hasher) : IHeldItemReader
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
        return facts.Entities
            .Where(entity => MetadataTokens.EntityHandle(entity.Entity.MetadataToken).Kind == HandleKind.FieldDefinition &&
                !metadata.Fields.GetField(entity.Entity).IsStatic)
            .SelectMany(entity => new[]
            {
                _hasher.Hash(ProgramItemKinds.NamedEntities, ProgramItemNames.Of(entity)),
                _hasher.Hash(ProgramItemKinds.FieldWrites, entity.Entity.ToString()),
            })
            .Concat(facts.Fields.Where(static field => !field.Definition.IsStatic).SelectMany(field => new[]
            {
                _hasher.Hash(ProgramItemKinds.Fields, field.CanonicalName),
                _hasher.Hash(ProgramItemKinds.FieldWrites, field.Definition.Key.ToString()),
            }));
    }
}
