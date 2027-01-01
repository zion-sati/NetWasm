// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Code names a field of a type that is not generic by its definition; only a field of an instantiation is a field instance, and one whose
// bytes an array or a span of constants is made of.
internal sealed class AppendableStaticFieldReader(IAppendableStaticFieldClassifier appendable) : IAppendableStaticFieldReader
{
    private readonly IAppendableStaticFieldClassifier _appendable = appendable ?? throw new ArgumentNullException(nameof(appendable));

    public IEnumerable<FieldInstanceModel> Read(ReachableMethodAnalysis analysis, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(metadata);
        return analysis.Instructions.Entities
            .Where(static entity => entity.Operation is CilOperation.LoadStaticField or CilOperation.LoadStaticFieldAddress or CilOperation.StoreStaticField)
            .Select(static entity => entity.Entity).Distinct().Select(metadata.Fields.GetField)
            .Select(field => (Field: field, Owner: metadata.Types.GetTypeDefinition(field.DeclaringType))).Where(static named => named.Owner.GenericArity == 0)
            .Select(static named => new FieldInstanceModel(named.Field, CliTypeIdentity.FromDefinition(named.Owner), named.Field.SignatureType))
            .Concat(analysis.Instructions.Fields.Where(static field => field is { IsConstructed: true, Definition.IsStatic: true } or { Definition.InitialData.IsDefaultOrEmpty: false }))
            .Where(field => _appendable.IsAppendable(field.Definition));
    }
}
