// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;

// A number passes as it is, so its [MarshalAs] can only restate its own type.
internal sealed class PrimitiveArgumentPlanner : INativeArgumentPlanner
{
    public NativeArgumentStreams? Plan(NativeArgumentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Type.Shape != CliTypeShape.Primitive)
        {
            return null;
        }
        if (NativeScalarMarshalling.Mismatch(request.Type, request.MarshalAs) is { } mismatch)
        {
            throw NativeInteropRejection.For(request.Method, mismatch);
        }
        // A string is another kind's, and an object no kind's.
        return request.Type.StackKind == CliValueKind.ManagedReference ? null : PassThroughArgumentMarshaller.Plan(request.Argument);
    }
}
