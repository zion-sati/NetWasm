// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Layout;

internal sealed class ValueTypeDescriptorBuilder(
    ITypeRepository typeRepository,
    ITypeIdentityResolver identities,
    ManagedTypeLayouts types,
    WasmTargetLayout target,
    ManagedStaticDataBuildState state) : IValueTypeDescriptorBuilder
{
    private readonly ITypeRepository _typeRepository = typeRepository ??
        throw new ArgumentNullException(nameof(typeRepository));
    private readonly ITypeIdentityResolver _identities =
        identities ??
        throw new ArgumentNullException(nameof(identities));
    private readonly ManagedTypeLayouts _types = types ??
        throw new ArgumentNullException(nameof(types));
    private readonly WasmTargetLayout _target = target ??
        throw new ArgumentNullException(nameof(target));
    private readonly ManagedStaticDataBuildState _state = state ??
        throw new ArgumentNullException(nameof(state));

    public void Build()
    {
        // Generic definitions retain type metadata but cannot have a boxed value payload.
        // ConstructedObjects below owns descriptors for their closed instantiations.
        foreach (var (key, boxed) in _types.Objects
                     .Where(pair =>
                         _typeRepository.GetTypeDefinition(pair.Key) is { IsValueType: true, GenericArity: 0 } &&
                         _identities.GetTypeIdentity(pair.Key).HasRuntimeStorage)
                     .OrderBy(pair => pair.Value.TypeId.Value))
        {
            AddValueDescriptor(_identities.GetTypeIdentity(key), boxed);
        }
        foreach (var (type, boxed) in _types.ConstructedObjects
                     .Where(pair =>
                         pair.Key.IsValueType &&
                         pair.Key.HasRuntimeStorage &&
                         pair.Key.Shape != CliTypeShape.ManagedByReference &&
                         (pair.Key.Shape is not (CliTypeShape.UnmanagedPointer or CliTypeShape.FunctionPointer) ||
                          _types.ValueLayoutState.Values.ContainsKey(pair.Key)))
                     .OrderBy(pair => pair.Value.TypeId.Value))
        {
            AddValueDescriptor(type, boxed);
        }
    }

    private void AddValueDescriptor(CliTypeIdentity type, ObjectLayout boxed)
    {
        var value = GetValueLayout(type);
        _state.ValueTypeDescriptors.Add(new ValueTypeDescriptorLayout(
            type,
            boxed.TypeId,
            value.Size,
            ManagedTypeLayoutCompiler.Align(
                _target.ObjectHeaderSize,
                value.Alignment),
            value.ReferenceOffsets));
    }

    private ValueLayout GetValueLayout(CliTypeIdentity type) =>
        _types.ValueLayoutState.Values.TryGetValue(type, out var layout)
            ? layout
            : throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.RuntimeContract,
                $"value layout for '{type}' was not generated"));
}
