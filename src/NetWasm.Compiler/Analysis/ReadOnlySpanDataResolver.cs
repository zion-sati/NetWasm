// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class ReadOnlySpanDataResolver(
    ICreateSpanTargetReader targets,
    ITypeDefinitionResolver typeDefinitions) : IReadOnlySpanDataResolver
{
    private readonly ICreateSpanTargetReader _targets = targets ??
        throw new ArgumentNullException(nameof(targets));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));

    public CilOperand.ReadOnlySpanData? Resolve(
        MethodInstanceModel? target,
        FieldInstanceModel field)
    {
        if (_targets.Read(target) is not { } createSpan)
        {
            return null;
        }
        if (!ReadOnlySpanElements.TryGetElementSize(createSpan.ElementType, _typeDefinitions, out var elementSize))
        {
            return null;
        }
        if (!field.Definition.IsStatic)
        {
            return null;
        }
        if (field.Definition.InitialData.IsDefaultOrEmpty)
        {
            return null;
        }
        if (field.Definition.InitialData.Length % elementSize != 0)
        {
            return null;
        }

        return new(
            field,
            createSpan.SpanType,
            createSpan.ElementType,
            field.Definition.InitialData.Length / elementSize);
    }
}
