// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Layout;

internal sealed class DelegateFieldOffsetResolver(
    ITypeFinder types,
    IFieldRepository fields,
    ITypeRepository typeRepository,
    ManagedTypeLayoutBuildState state) : IDelegateFieldOffsetResolver
{
    private readonly ITypeFinder _types = types ??
        throw new ArgumentNullException(nameof(types));
    private readonly IFieldRepository _fields = fields ??
        throw new ArgumentNullException(nameof(fields));
    private readonly ITypeRepository _typeRepository = typeRepository ??
        throw new ArgumentNullException(nameof(typeRepository));
    private readonly ManagedTypeLayoutBuildState _state = state ??
        throw new ArgumentNullException(nameof(state));

    public ManagedDelegateFieldOffsets Resolve()
    {
        // A program with no delegate lays none out and needs no System.Delegate.
        if (!_state.Objects.Keys.Any(type => _typeRepository.GetTypeDefinition(type).FullName == "System.Delegate"))
        {
            return new ManagedDelegateFieldOffsets(-1, -1, -1, -1);
        }
        var delegateType = _types.FindType("System.Delegate", "a delegate");
        var fields = delegateType.Fields
            .Select(_fields.GetField)
            .Where(field => _state.ValueLayouts.Fields.ContainsKey(field.Key))
            .ToDictionary(field => field.Name,
                field => _state.ValueLayouts.Fields[field.Key],
                StringComparer.Ordinal);
        return fields.Count == 0
            ? new ManagedDelegateFieldOffsets(-1, -1, -1, -1)
            : new ManagedDelegateFieldOffsets(
                ResolveOffset(fields, "Target", "_target"),
                ResolveOffset(fields, "MethodId"),
                ResolveOffset(fields, "InvocationList", "_invocationList"),
                ResolveOffset(fields, "InvocationCount", "_invocationCount"));
    }

    private static int ResolveOffset(
        Dictionary<string, FieldLayout> fields,
        params string[] names)
    {
        foreach (var name in names)
        {
            if (fields.TryGetValue(name, out var layout))
            {
                return layout.Offset;
            }
        }

        throw new CompilerException(new CompilerDiagnostic(
            DiagnosticCode.RuntimeContract,
            $"System.Delegate must define the field '{string.Join("' or '", names)}'"));
    }
}
