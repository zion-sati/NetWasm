// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;

// A handle by value, the last kind of reference type that passes by value.
internal sealed class HandleArgumentPlanner(INativeHandleKindFinder handles, NativeMarshallingMembers members)
    : INativeArgumentPlanner
{
    private readonly INativeHandleKindFinder _handles = handles ?? throw new ArgumentNullException(nameof(handles));
    private readonly NativeMarshallingMembers _members = members ?? throw new ArgumentNullException(nameof(members));

    public NativeArgumentStreams? Plan(NativeArgumentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Type.StackKind != CliValueKind.ManagedReference)
        {
            return null;
        }
        return _handles.Find(request.Type) switch
        {
            HandleKind.Safe => SafeHandleArgumentMarshaller.Plan(request.Argument, _members),
            HandleKind.Critical => CriticalHandleArgumentMarshaller.Plan(request.Argument, _members),
            _ => throw NativeInteropRejection.For(request.Method,
                "A native parameter of a reference type must be a string, a StringBuilder, a SafeHandle, a " +
                "CriticalHandle, an array or a delegate whose type is not generic; other classes need runtime marshalling."),
        };
    }
}
