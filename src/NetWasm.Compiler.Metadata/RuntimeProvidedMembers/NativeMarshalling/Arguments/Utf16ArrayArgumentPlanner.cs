// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;

// An array of UTF-16 characters, which native code reads as they are.
internal sealed class Utf16ArrayArgumentPlanner(NativeMarshallingMembers members) : INativeArgumentPlanner
{
    private readonly NativeMarshallingMembers _members = members ?? throw new ArgumentNullException(nameof(members));

    public NativeArgumentStreams? Plan(NativeArgumentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return NativeArrayMarshalling.IsUtf16Char(request.Type.ElementType!.Unmodified(), request.ArrayElement, request.Attributes)
            ? PinnedArrayArgumentMarshaller.Plan(request.Argument, _members)
            : null;
    }
}
