// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Symbols;

public interface ISymbolSidecarWriter
{
    SymbolSidecarArtifact Write(SymbolSidecarKind kind, string buildId, ImmutableArray<SymbolSidecarEntry> entries);
}

// The sidecar format, all little-endian: u32 magic "NWSY", u16 version, u16 kind, the build ID as 32 UTF-16 hex
// digits, u32 entry count, u32 strings per entry (4 for types, 1 for methods), then per entry in ID order an ID
// and per string an i32 character offset and an i32 character length (-1 for none), then the UTF-16 characters.
// UTF-16 is what a .NET string holds, so the program reads names without converting them, and repeated text
// compresses well.
//
// Methods, version 1: identical strings share one offset, from the start of the characters.
//
// Types, version 2: every page that reads a type's name downloads this file, and numbers that grow from entry to entry
// are most of its compressed size. So an ID is the step from the entry before, and an offset is from the start of the
// entry's own text, which follows the text of the entry before. The own text is mostly the full name, inside which the
// other names lie, and ends where the last of its strings does.
public sealed class SymbolSidecarWriter : ISymbolSidecarWriter
{
    public const uint Magic = 0x5953574E;
    public const ushort Version = 1;
    public const ushort TypeVersion = 2;
    public const int BuildIdLength = 32;
    public const int HeaderSize = 4 + 2 + 2 + BuildIdLength * sizeof(char) + 4 + 4;

    public SymbolSidecarArtifact Write(SymbolSidecarKind kind, string buildId, ImmutableArray<SymbolSidecarEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(buildId);
        if (buildId.Length != BuildIdLength)
            throw Invariant($"a symbols sidecar's build ID has {BuildIdLength} characters, not {buildId.Length}");
        if (entries.IsDefault)
            throw new ArgumentException("Symbols sidecar entries must be initialized.", nameof(entries));
        var stringsPerEntry = kind switch
        {
            SymbolSidecarKind.Type => 4,
            SymbolSidecarKind.Method => 1,
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        var ordered = entries.OrderBy(entry => entry.Id).ToArray();
        for (var index = 0; index < ordered.Length; index++)
        {
            if (ordered[index].Strings.Length != stringsPerEntry)
                throw Invariant($"symbols sidecar entry {ordered[index].Id} has {ordered[index].Strings.Length} strings");
            if (index > 0 && ordered[index].Id == ordered[index - 1].Id)
                throw Invariant($"symbols sidecar entry {ordered[index].Id} appears twice");
        }

        var entrySize = sizeof(int) + stringsPerEntry * sizeof(int) * 2;
        var bytes = new byte[HeaderSize + ordered.Length * entrySize];
        var span = bytes.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(span, Magic);
        BinaryPrimitives.WriteUInt16LittleEndian(span[4..], kind == SymbolSidecarKind.Type ? TypeVersion : Version);
        BinaryPrimitives.WriteUInt16LittleEndian(span[6..], (ushort)kind);
        Encoding.Unicode.GetBytes(buildId, span[8..]);
        var cursor = 8 + BuildIdLength * sizeof(char);
        BinaryPrimitives.WriteInt32LittleEndian(span[cursor..], ordered.Length);
        BinaryPrimitives.WriteInt32LittleEndian(span[(cursor + 4)..], stringsPerEntry);
        var characters = kind == SymbolSidecarKind.Type
            ? WriteTypes(span[HeaderSize..], ordered)
            : WriteMethods(span[HeaderSize..], ordered);
        return new(kind, [.. bytes, .. Encoding.Unicode.GetBytes(characters)]);
    }

    private static string WriteMethods(Span<byte> entries, SymbolSidecarEntry[] ordered)
    {
        var characters = new StringBuilder();
        var offsets = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var entry in ordered)
        {
            BinaryPrimitives.WriteInt32LittleEndian(entries, entry.Id);
            entries = entries[sizeof(int)..];
            foreach (var value in entry.Strings)
            {
                var offset = 0;
                if (value is not null && !offsets.TryGetValue(value, out offset))
                {
                    offset = characters.Length;
                    offsets.Add(value, offset);
                    characters.Append(value);
                }
                entries = WriteString(entries, offset, value);
            }
        }
        return characters.ToString();
    }

    private static string WriteTypes(Span<byte> entries, SymbolSidecarEntry[] ordered)
    {
        var characters = new StringBuilder();
        var previous = 0;
        foreach (var entry in ordered)
        {
            BinaryPrimitives.WriteInt32LittleEndian(entries, entry.Id - previous);
            entries = entries[sizeof(int)..];
            previous = entry.Id;
            var (name, @namespace, fullName, displayName) = (entry.Strings[0], entry.Strings[1], entry.Strings[2], entry.Strings[3]);
            var text = "";
            // The long names first, so that the short ones are found inside them.
            var fullNameAt = Place(fullName, ref text);
            var displayNameAt = Place(displayName, ref text);
            // A name is the last part of a full name.
            var nameAt = Place(name, ref text, fromEnd: true);
            var namespaceAt = Place(@namespace, ref text);
            entries = WriteString(entries, nameAt, name);
            entries = WriteString(entries, namespaceAt, @namespace);
            entries = WriteString(entries, fullNameAt, fullName);
            entries = WriteString(entries, displayNameAt, displayName);
            characters.Append(text);
        }
        return characters.ToString();
    }

    // Where a string is in the text, which gets it at its end if it has it nowhere. So the text ends where one of its
    // strings does, which is how a reader finds the next entry's.
    private static int Place(string? value, ref string text, bool fromEnd = false)
    {
        if (value is null) return 0;
        var found = fromEnd ? text.LastIndexOf(value, StringComparison.Ordinal) : text.IndexOf(value, StringComparison.Ordinal);
        if (found >= 0) return found;
        text += value;
        return text.Length - value.Length;
    }

    // Writes where a string is, and gives the room after it.
    private static Span<byte> WriteString(Span<byte> entries, int offset, string? value)
    {
        BinaryPrimitives.WriteInt32LittleEndian(entries, offset);
        BinaryPrimitives.WriteInt32LittleEndian(entries[sizeof(int)..], value?.Length ?? -1);
        return entries[(sizeof(int) * 2)..];
    }

    private static CompilerException Invariant(string message) =>
        new(new CompilerDiagnostic(DiagnosticCode.RuntimeContract, message));
}
