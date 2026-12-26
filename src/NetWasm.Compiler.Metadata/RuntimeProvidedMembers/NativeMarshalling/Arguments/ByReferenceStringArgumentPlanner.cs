// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;

internal sealed class ByReferenceStringArgumentPlanner(INativeStringFormResolver forms, NativeMarshallingMembers members)
    : INativeArgumentPlanner
{
    private readonly INativeStringFormResolver _forms = forms ?? throw new ArgumentNullException(nameof(forms));
    private readonly NativeMarshallingMembers _members = members ?? throw new ArgumentNullException(nameof(members));

    public NativeArgumentStreams? Plan(NativeArgumentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return request.Referent is { } referent && NativeStringMarshalling.IsString(referent)
            ? ByReferenceStringArgumentMarshaller.Plan(request.Argument,
                _forms.Resolve(request.MarshalAs, request.Attributes, request.Method), request.GoesIn, request.ComesBack, _members)
            : null;
    }
}
