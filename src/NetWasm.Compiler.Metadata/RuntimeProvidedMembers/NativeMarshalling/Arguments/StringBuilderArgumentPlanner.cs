// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;

// A StringBuilder goes both ways without [In] or [Out], by value too.
internal sealed class StringBuilderArgumentPlanner(
    INativeStringBuilderMethodResolver methods,
    NativeMarshallingMembers members) : INativeArgumentPlanner
{
    private readonly INativeStringBuilderMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly NativeMarshallingMembers _members = members ?? throw new ArgumentNullException(nameof(members));

    public NativeArgumentStreams? Plan(NativeArgumentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return NativeStringBuilderMarshalling.IsStringBuilder(request.Type)
            ? StringBuilderArgumentMarshaller.Plan(request.Argument, _methods.Resolve(
                NativeStringBuilderMarshalling.Form(request.MarshalAs, request.Attributes) ??
                throw NativeInteropRejection.For(request.Method, NativeStringBuilderMarshalling.Mismatch)), request.GoesIn,
                request.ComesBack, _members)
            : null;
    }
}
