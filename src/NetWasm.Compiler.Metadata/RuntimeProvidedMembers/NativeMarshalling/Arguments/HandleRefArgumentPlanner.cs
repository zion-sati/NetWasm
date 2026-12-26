// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;

internal sealed class HandleRefArgumentPlanner(NativeMarshallingMembers members) : INativeArgumentPlanner
{
    private readonly NativeMarshallingMembers _members = members ?? throw new ArgumentNullException(nameof(members));

    public NativeArgumentStreams? Plan(NativeArgumentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return request.Type.FullName == NativeMarshallingMembers.HandleRefName
            ? HandleRefArgumentMarshaller.Plan(request.Argument, _members)
            : null;
    }
}
