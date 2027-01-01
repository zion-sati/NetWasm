// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Layout;

/// <summary>
/// Adds types to a table a module has. It writes the table again as it is first: one that comes out otherwise holds
/// something the decoder does not know, and its program is compiled whole.
/// </summary>
internal sealed class RuntimeTypeTableExtender(IRuntimeTypeTableDecoder decoder, IRuntimeTypeTableEncoder encoder) : IRuntimeTypeTableExtender
{
    private readonly IRuntimeTypeTableDecoder _decoder = decoder ?? throw new ArgumentNullException(nameof(decoder));
    private readonly IRuntimeTypeTableEncoder _encoder = encoder ?? throw new ArgumentNullException(nameof(encoder));

    public ImmutableArray<byte>? Extend(ReadOnlySpan<byte> place, RuntimeTypeTableForm form, RuntimeTypeTableEdit edit)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(edit);
        var decoded = _decoder.Decode(place, form);
        // The assemblies' part is the last one and does not say how long it is. Zeros at its end are zeros of the place too.
        var described = decoded with { AssemblyTable = [.. decoded.AssemblyTable.AsSpan().TrimEnd((byte)0)] };
        var written = _encoder.Encode(described).AsSpan();
        if (!place.StartsWith(written) || place[written.Length..].ContainsAnyExcept((byte)0)) return null;
        if (edit.Added.Any(entry => entry.TypeId >= described.Capacity)) return null;
        var extended = _encoder.Encode(described with { Entries = [.. described.Entries.Select(entry => Converted(entry, edit)).Concat(edit.Added).Select(entry => Marked(entry, edit.Removed.Contains(entry.TypeId)))] });
        return extended.Length > place.Length ? null : extended;
    }

    // A program that can list a type's interfaces has every one that its types declare, so of these only an array's are to be listed.
    private static RuntimeTypeTableEntry Converted(RuntimeTypeTableEntry entry, RuntimeTypeTableEdit edit) => edit.Converted.TryGetValue(entry.TypeId, out var types)
        ? entry with
        {
            AssignableTypeIds = [.. entry.AssignableTypeIds.Union(types).Order()],
            ImplementedInterfaceTypeIds = [.. entry.ImplementedInterfaceTypeIds.Union(edit.Listed.GetValueOrDefault(entry.TypeId, [])).Order()],
        }
        : entry;

    private static RuntimeTypeTableEntry Marked(RuntimeTypeTableEntry entry, bool removed)
    {
        const uint mark = (uint)RuntimeTypeFactsFlags.Removed;
        // A generic parameter has one of the two flags.
        var marked = (entry.Flags & mark) == mark;
        return marked == removed ? entry : entry with { Flags = entry.Flags ^ mark };
    }
}
