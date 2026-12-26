// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;

// An array passes itself, pinned, when native code reads its elements as they are, and otherwise a converted copy. Each of
// the planners knows one kind of element.
internal sealed class ArrayArgumentPlanner(ImmutableArray<INativeArgumentPlanner> elements) : INativeArgumentPlanner
{
    public NativeArgumentStreams? Plan(NativeArgumentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Type.Shape == CliTypeShape.Array)
        {
            throw NativeInteropRejection.For(request.Method, "A native array parameter must be a single-dimensional, zero-based array.");
        }
        if (request.Type.Shape != CliTypeShape.SzArray)
        {
            return null;
        }
        if (request.MarshalAs is not (null or UnmanagedType.LPArray))
        {
            throw NativeInteropRejection.For(request.Method, NativeArrayMarshalling.ArrayMismatch);
        }
        foreach (var planner in elements)
        {
            if (planner.Plan(request) is { } streams)
            {
                return streams;
            }
        }
        throw NativeInteropRejection.For(request.Method, "A native array parameter's elements must be blittable, bool, char, strings, or " +
            "structs of such fields, without fixed arrays by [MarshalAs] or auto layout.");
    }
}
