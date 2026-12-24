// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout.MemberDescriptors;

internal sealed class PropertyDescriptorWriter(
    IDescriptorFieldWriter fields,
    IDescriptorNameWriter names,
    IDescriptorTypeIdResolver typeIds,
    ManagedStaticDataBuildState state) : IPropertyDescriptorWriter
{
    private readonly IDescriptorFieldWriter _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IDescriptorNameWriter _names = names ?? throw new ArgumentNullException(nameof(names));
    private readonly IDescriptorTypeIdResolver _typeIds = typeIds ?? throw new ArgumentNullException(nameof(typeIds));
    private readonly ManagedStaticDataBuildState _state = state ?? throw new ArgumentNullException(nameof(state));

    public byte[] Write(DescriptorReservation<PropertyInstanceModel> reservation)
    {
        var (property, type) = (reservation.Value, reservation.Type);
        var bytes = reservation.CreateObject();
        _fields.Write(bytes, type, "DeclaringTypeId", DescriptorValue.Number(_typeIds.Resolve(property.DeclaringType)));
        _fields.Write(bytes, type, "PropertyTypeId", DescriptorValue.Number(_typeIds.Resolve(property.PropertyType)));
        _names.Write(bytes, type, property.CanonicalName, property.Definition.Name);
        WriteAccessor(bytes, type, "Getter", property.Getter);
        WriteAccessor(bytes, type, "Setter", property.Setter);
        return bytes;
    }

    private void WriteAccessor(byte[] descriptor, TypeDefinitionModel type, string fieldName, MethodInstanceModel? accessor)
    {
        if (accessor is null)
        {
            return;
        }
        var address = _state.MethodDescriptors.TryGetValue(accessor.CanonicalName, out var stored)
            ? stored
            : throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.RuntimeContract,
                $"method descriptor '{accessor.CanonicalName}' was not assigned static storage"));
        _fields.Write(descriptor, type, fieldName, DescriptorValue.Address(address));
    }
}
