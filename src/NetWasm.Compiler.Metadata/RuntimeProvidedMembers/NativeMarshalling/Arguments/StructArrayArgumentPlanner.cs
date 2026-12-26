// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;

// An array of structs that convert.
internal sealed class StructArrayArgumentPlanner(INativeStructCopierFactory copiers, NativeMarshallingMembers members)
    : INativeArgumentPlanner
{
    private readonly INativeStructCopierFactory _copiers = copiers ?? throw new ArgumentNullException(nameof(copiers));
    private readonly NativeMarshallingMembers _members = members ?? throw new ArgumentNullException(nameof(members));

    public NativeArgumentStreams? Plan(NativeArgumentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var element = request.Type.ElementType!.Unmodified();

        return NativeMarshallingStubSignature.IsStruct(element) &&
            _copiers.Create(element, NativeScalarConversions.For(_members, request.Attributes)) is { } copier
            ? StructArrayArgumentMarshaller.Plan(request.Argument, element, copier, request.GoesIn, request.IsOut, _members)
            : null;
    }
}
