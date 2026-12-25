// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Layout.MemberDescriptors;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Layout;

internal sealed class MemberDescriptorDataBuilder(
    ITypeFinder typeFinder,
    ReachableProgram program,
    ManagedStaticDataBuildState state,
    IDescriptorReserver reserver,
    IAccessorPropertyIndexer accessors,
    IParameterTypeTableWriter parameterTypes,
    IMethodDescriptorWriter methodDescriptors,
    IFieldDescriptorWriter fieldDescriptors,
    IPropertyDescriptorWriter propertyDescriptors) : IMemberDescriptorDataBuilder
{
    private readonly ITypeFinder _typeFinder = typeFinder ?? throw new ArgumentNullException(nameof(typeFinder));
    private readonly ReachableProgram _program = program ?? throw new ArgumentNullException(nameof(program));
    private readonly ManagedStaticDataBuildState _state = state ?? throw new ArgumentNullException(nameof(state));
    private readonly IDescriptorReserver _reserver = reserver ?? throw new ArgumentNullException(nameof(reserver));
    private readonly IAccessorPropertyIndexer _accessors = accessors ?? throw new ArgumentNullException(nameof(accessors));
    private readonly IParameterTypeTableWriter _parameterTypes = parameterTypes ?? throw new ArgumentNullException(nameof(parameterTypes));
    private readonly IMethodDescriptorWriter _methodDescriptors = methodDescriptors ?? throw new ArgumentNullException(nameof(methodDescriptors));
    private readonly IFieldDescriptorWriter _fieldDescriptors = fieldDescriptors ?? throw new ArgumentNullException(nameof(fieldDescriptors));
    private readonly IPropertyDescriptorWriter _propertyDescriptors = propertyDescriptors ?? throw new ArgumentNullException(nameof(propertyDescriptors));

    public void Build()
    {
        var methods = _program.MethodDescriptors.Values
            .OrderBy(value => value.CanonicalName, StringComparer.Ordinal)
            .Select(method => _reserver.Reserve(
                method,
                _typeFinder.FindType(MemberDescriptorTypes.Of(method.Definition), "a reflected member"),
                StaticDataKind.MethodDescriptor,
                _state.MethodDescriptors,
                method.CanonicalName))
            .ToArray();
        var fields = _program.FieldDescriptors.Values
            .OrderBy(value => value.CanonicalName, StringComparer.Ordinal)
            .Select(field => _reserver.Reserve(
                field,
                _typeFinder.FindType(MemberDescriptorTypes.Field, "a reflected member"),
                StaticDataKind.FieldDescriptor,
                _state.FieldDescriptors,
                field.CanonicalName))
            .ToArray();
        var properties = _program.PropertyDescriptors.Values
            .OrderBy(value => value.CanonicalName, StringComparer.Ordinal)
            .Select(property => _reserver.Reserve(
                property,
                _typeFinder.FindType(MemberDescriptorTypes.Property, "a reflected member"),
                StaticDataKind.PropertyDescriptor,
                _state.PropertyDescriptors,
                property.CanonicalName))
            .ToArray();
        var propertiesByAccessor = _accessors.Index(properties.Select(static reservation => reservation.Value));

        // Every table is placed before any descriptor is written, and lies after the descriptors.
        var parameterData = new List<DataSegment>();
        var parameterAddresses = methods
            .Select(reservation => _parameterTypes.Write(reservation.Value.Signature.ParameterSignatureTypes, parameterData))
            .ToArray();

        var segments = new List<DataSegment>(
            methods.Length + fields.Length + properties.Length + parameterData.Count);
        for (var index = 0; index < methods.Length; index++)
        {
            var property = propertiesByAccessor.GetValueOrDefault(methods[index].Value.CanonicalName);
            segments.Add(new DataSegment(
                methods[index].Address,
                [.. _methodDescriptors.Write(methods[index], parameterAddresses[index], property)]));
        }
        segments.AddRange(fields.Select(reservation =>
            new DataSegment(reservation.Address, [.. _fieldDescriptors.Write(reservation)])));
        segments.AddRange(properties.Select(reservation =>
            new DataSegment(reservation.Address, [.. _propertyDescriptors.Write(reservation)])));
        segments.AddRange(parameterData);
        _state.Segments.AddRange(segments.OrderBy(segment => segment.Address));
    }
}
