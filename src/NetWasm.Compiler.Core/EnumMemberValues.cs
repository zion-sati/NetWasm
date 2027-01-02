// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Core;

/// <summary>An enum member's value as code has it, which a load pushes. Metadata holds the bits cut to the underlying type's width.</summary>
public static class EnumMemberValues
{
    // Extended by its sign where the underlying type is signed. A 32-bit value has its bits in the low half.
    public static long Pushed(CliTypeIdentity underlyingType, ulong rawValue)
    {
        ArgumentNullException.ThrowIfNull(underlyingType);
        return underlyingType.CanonicalName switch
        {
            "primitive:i1" => unchecked((sbyte)rawValue),
            "primitive:i2" => unchecked((short)rawValue),
            _ => unchecked((long)rawValue),
        };
    }
}
