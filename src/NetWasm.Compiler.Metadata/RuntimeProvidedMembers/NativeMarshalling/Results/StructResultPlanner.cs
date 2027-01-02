// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Results;

// A struct result the declaration lowered: the native function returns its single scalar, or nothing when it writes the
// result through its leading pointer.
internal sealed class StructResultPlanner(INativeStructCopierResolver copiers) : INativeResultPlanner
{
    private readonly INativeStructCopierResolver _copiers = copiers ?? throw new ArgumentNullException(nameof(copiers));

    public NativeResultStreams? Plan(NativeResultRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return !NativeMarshallingStubSignature.IsStruct(request.Type) || !request.ThroughPointer && request.Native.Equals(request.Type)
            ? null
            : StructResultMarshaller.Plan(request.Type, _copiers.Resolve(request.Type, request.Attributes, request.Method),
                request.ThroughPointer ? null : request.Native);
    }
}
