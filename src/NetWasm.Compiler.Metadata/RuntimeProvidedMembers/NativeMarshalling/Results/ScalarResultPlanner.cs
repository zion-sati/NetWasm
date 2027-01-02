// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Results;

// A bool or char result.
internal sealed class ScalarResultPlanner(INativeScalarFormResolver forms, NativeMarshallingMembers members)
    : INativeResultPlanner
{
    private readonly INativeScalarFormResolver _forms = forms ?? throw new ArgumentNullException(nameof(forms));
    private readonly NativeMarshallingMembers _members = members ?? throw new ArgumentNullException(nameof(members));

    public NativeResultStreams? Plan(NativeResultRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return NativeScalarMarshalling.Converts(request.Type)
            ? ConvertingResultMarshaller.Plan(request.Type,
                _forms.Resolve(request.Type, request.MarshalAs, request.Attributes, request.Method),
                NativeScalarConversions.For(_members, request.Attributes))
            : null;
    }
}
