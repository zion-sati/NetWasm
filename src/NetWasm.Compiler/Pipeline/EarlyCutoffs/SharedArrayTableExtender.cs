// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class SharedArrayTableExtender(ISharedArrayTargetReader targets) : ISharedArrayTableExtender
{
    private readonly ISharedArrayTargetReader _targets = targets ?? throw new ArgumentNullException(nameof(targets));

    public byte[]? Extend(ReadOnlySpan<byte> table, IEnumerable<AppendedType> types, ProgramNumbers numbers)
    {
        ArgumentNullException.ThrowIfNull(types);
        ArgumentNullException.ThrowIfNull(numbers);
        var added = new List<int>();
        foreach (var type in types)
        {
            if (_targets.Read(type.Identity) is not { Shape: < SharedArrayTargetDataBuilder.ShapeCount } target) continue;
            // The program makes none of that shape, or has no object of an element that converts.
            var shared = BinaryPrimitives.ReadInt32LittleEndian(table[(target.Shape * sizeof(int))..]);
            if (shared == 0 || !numbers.Types.TryGetValue(target.Element.CanonicalName, out var element)) continue;
            added.AddRange([type.TypeId, shared, element.TypeId]);
        }
        if (added.Count == 0) return null;
        var extended = new byte[table.Length + added.Count * sizeof(int)];
        table.CopyTo(extended);
        for (var at = 0; at < added.Count; at++) BinaryPrimitives.WriteInt32LittleEndian(extended.AsSpan(table.Length + at * sizeof(int)), added[at]);
        return extended;
    }
}
