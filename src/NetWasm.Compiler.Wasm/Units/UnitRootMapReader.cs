// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Immutable;
using System.IO;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>Reads a method's root map as <see cref="UnitRootMapWriter"/> wrote it.</summary>
internal static class UnitRootMapReader
{
    // The map written for the method, or null when an anchor's backing type cannot be named.
    public static MethodRootMap? Read(ReadOnlySpan<byte> bytes, EntityKey method, Func<string, CliTypeIdentity?> types)
    {
        ArgumentNullException.ThrowIfNull(types);
        var reader = new Reader(bytes);
        var slotCount = reader.Count();
        var slots = ImmutableDictionary.CreateBuilder<RootSource, int>();
        for (var index = 0; index < slotCount; index++)
        {
            var source = reader.Root();
            slots.Add(source, reader.Word());
        }
        var safepointCount = reader.Count();
        var safepoints = ImmutableDictionary.CreateBuilder<int, SafepointRootMap>();
        for (var index = 0; index < safepointCount; index++)
        {
            var offset = reader.Word();
            var ilOffset = reader.Word();
            var roots = reader.Roots();
            var constructorRoots = reader.Roots();
            safepoints.Add(offset, new(ilOffset, roots, constructorRoots) { Deferrable = reader.Roots(), IdleTargets = reader.Texts() });
        }
        var anchorCount = reader.Count();
        var anchors = ImmutableArray.CreateBuilder<StackStorageAnchor>(anchorCount);
        for (var index = 0; index < anchorCount; index++)
        {
            var location = new StackStorageLocation((StackStorageLocationKind)reader.Word(), reader.Word());
            if (types(reader.Text()) is not { } backing) return null;
            anchors.Add(new(location, backing));
        }
        var assignmentCount = reader.Count();
        var assignments = ImmutableDictionary.CreateBuilder<int, ImmutableArray<StackStorageAnchorAssignment>>();
        for (var index = 0; index < assignmentCount; index++)
        {
            var offset = reader.Word();
            var count = reader.Count();
            var list = ImmutableArray.CreateBuilder<StackStorageAnchorAssignment>(count);
            for (var item = 0; item < count; item++)
            {
                var kind = reader.Word();
                var anchor = reader.Word();
                var value = reader.Word();
                list.Add(kind switch
                {
                    0 => new StackStorageAnchorAssignment.Capture(anchor, value),
                    1 => new StackStorageAnchorAssignment.Copy(anchor, value),
                    2 => new StackStorageAnchorAssignment.Clear(anchor),
                    _ => throw new InvalidDataException("A unit's root map is corrupt."),
                });
            }
            assignments.Add(offset, list.MoveToImmutable());
        }
        var storeCount = reader.Count();
        var stores = ImmutableHashSet.CreateBuilder<int>();
        for (var index = 0; index < storeCount; index++) stores.Add(reader.Word());
        if (!reader.AtEnd) throw new InvalidDataException("A unit's root map is corrupt.");
        return new MethodRootMap(method, slots.ToImmutable(), safepoints.ToImmutable())
        {
            AnchorPlan = anchors.Count == 0 && assignments.Count == 0
                ? StackStorageAnchorPlan.Empty
                : new(anchors.MoveToImmutable(), assignments.ToImmutable()),
            UnrecordedStores = stores.ToImmutable(),
        };
    }

    private ref struct Reader(ReadOnlySpan<byte> bytes)
    {
        private readonly ReadOnlySpan<byte> _bytes = bytes;
        private int _at;

        public readonly bool AtEnd => _at == _bytes.Length;

        public int Word()
        {
            if (_at + 4 > _bytes.Length) throw new InvalidDataException("A unit's root map is corrupt.");
            var value = BinaryPrimitives.ReadInt32LittleEndian(_bytes[_at..]);
            _at += 4;
            return value;
        }

        public int Count()
        {
            var count = Word();
            return count >= 0 && count <= (_bytes.Length - _at) / 4 + 1
                ? count
                : throw new InvalidDataException("A unit's root map is corrupt.");
        }

        public RootSource Root() => new((RootSourceKind)Word(), Word(), Word());

        public ImmutableArray<RootSource> Roots()
        {
            var count = Count();
            var roots = ImmutableArray.CreateBuilder<RootSource>(count);
            for (var index = 0; index < count; index++) roots.Add(Root());
            return roots.MoveToImmutable();
        }

        public ImmutableHashSet<string> Texts()
        {
            var count = Count();
            var texts = ImmutableHashSet.CreateBuilder<string>();
            for (var index = 0; index < count; index++) texts.Add(Text());
            return texts.ToImmutable();
        }

        // A name's length counts its UTF-16 characters, two bytes each.
        public string Text()
        {
            var length = Word();
            if (length < 0 || _at + length * 2L > _bytes.Length) throw new InvalidDataException("A unit's root map is corrupt.");
            var text = System.Text.Encoding.Unicode.GetString(_bytes.Slice(_at, length * 2));
            _at += length * 2;
            return text;
        }
    }
}
