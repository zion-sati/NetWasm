// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.NativeStructs;

internal sealed class NativeStructLayoutPlanner : INativeStructLayoutPlanner
{
    private readonly INativeStructTypePlanner _types;

    public NativeStructLayoutPlanner(
        INativeStructTypePlanner types)
    {
        _types = types ?? throw new ArgumentNullException(nameof(types));
    }

    public NativeStructLayout? Plan(CliTypeIdentity type, int pointerSize)
    {
        ArgumentNullException.ThrowIfNull(type);
        return _types.Plan(type, new(pointerSize, structure: false));
    }
}
