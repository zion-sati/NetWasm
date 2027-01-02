// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Results;

internal sealed class StringResultPlanner(INativeStringFormResolver forms, NativeMarshallingMembers members)
    : INativeResultPlanner
{
    private readonly INativeStringFormResolver _forms = forms ?? throw new ArgumentNullException(nameof(forms));
    private readonly NativeMarshallingMembers _members = members ?? throw new ArgumentNullException(nameof(members));

    public NativeResultStreams? Plan(NativeResultRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return NativeStringMarshalling.IsString(request.Type)
            ? StringResultMarshaller.Plan(_forms.Resolve(request.MarshalAs, request.Attributes, request.Method), _members)
            : null;
    }
}
