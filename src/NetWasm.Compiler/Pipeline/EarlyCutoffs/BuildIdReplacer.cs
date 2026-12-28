// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class BuildIdReplacer : IBuildIdReplacer
{
    public byte[]? Replace(byte[] module, BuildIdChange? change, int? descriptorAddress)
    {
        ArgumentNullException.ThrowIfNull(module);
        if (change is null || descriptorAddress is not { } descriptor) return module;
        var (from, to) = change;
        if (WasmCodePatcher.DataOffsets(module, (long)descriptor + SidecarDescriptor.BuildIdOffset, from.Length) is not { } offsets ||
            !offsets.Select(offset => module[offset]).SequenceEqual(from))
            return null;
        var renamed = (byte[])module.Clone();
        for (var index = 0; index < offsets.Length; index++) renamed[offsets[index]] = to[index];
        return renamed;
    }
}
