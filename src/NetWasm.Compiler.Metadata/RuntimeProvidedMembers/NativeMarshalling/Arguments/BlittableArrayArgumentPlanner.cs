// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;

// An array whose elements have the same layout in native code.
internal sealed class BlittableArrayArgumentPlanner(
    INativeBlittableTypeClassifier blittable,
    NativeMarshallingMembers members) : INativeArgumentPlanner
{
    private readonly INativeBlittableTypeClassifier _blittable = blittable ?? throw new ArgumentNullException(nameof(blittable));
    private readonly NativeMarshallingMembers _members = members ?? throw new ArgumentNullException(nameof(members));

    public NativeArgumentStreams? Plan(NativeArgumentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return _blittable.IsBlittable(request.Type.ElementType!.Unmodified())
            ? PinnedArrayArgumentMarshaller.Plan(request.Argument, _members)
            : null;
    }
}
