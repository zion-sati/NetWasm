// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Core;

/// <summary>
/// A literal enum member read directly from the ECMA-335 metadata tables.
/// RawValue contains the underlying bits, truncated to the underlying type's
/// width; it is deliberately not a managed value or a reflection object.
/// </summary>
public readonly record struct EnumMemberModel(string Name, ulong RawValue);

/// <summary>
/// The compact metadata published for one reachable enum type. Type identifies
/// the metadata definition; EnumType preserves its exact runtime identity.
/// Open definitions retain enum facts but cannot be boxed or allocated as values.
/// </summary>
public readonly record struct EnumMetadataLayout(
    EntityKey Type,
    CliTypeIdentity EnumType,
    ProgramNumber TypeId,
    ProgramNumber Address,
    CliTypeIdentity UnderlyingType,
    bool IsFlags,
    bool IsOpenDefinition,
    ImmutableArray<EnumMetadataMemberLayout> Members)
{
    public EnumMetadataLayout(EntityKey type, CliTypeIdentity enumType, int typeId, int address, CliTypeIdentity underlyingType,
        bool isFlags, bool isOpenDefinition, ImmutableArray<EnumMetadataMemberLayout> members)
        : this(type, enumType, new ProgramNumber(ProgramNumberKind.Type, typeId), new ProgramNumber(ProgramNumberKind.EnumData, address),
            underlyingType, isFlags, isOpenDefinition, members)
    {
    }
}

public readonly record struct EnumMetadataMemberLayout(
    string Name,
    ulong RawValue,
    StringLayout NameLayout);

public interface IEnumMetadataSource
{
    ImmutableArray<EnumMetadataLayout> EnumMetadata { get; }
}
