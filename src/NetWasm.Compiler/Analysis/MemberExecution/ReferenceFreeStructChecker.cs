// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal sealed class ReferenceFreeStructChecker(ITypeDefinitionResolver typeDefinitions, IFieldRepository fields) : IReferenceFreeStructChecker
{
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly Dictionary<CliTypeIdentity, bool> _known = [];

    public bool Check(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (!_known.TryGetValue(type, out var isFree))
        {
            isFree = _typeDefinitions.ResolveTypeIdentity(type).Fields
                .Select(_fields.GetField)
                .Where(field => !field.IsStatic)
                .All(field => IsFree(field.SignatureType.Substitute(type.TypeArguments, [])));
            _known.Add(type, isFree);
        }
        return isFree;
    }

    private bool IsFree(CliTypeIdentity type) => type.StackKind switch
    {
        CliValueKind.ManagedReference or CliValueKind.ManagedAddress => false,
        CliValueKind.ValueType => Check(type),
        _ => true,
    };
}
