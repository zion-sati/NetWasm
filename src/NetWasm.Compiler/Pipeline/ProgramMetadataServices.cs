// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline;

/// <summary>The metadata services a stage of the compile reads the program through.</summary>
internal sealed class ProgramMetadataServices(
    ITypeRepository types,
    IFieldRepository fields,
    IMethodRepository methods,
    ISymbolFormatter symbols,
    ITypeClassifier typeClassifier,
    ITypeDefinitionResolver typeDefinitions,
    Lazy<IRuntimeIntrinsicRegistry> intrinsics)
{
    public ITypeRepository Types { get; } = types;
    public IFieldRepository Fields { get; } = fields;
    public IMethodRepository Methods { get; } = methods;
    public ISymbolFormatter Symbols { get; } = symbols;
    public ITypeClassifier TypeClassifier { get; } = typeClassifier;
    public ITypeDefinitionResolver TypeDefinitions { get; } = typeDefinitions;

    // The types that the program still has and its assemblies have not (MetadataCompilationSnapshot.RemainingTypes).
    public required IReadOnlySet<EntityKey> RemainingTypes { get; init; }

    // Made when first read: it looks at every method, and a compile served unchanged by the last one needs none.
    public IRuntimeIntrinsicRegistry Intrinsics => intrinsics.Value;
}
