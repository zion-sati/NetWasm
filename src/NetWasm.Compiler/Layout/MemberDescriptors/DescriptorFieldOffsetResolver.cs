// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout.MemberDescriptors;

internal sealed class DescriptorFieldOffsetResolver(
    IFieldRepository fieldRepository,
    ManagedTypeLayouts types) : IDescriptorFieldOffsetResolver
{
    private readonly IFieldRepository _fieldRepository = fieldRepository ?? throw new ArgumentNullException(nameof(fieldRepository));
    private readonly ManagedTypeLayouts _types = types ?? throw new ArgumentNullException(nameof(types));

    public int Resolve(TypeDefinitionModel descriptorType, string fieldName)
    {
        ArgumentNullException.ThrowIfNull(descriptorType);
        var fields = descriptorType.Fields
            .Select(_fieldRepository.GetField)
            .Where(candidate => candidate.Name == fieldName)
            .Take(2)
            .ToArray();
        if (fields.Length != 1)
        {
            throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.RuntimeContract,
                $"descriptor type '{descriptorType.Key}' must define exactly one " +
                $"'{fieldName}' field"));
        }
        var field = fields[0];
        return _types.ValueLayoutState.Fields.TryGetValue(field.Key, out var layout)
            ? layout.Offset
            : throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.RuntimeContract,
                $"field layout for '{field.Key}' was not generated"));
    }
}
