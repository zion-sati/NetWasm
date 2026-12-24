// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;

// A bool or char by reference.
internal sealed class ByReferenceScalarArgumentPlanner(INativeScalarFormResolver forms, NativeMarshallingMembers members)
    : INativeArgumentPlanner
{
    private readonly INativeScalarFormResolver _forms = forms ?? throw new ArgumentNullException(nameof(forms));
    private readonly NativeMarshallingMembers _members = members ?? throw new ArgumentNullException(nameof(members));

    public NativeArgumentStreams? Plan(NativeArgumentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return request.Referent is { } scalar && NativeScalarMarshalling.Converts(scalar)
            ? ByReferenceScalarArgumentMarshaller.Plan(request.Argument, scalar,
                _forms.Resolve(scalar, request.MarshalAs, request.Attributes, request.Method), request.GoesIn, request.ComesBack,
                NativeScalarConversions.For(_members, request.Attributes))
            : null;
    }
}
