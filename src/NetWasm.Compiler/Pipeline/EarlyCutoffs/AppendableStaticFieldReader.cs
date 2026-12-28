// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Code names a field of a type that is not generic by its definition; only a field of an instantiation is a field instance.
internal sealed class AppendableStaticFieldReader(IAppendableStaticFieldClassifier appendable) : IAppendableStaticFieldReader
{
    private readonly IAppendableStaticFieldClassifier _appendable = appendable ?? throw new ArgumentNullException(nameof(appendable));

    public IEnumerable<FieldDefinitionModel> Read(ReachableMethodAnalysis analysis, UnitProgramFacts program, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(metadata);
        return analysis.Instructions.Entities
            .Where(static entity => entity.Operation is CilOperation.LoadStaticField or CilOperation.LoadStaticFieldAddress or CilOperation.StoreStaticField)
            .Select(static entity => entity.Entity).Distinct().Select(metadata.Fields.GetField)
            .Where(field => _appendable.IsAppendable(field, program, metadata));
    }
}
