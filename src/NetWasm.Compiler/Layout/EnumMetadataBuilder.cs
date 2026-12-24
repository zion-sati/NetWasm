// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

/// <summary>
/// Publishes only the enum metadata needed by compiler intrinsics. Legacy
/// compiler-side consumers use the flat member records. Managed algorithms use
/// a versioned descriptor.
/// </summary>
internal sealed class EnumMetadataBuilder(
    ManagedStaticDataBuildState state,
    IEnumUnderlyingTypeCodeReader underlyingTypeCodes,
    IEnumMemberLayouter members,
    IEnumRuntimeDescriptorWriter descriptors) : IEnumMetadataBuilder
{
    private readonly ManagedStaticDataBuildState _state = state ?? throw new ArgumentNullException(nameof(state));
    private readonly IEnumUnderlyingTypeCodeReader _underlyingTypeCodes = underlyingTypeCodes ??
        throw new ArgumentNullException(nameof(underlyingTypeCodes));
    private readonly IEnumMemberLayouter _members = members ?? throw new ArgumentNullException(nameof(members));
    private readonly IEnumRuntimeDescriptorWriter _descriptors = descriptors ??
        throw new ArgumentNullException(nameof(descriptors));

    public void Build()
    {
        foreach (var pending in _state.PendingEnumMetadata.Values
                     .OrderBy(metadata => metadata.TypeId))
        {
            var underlyingTypeCode = _underlyingTypeCodes.Read(pending.UnderlyingType);
            if (pending.Payload == EnumMetadataPayload.None)
            {
                _state.EnumMetadata.Add(new EnumMetadataLayout(
                    pending.Type, pending.EnumType, pending.TypeId, 0,
                    pending.UnderlyingType, pending.IsFlags, pending.IsOpenDefinition, []));
                continue;
            }
            var members = _members.Layout(pending);
            var address = (pending.Payload & EnumMetadataPayload.RuntimeDescriptor) != 0
                ? _descriptors.Write(pending, underlyingTypeCode, members)
                : 0;
            _state.EnumMetadata.Add(new EnumMetadataLayout(
                pending.Type,
                pending.EnumType,
                pending.TypeId,
                address,
                pending.UnderlyingType,
                pending.IsFlags,
                pending.IsOpenDefinition,
                members));
        }
    }
}
