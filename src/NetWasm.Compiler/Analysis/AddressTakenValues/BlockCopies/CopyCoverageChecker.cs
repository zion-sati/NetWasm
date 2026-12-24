// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.Constants;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;

internal sealed class CopyCoverageChecker(ITypeDefinitionResolver typeDefinitions, IFieldRepository fields) : ICopyCoverageChecker
{
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public bool Check(CopyLength length, CliTypeIdentity type)
    {
        if (length.Type is { } sized) return sized.Equals(type);
        if (KnownSizeRewriter.Size(type) is { } known) return known == length.Value;
        // A named type has no generic parameters of its own; an instantiation's size is its layout's.
        if (type.Shape != CliTypeShape.Named) return false;
        var definition = _typeDefinitions.ResolveTypeIdentity(type);
        return definition.DeclaredSize != 0 && definition.DeclaredSize == length.Value &&
            definition.Fields.All(key => _fields.GetField(key) is { IsStatic: true } or { IsLiteral: true });
    }
}
