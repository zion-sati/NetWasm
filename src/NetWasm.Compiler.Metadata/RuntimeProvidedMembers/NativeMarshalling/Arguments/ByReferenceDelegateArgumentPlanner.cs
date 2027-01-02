// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;

internal sealed class ByReferenceDelegateArgumentPlanner(
    INativeDelegateTypeFinder delegates,
    INativeCallbackValidator callbacks,
    NativeMarshallingMembers members) : INativeArgumentPlanner
{
    private readonly INativeDelegateTypeFinder _delegates = delegates ?? throw new ArgumentNullException(nameof(delegates));
    private readonly INativeCallbackValidator _callbacks = callbacks ?? throw new ArgumentNullException(nameof(callbacks));
    private readonly NativeMarshallingMembers _members = members ?? throw new ArgumentNullException(nameof(members));

    public NativeArgumentStreams? Plan(NativeArgumentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Referent is not { IsValueType: false } type || _delegates.Find(type) is null)
        {
            return null;
        }
        // Native code calls only a delegate that goes in.
        if (request.GoesIn)
        {
            _callbacks.Validate(type, request.Method);
        }
        return DelegateArgumentMarshaller.PlanByReference(request.Argument, type, request.GoesIn, request.ComesBack, _members);
    }
}
