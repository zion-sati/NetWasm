// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>The decoded function indices of the compile before, where the bytes are the same: an edit that adds no function writes them again.</summary>
internal sealed class CarriedFunctionIndexReader(HeldCompileSlot slot, IKeptFunctionIndexReader decoder) : IKeptFunctionIndexReader
{
    private readonly HeldCompileSlot _slot = slot ?? throw new ArgumentNullException(nameof(slot));
    private readonly IKeptFunctionIndexReader _decoder = decoder ?? throw new ArgumentNullException(nameof(decoder));

    public UnitFunctionIndices Read(UnitKeptCompile kept)
    {
        ArgumentNullException.ThrowIfNull(kept);
        var bytes = kept.FunctionIndices;
        var decoded = _slot.Functions is { } held && bytes.AsSpan().SequenceEqual(held.Bytes) ? held.Decoded : _decoder.Read(kept);
        // With the bytes that the compile has anyway, so that the older ones can go.
        _slot.Functions = new(bytes, decoded);
        return decoded;
    }
}
