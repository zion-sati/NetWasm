// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Results;

// A number, pointer or struct returns as it is, so a number's [MarshalAs] can only restate its own type.
internal sealed class ValueResultPlanner : INativeResultPlanner
{
    public NativeResultStreams? Plan(NativeResultRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Type.Shape == CliTypeShape.Primitive &&
            NativeScalarMarshalling.Mismatch(request.Type, request.MarshalAs) is { } mismatch)
        {
            throw NativeInteropRejection.For(request.Method, mismatch);
        }
        if (request.Type.StackKind == CliValueKind.ManagedReference)
        {
            return null;
        }
        return request.Type.FullName == NativeMarshallingMembers.HandleRefName
            ? throw NativeInteropRejection.For(request.Method, "A HandleRef cannot be a native result.")
            : ValueResultMarshaller.Plan(request.Type);
    }
}
