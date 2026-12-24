// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.NativeStructs;

// As desktop .NET's runtime marshalling lays structures out on Unix: as a stub's struct, and also a formatted class (a
// sequential or explicit class, its base classes' fields first), string fields (LPStr, LPUTF8Str, LPWStr, the CharSet's
// default, ByValTStr), delegate fields and ByValArray arrays.
internal sealed class NativeStructurePlanner : INativeStructurePlanner
{
    private readonly INativeStructTypePlanner _types;

    public NativeStructurePlanner(
        INativeStructTypePlanner types)
    {
        _types = types ?? throw new ArgumentNullException(nameof(types));
    }

    public NativeStructurePlan Plan(CliTypeIdentity type, int pointerSize)
    {
        ArgumentNullException.ThrowIfNull(type);
        var pass = new NativeStructPass(pointerSize, structure: true);
        var layout = _types.Plan(type, pass);
        return new(layout, layout is null && pass.Rejected) { InvalidBase = layout is null && pass.InvalidBase };
    }
}
