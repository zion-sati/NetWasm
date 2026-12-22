// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

/// <summary>Reads the code a runtime descriptor names an enum's underlying integer type by.</summary>
internal sealed class EnumUnderlyingTypeCodeReader : IEnumUnderlyingTypeCodeReader
{
    public int Read(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type.CanonicalName switch
        {
            "primitive:i1" => 1,
            "primitive:u1" => 2,
            "primitive:i2" => 3,
            "primitive:u2" => 4,
            "primitive:i4" => 5,
            "primitive:u4" => 6,
            "primitive:i8" => 7,
            "primitive:u8" => 8,
            "primitive:char" => 9,
            _ => throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.UnsupportedMetadata,
                $"enum metadata has unsupported underlying type '{type.CanonicalName}'")),
        };
    }
}
