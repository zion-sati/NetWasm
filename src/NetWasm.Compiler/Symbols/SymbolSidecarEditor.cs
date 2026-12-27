// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Symbols;

/// <summary>
/// Copies what stays and puts the new names after it, so the work follows the edit and not the program. A name no symbol has
/// any longer stays until such names take as much room as those in use: then the sidecar is written new.
/// </summary>
internal sealed class SymbolSidecarEditor(ISymbolSidecarReader reader, ISymbolSidecarWriter writer) : ISymbolSidecarEditor
{
    private const int NumberSize = sizeof(int);

    private readonly ISymbolSidecarReader _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    private readonly ISymbolSidecarWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));

    public byte[] Edit(byte[] sidecar, string buildId, ImmutableArray<WasmStackTraceSymbol> changed)
    {
        ArgumentNullException.ThrowIfNull(sidecar);
        ArgumentNullException.ThrowIfNull(buildId);
        var kept = new SymbolSidecarView(sidecar);
        var texts = new Dictionary<string, int>(StringComparer.Ordinal);
        var characters = kept.Characters.Length / sizeof(char);
        foreach (var symbol in changed)
            if (texts.TryAdd(symbol.Name, characters)) characters += symbol.Name.Length;
        var added = changed.Where(symbol => kept.Find(symbol.Id) < 0).ToArray();
        var (count, size) = (kept.Count + added.Length, kept.EntrySize);
        var entries = SymbolSidecarWriter.HeaderSize;
        var bytes = new byte[entries + count * size + characters * sizeof(char)];
        sidecar.AsSpan(0, entries).CopyTo(bytes);
        Encoding.Unicode.GetBytes(buildId, bytes.AsSpan(2 * NumberSize));
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(entries - 2 * NumberSize), count);
        // The entries that stay between the new ones, which keep the order of IDs.
        var (from, to) = (0, entries);
        foreach (var symbol in added)
        {
            to = CopyEntries(~kept.Find(symbol.Id));
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(to), symbol.Id);
            to += size;
        }
        to = CopyEntries(kept.Count);
        kept.Characters.CopyTo(bytes.AsSpan(to));
        to += kept.Characters.Length;
        foreach (var (text, at) in texts) Encoding.Unicode.GetBytes(text, bytes.AsSpan(entries + count * size + at * sizeof(char)));

        var edited = new SymbolSidecarView(bytes);
        foreach (var symbol in changed)
        {
            var entry = bytes.AsSpan(entries + edited.Find(symbol.Id) * size);
            BinaryPrimitives.WriteInt32LittleEndian(entry[NumberSize..], texts[symbol.Name]);
            BinaryPrimitives.WriteInt32LittleEndian(entry[(2 * NumberSize)..], symbol.Name.Length);
        }
        return changed.IsEmpty || characters <= 2 * InUse(edited) ? bytes : Written(bytes, buildId);

        int CopyEntries(int end)
        {
            kept.Entries[(from * size)..(end * size)].CopyTo(bytes.AsSpan(to));
            var next = to + (end - from) * size;
            from = end;
            return next;
        }
    }

    // Of the characters, those symbols name; text that symbols share counts for each.
    private static long InUse(SymbolSidecarView sidecar)
    {
        var characters = 0L;
        for (var entry = 0; entry < sidecar.Count; entry++) characters += sidecar.Length(entry);
        return characters;
    }

    private byte[] Written(byte[] sidecar, string buildId) => _writer.Write(SymbolSidecarKind.Method, buildId,
        [.. _reader.Read(sidecar).Select(static symbol => new SymbolSidecarEntry(symbol.Id, [symbol.Name]))]).Bytes;
}
