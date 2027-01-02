// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.HotReload;

// A module put together from ranges of the last one and from new bytes, and copied once, when all of it is known.
internal sealed class ModulePieces
{
    private readonly List<ReadOnlyMemory<byte>> _pieces = [];

    public long Length { get; private set; }

    public void Add(ReadOnlyMemory<byte> bytes)
    {
        _pieces.Add(bytes);
        Length += bytes.Length;
    }

    public void Unsigned(uint value)
    {
        var bytes = new WasmMergeSink();
        bytes.Unsigned(value);
        Add(bytes.ToArray());
    }

    public void Section(byte id, ModulePieces payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        Add(new[] { id });
        Unsigned(checked((uint)payload.Length));
        _pieces.AddRange(payload._pieces);
        Length += payload.Length;
    }

    public byte[] ToArray()
    {
        if (Length > Array.MaxLength) throw new InvalidOperationException("A patched module does not fit in one array.");
        var module = GC.AllocateUninitializedArray<byte>((int)Length);
        var at = 0;
        foreach (var piece in _pieces)
        {
            piece.Span.CopyTo(module.AsSpan(at));
            at += piece.Length;
        }
        return module;
    }
}
