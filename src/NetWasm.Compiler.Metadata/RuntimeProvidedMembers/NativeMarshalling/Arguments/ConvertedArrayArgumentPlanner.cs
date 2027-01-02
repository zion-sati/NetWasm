// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;

// An array of bool, char or string elements.
internal sealed class ConvertedArrayArgumentPlanner(INativeArrayMethodResolver methods) : INativeArgumentPlanner
{
    private readonly INativeArrayMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public NativeArgumentStreams? Plan(NativeArgumentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var element = request.Type.ElementType!.Unmodified();

        return NativeArrayMarshalling.Converts(element)
            ? ConvertedArrayArgumentMarshaller.Plan(request.Argument, _methods.Resolve(element,
                NativeArrayMarshalling.Form(element, request.ArrayElement, request.Attributes) ??
                throw NativeInteropRejection.For(request.Method, NativeArrayMarshalling.Mismatch(element))), request.GoesIn, request.IsOut)
            : null;
    }
}
