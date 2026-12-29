// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class BuildIdReplacer : IBuildIdReplacer
{
    public bool Replace(byte[] module, BuildIdChange? change, int? descriptorAddress)
    {
        ArgumentNullException.ThrowIfNull(module);
        if (change is null || descriptorAddress is not { } descriptor) return true;
        var (from, to) = change;
        if (WasmCodeReader.DataOffsets(module, (long)descriptor + SidecarDescriptor.BuildIdOffset, from.Length) is not { } offsets ||
            !offsets.Select(offset => module[offset]).SequenceEqual(from))
            return false;
        for (var index = 0; index < offsets.Length; index++) module[offsets[index]] = to[index];
        return true;
    }
}
