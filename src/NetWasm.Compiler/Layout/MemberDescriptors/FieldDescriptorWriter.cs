// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout.MemberDescriptors;

internal sealed class FieldDescriptorWriter(
    IDescriptorOwnerWriter owners,
    IDescriptorFieldWriter fields,
    IDescriptorNameWriter names,
    IDescriptorTypeIdResolver typeIds) : IFieldDescriptorWriter
{
    private readonly IDescriptorOwnerWriter _owners = owners ?? throw new ArgumentNullException(nameof(owners));
    private readonly IDescriptorFieldWriter _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IDescriptorNameWriter _names = names ?? throw new ArgumentNullException(nameof(names));
    private readonly IDescriptorTypeIdResolver _typeIds = typeIds ?? throw new ArgumentNullException(nameof(typeIds));

    public byte[] Write(DescriptorReservation<FieldInstanceModel> reservation)
    {
        var (field, type) = (reservation.Value, reservation.Type);
        var bytes = reservation.CreateObject();
        _owners.Write(bytes, type, field.DeclaringType);
        var flags = RuntimeMemberDescriptorFlags.None;
        if (field.Definition.IsStatic)
        {
            flags |= RuntimeMemberDescriptorFlags.Static;
        }
        if (field.Definition.IsInitOnly)
        {
            flags |= RuntimeMemberDescriptorFlags.InitOnly;
        }
        if (field.Definition.IsLiteral)
        {
            flags |= RuntimeMemberDescriptorFlags.Literal;
        }
        _fields.Write(bytes, type, "Flags", DescriptorValue.Number((int)flags));
        _fields.Write(bytes, type, "FieldTypeId", DescriptorValue.Number(_typeIds.Resolve(field.FieldType)));
        _names.Write(bytes, type, field.CanonicalName, field.Definition.Name);
        return bytes;
    }
}
