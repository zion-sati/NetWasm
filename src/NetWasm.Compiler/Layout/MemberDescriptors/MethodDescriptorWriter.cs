// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout.MemberDescriptors;

internal sealed class MethodDescriptorWriter(
    IDescriptorOwnerWriter owners,
    IMethodDescriptorFlagReader flags,
    IDescriptorFieldWriter fields,
    IDescriptorNameWriter names,
    IDescriptorTypeIdResolver typeIds,
    ManagedStaticDataBuildState state) : IMethodDescriptorWriter
{
    private readonly IDescriptorOwnerWriter _owners = owners ?? throw new ArgumentNullException(nameof(owners));
    private readonly IMethodDescriptorFlagReader _flags = flags ?? throw new ArgumentNullException(nameof(flags));
    private readonly IDescriptorFieldWriter _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IDescriptorNameWriter _names = names ?? throw new ArgumentNullException(nameof(names));
    private readonly IDescriptorTypeIdResolver _typeIds = typeIds ?? throw new ArgumentNullException(nameof(typeIds));
    private readonly ManagedStaticDataBuildState _state = state ?? throw new ArgumentNullException(nameof(state));

    public byte[] Write(DescriptorReservation<MethodInstanceModel> reservation, int parameterTypes, PropertyInstanceModel? property)
    {
        var (method, type) = (reservation.Value, reservation.Type);
        var bytes = reservation.CreateObject();
        _owners.Write(bytes, type, method.DeclaringType);
        _fields.Write(bytes, type, "Flags", DescriptorValue.Number((int)_flags.Read(method)));
        _fields.Write(bytes, type, "ParameterTypeIds", DescriptorValue.Address(parameterTypes));
        _fields.Write(bytes, type, "ParameterCount", DescriptorValue.Number(method.Signature.ParameterSignatureTypes.Length));
        _names.Write(bytes, type, method.CanonicalName, method.Definition.Name);

        if (method.Definition.Name is ".ctor" or ".cctor") return bytes;
        _fields.Write(bytes, type, "ReturnTypeId", DescriptorValue.Number(_typeIds.Resolve(method.Signature.ReturnSignatureType)));
        if (property is not null)
        {
            var address = _state.PropertyDescriptors.TryGetValue(property.CanonicalName, out var stored)
                ? stored
                : throw new CompilerException(new CompilerDiagnostic(
                    DiagnosticCode.RuntimeContract,
                    $"property descriptor '{property.CanonicalName}' was not assigned static storage"));
            _fields.Write(bytes, type, "Property", DescriptorValue.Address(address));
        }
        return bytes;
    }
}
