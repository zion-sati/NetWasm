// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout.MemberDescriptors;

// The runtime reads these two fields of a method's or field's descriptor without knowing which it has, so every
// descriptor type must place them alike.
internal sealed class DescriptorOwnerWriter(
    IDescriptorFieldOffsetResolver offsets,
    IDescriptorTypeIdResolver typeIds,
    ITypeDefinitionResolver typeDefinitions,
    ManagedStaticDataBuildState state) : IDescriptorOwnerWriter
{
    private readonly IDescriptorFieldOffsetResolver _offsets = offsets ?? throw new ArgumentNullException(nameof(offsets));
    private readonly IDescriptorTypeIdResolver _typeIds = typeIds ?? throw new ArgumentNullException(nameof(typeIds));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly ManagedStaticDataBuildState _state = state ?? throw new ArgumentNullException(nameof(state));

    public void Write(byte[] descriptor, TypeDefinitionModel type, CliTypeIdentity declaringType)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        var declaringTypeIdOffset = SharedOffset(type, "DeclaringTypeId", _state.MemberDescriptorDeclaringTypeIdOffset);
        _state.MemberDescriptorDeclaringTypeIdOffset = declaringTypeIdOffset;
        var requiresDeclaringTypeOffset =
            SharedOffset(type, "RequiresDeclaringType", _state.MemberDescriptorRequiresDeclaringTypeOffset);
        _state.MemberDescriptorRequiresDeclaringTypeOffset = requiresDeclaringTypeOffset;
        BinaryPrimitives.WriteInt32LittleEndian(
            descriptor.AsSpan(declaringTypeIdOffset),
            _typeIds.Resolve(declaringType));
        BinaryPrimitives.WriteInt32LittleEndian(
            descriptor.AsSpan(requiresDeclaringTypeOffset),
            _typeDefinitions.ResolveTypeIdentity(declaringType).GenericArity != 0
                ? 1
                : 0);
    }

    private int SharedOffset(TypeDefinitionModel type, string fieldName, int? existing)
    {
        var offset = _offsets.Resolve(type, fieldName);
        return existing is null || existing == offset
            ? offset
            : throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.RuntimeContract,
                $"member descriptor '{fieldName}' fields do not share one layout"));
    }
}
