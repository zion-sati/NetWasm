// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Immutable;
using System.IO;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>Reads a method's exception groups from the words its unit's record keeps.</summary>
internal static class UnitExceptionGroupReader
{
    internal static ImmutableArray<UnitExceptionGroup> Read(ReadOnlySpan<byte> section)
    {
        var words = section.Length / 4;
        var groups = ImmutableArray.CreateBuilder<UnitExceptionGroup>();
        var at = 0;
        while (at < words)
        {
            if (at + 5 > words) throw new InvalidDataException("A unit's exception groups are corrupt.");
            var clauses = Word(section, at + 4);
            if (clauses < 0 || at + 5 + clauses > words) throw new InvalidDataException("A unit's exception groups are corrupt.");
            var regions = ImmutableArray.CreateBuilder<int>(clauses);
            for (var clause = 0; clause < clauses; clause++) regions.Add(Word(section, at + 5 + clause));
            groups.Add(new(Word(section, at), Word(section, at + 1), Word(section, at + 2), Word(section, at + 3),
                regions.MoveToImmutable()));
            at += 5 + clauses;
        }
        return groups.ToImmutable();
    }

    private static int Word(ReadOnlySpan<byte> words, int index) => BinaryPrimitives.ReadInt32LittleEndian(words[(index * 4)..]);
}
