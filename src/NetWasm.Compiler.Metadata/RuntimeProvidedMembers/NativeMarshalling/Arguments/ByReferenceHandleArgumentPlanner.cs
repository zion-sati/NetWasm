// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;

// A handle by reference, the last kind of reference type that passes by reference.
internal sealed class ByReferenceHandleArgumentPlanner(
    INativeHandleKindFinder handles,
    INativeHandleConstructorResolver constructors,
    NativeMarshallingMembers members) : INativeArgumentPlanner
{
    private readonly INativeHandleKindFinder _handles = handles ?? throw new ArgumentNullException(nameof(handles));
    private readonly INativeHandleConstructorResolver _constructors = constructors ?? throw new ArgumentNullException(nameof(constructors));
    private readonly NativeMarshallingMembers _members = members ?? throw new ArgumentNullException(nameof(members));

    public NativeArgumentStreams? Plan(NativeArgumentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Referent is not { IsValueType: false } type)
        {
            return null;
        }
        var kind = _handles.Find(type) ?? throw NativeInteropRejection.For(request.Method,
            "A by-reference native parameter of a reference type must be a string, a delegate, a SafeHandle or a CriticalHandle.");
        return ByReferenceHandleArgumentMarshaller.Plan(request.Argument, type, kind, request.GoesIn, request.ComesBack,
            request.ComesBack ? _constructors.Resolve(type, kind, "out", request.Method) : null, _members);
    }
}
