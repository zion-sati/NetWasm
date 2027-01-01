// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// A static field the edit's patch can give storage: naming, reading and writing it changes nothing else. The first use of an
// assembly brings the assembly's module initializer.
internal sealed class AppendableStaticFieldItemReader(IAppendableStaticFieldReader fields, IProgramItemHasher hasher) : IHeldItemReader
{
    private readonly IAppendableStaticFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

    public IEnumerable<InputFingerprint> Read(ReachableMethodAnalysis analysis, AnalyzedSites sites, UnitProgramFacts program,
        ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(metadata);
        var fields = _fields.Read(analysis, metadata).GroupBy(static field => field.Definition.Key.Assembly)
            .Where(assembly => program.HasCodeOf(assembly.Key)).SelectMany(static assembly => assembly).ToArray();
        var definitions = fields.Select(static field => field.Definition.Key).ToHashSet();
        return definitions.Select(field => _hasher.Hash(ProgramItemKinds.FieldWrites, field.ToString()))
            .Concat(fields.Where(static field => field.IsConstructed || !field.Definition.InitialData.IsDefaultOrEmpty).Select(field => _hasher.Hash(ProgramItemKinds.Fields, field.CanonicalName)))
            .Concat(analysis.Instructions.Entities.Where(entity => definitions.Contains(entity.Entity))
                .Select(entity => _hasher.Hash(ProgramItemKinds.NamedEntities, ProgramItemNames.Of(entity))));
    }
}
