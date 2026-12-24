// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Results;

// A handle, the last kind of reference type that returns.
internal sealed class HandleResultPlanner(
    INativeHandleKindFinder handles,
    INativeHandleConstructorResolver constructors,
    NativeMarshallingMembers members) : INativeResultPlanner
{
    private readonly INativeHandleKindFinder _handles = handles ?? throw new ArgumentNullException(nameof(handles));
    private readonly INativeHandleConstructorResolver _constructors = constructors ?? throw new ArgumentNullException(nameof(constructors));
    private readonly NativeMarshallingMembers _members = members ?? throw new ArgumentNullException(nameof(members));

    public NativeResultStreams? Plan(NativeResultRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var kind = _handles.Find(request.Type) ?? throw NativeInteropRejection.For(request.Method,
            "A native result of a reference type must be a string, a delegate, a SafeHandle or a CriticalHandle.");
        return HandleResultMarshaller.Plan(request.Type, _constructors.Resolve(request.Type, kind, "result", request.Method),
            _members.HandleFields.For(kind));
    }
}
