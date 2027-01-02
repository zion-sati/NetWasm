// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// Object, ValueType and Enum, and an interface a struct may implement. Any other class can't, and a type that is neither a
// named nor a generic one is taken to.
internal sealed class BoxHoldingTypeClassifier(ITypeDefinitionResolver typeDefinitions) : IBoxHoldingTypeClassifier
{
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));

    public bool Classify(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type.Shape is not (CliTypeShape.Named or CliTypeShape.GenericInstantiation) ||
            type.CoreLibFullName is "System.Object" or "System.ValueType" or "System.Enum" ||
            _typeDefinitions.ResolveTypeIdentity(type).IsInterface;
    }
}
