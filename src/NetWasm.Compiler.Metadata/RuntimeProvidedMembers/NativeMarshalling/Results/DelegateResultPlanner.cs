// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Results;

internal sealed class DelegateResultPlanner(INativeDelegateTypeFinder delegates, NativeMarshallingMembers members)
    : INativeResultPlanner
{
    private readonly INativeDelegateTypeFinder _delegates = delegates ?? throw new ArgumentNullException(nameof(delegates));
    private readonly NativeMarshallingMembers _members = members ?? throw new ArgumentNullException(nameof(members));

    public NativeResultStreams? Plan(NativeResultRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return _delegates.Find(request.Type) is not null ? DelegateResultMarshaller.Plan(request.Type, _members) : null;
    }
}
