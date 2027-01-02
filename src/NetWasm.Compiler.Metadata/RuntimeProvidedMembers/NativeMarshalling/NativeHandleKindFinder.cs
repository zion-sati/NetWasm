// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

internal sealed class NativeHandleKindFinder(IBaseTypeIdentityResolver baseTypes) : INativeHandleKindFinder
{
    private readonly IBaseTypeIdentityResolver _baseTypes = baseTypes ?? throw new ArgumentNullException(nameof(baseTypes));

    public HandleKind? Find(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (type.Shape is not (CliTypeShape.Named or CliTypeShape.GenericInstantiation) || type.IsValueType)
        {
            return null;
        }
        for (CliTypeIdentity? current = type; current is not null; current = _baseTypes.GetBaseTypeIdentity(current))
        {
            switch (current.FullName)
            {
                case NativeMarshallingMembers.SafeHandleName:
                    return HandleKind.Safe;
                case NativeMarshallingMembers.CriticalHandleName:
                    return HandleKind.Critical;
            }
        }
        return null;
    }
}
