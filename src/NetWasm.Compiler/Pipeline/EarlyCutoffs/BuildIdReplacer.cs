// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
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
        var at = module.AsSpan().IndexOf(from);
        if (at < 0 || module.AsSpan(at + 1).IndexOf(from) >= 0 ||
            WasmCodePatcher.DataOffset(module, (long)descriptor + SidecarDescriptor.BuildIdOffset, from.Length) != at)
            return null;
        var renamed = (byte[])module.Clone();
        to.CopyTo(renamed.AsSpan(at));
        return renamed;
    }
}
