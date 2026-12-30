// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// The items that name a type an edit added, or a field of one. The rest of the program was compiled without the type, so
/// nothing in it depends on whether another method makes one or writes its fields. A type of the program itself has its items
/// from the last full compile or from AllocatedTypeItemReader.
/// </summary>
internal sealed class AppendedTypeItemReader(IProgramItemHasher hasher) : IHeldItemReader
{
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

    public IEnumerable<InputFingerprint> Read(ReachableMethodAnalysis analysis, AnalyzedSites sites, UnitProgramFacts program,
        ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(metadata);
        var (added, facts) = (program.AppendedDefinitions, analysis.Instructions);
        if (program.AppendedTypes.IsEmpty) return [];
        return Added(facts.AllocatedTypes, ProgramItemKinds.AllocatedTypes)
            .Concat(Added(facts.RuntimeTypes, ProgramItemKinds.RuntimeTypes))
            .Concat(Added(facts.TypeObjects, ProgramItemKinds.TypeObjects))
            .Concat(Added(facts.ConstructedTypes, ProgramItemKinds.ConstructedTypes))
            // One of an instantiation; its static fields are an obstacle to the edit (AddedTypeObstacleFinder).
            .Concat(facts.Fields.Where(field => program.AppendedTypes.Contains(field.DeclaringType)).Select(field => _hasher.Hash(ProgramItemKinds.Fields, field.CanonicalName)))
            .Concat(facts.Types.Where(added.Contains).Select(type => _hasher.Hash(ProgramItemKinds.Types, type.ToString())))
            .Concat(facts.Entities.Where(entity => Owned(entity.Entity)).Select(entity => _hasher.Hash(ProgramItemKinds.NamedEntities, ProgramItemNames.Of(entity))))
            .Concat(facts.Entities.Select(static entity => entity.Entity).Where(IsField).Where(Owned)
                .Select(field => _hasher.Hash(ProgramItemKinds.FieldWrites, field.ToString())));

        IEnumerable<InputFingerprint> Added(IEnumerable<CliTypeIdentity> types, int kind) => types
            .Where(program.AppendedTypes.Contains)
            .Select(type => _hasher.Hash(kind, type.CanonicalName));

        bool Owned(EntityKey entity) => added.Contains(IsField(entity) ? metadata.Fields.GetField(entity).DeclaringType : entity);
    }

    private static bool IsField(EntityKey entity) => MetadataTokens.EntityHandle(entity.MetadataToken).Kind == HandleKind.FieldDefinition;
}
