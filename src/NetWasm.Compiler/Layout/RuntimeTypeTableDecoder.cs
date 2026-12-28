// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Layout;

/// <summary>
/// Reads the table RuntimeTypeTableEncoder describes, so that an edit can add types to the one a module has. A type comes
/// back with the assignable types its table lists, which are those its base types do not give it, and its table's
/// attributes: the encoder leaves out the same again.
/// </summary>
internal sealed class RuntimeTypeTableDecoder : IRuntimeTypeTableDecoder
{
    public RuntimeTypeTableRequest Decode(ReadOnlySpan<byte> table, RuntimeTypeTableForm form)
    {
        ArgumentNullException.ThrowIfNull(form);
        var header = new uint[RuntimeTypeTableEncoder.HeaderFields];
        for (var field = 0; field < header.Length; field++) header[field] = BinaryPrimitives.ReadUInt32LittleEndian(table[(field * sizeof(uint))..]);
        if (header[0] != RuntimeTypeTableEncoder.Format) throw new ArgumentException($"The type table has format {header[0]}.", nameof(table));
        var capacity = checked((int)header[1]);
        var (idBits, shapeIndexBits, flagIndexBits, layoutIndexBits, shapeBits) = Widths(header[2]);
        var (assignableCountBits, genericCountBits, rankBits, sampleBits, definitionBits) = Widths(header[3]);
        var ranks = (long)rankBits * ((capacity + RuntimeTypeTableEncoder.RankBlockBits - 1) / RuntimeTypeTableEncoder.RankBlockBits);

        var shapeOf = Fields(table, header[6], capacity, shapeIndexBits);
        var attributeBits = shapeBits - flagIndexBits - layoutIndexBits - definitionBits;
        var shapes = Shapes(table, header[8], shapeOf.Max() + 1, [flagIndexBits, layoutIndexBits, definitionBits, attributeBits]);
        var words = Fields(table, RuntimeTypeTableEncoder.HeaderFields * 32L, (int)header[4], 32);
        var attributes = form.IncludeTypeAttributes
            ? Fields(table, RuntimeTypeTableEncoder.HeaderFields * 32L + words.Length * 32L, (int)shapes.Max(static shape => shape[3]) + 1, 32)
            : [0];
        var layouts = Layouts(table, header, form.ReferenceSize);
        var bases = Bases(table, header, idBits, capacity, words.Length, shapeOf, shapes);
        var assignable = Assignable(table, header[16], capacity, assignableCountBits, idBits, form.IncludeInterfaces);
        var generic = header[17] == 0 ? [] : GenericArguments(table, header, capacity, idBits, genericCountBits, sampleBits, ranks);
        var related = header[19] == 0 ? [] : Related(table, header[19], capacity, idBits, ranks);
        var (entryAssembly, highestAssembly, assemblies) = Assemblies(table, header[7], idBits, capacity);

        var entries = ImmutableArray.CreateBuilder<RuntimeTypeTableEntry>();
        for (var id = 1; id < capacity; id++)
        {
            if (shapeOf[id] == 0) continue;
            var shape = shapes[(int)shapeOf[id]];
            var word = words[shape[0]];
            var layout = layouts[shape[1]];
            var (types, implemented) = assignable.GetValueOrDefault(id, ([], []));
            entries.Add(new(id, word & RuntimeTypeTableEncoder.DeclaredFlagMask, layout.ObjectSize, layout.ReferenceOffsets, bases[id], types)
            {
                HasFinalizer = (word & RuntimeTypeTableEncoder.FinalizerFlag) != 0,
                Value = (word & RuntimeTypeTableEncoder.ValueLayoutFlag) != 0 ? layout.Value : null,
                GenericArgumentTypeIds = generic.GetValueOrDefault(id, []),
                RelatedTypeId = related.GetValueOrDefault(id),
                GenericDefinitionTypeId = (int)shape[2],
                AssemblyIndex = assemblies[id],
                TypeAttributes = (int)attributes[shape[3]],
                ImplementedInterfaceTypeIds = implemented,
            });
        }
        return new(entries.ToImmutable(), form.ReferenceSize, header[17] != 0, header[19] != 0, definitionBits != 0)
        {
            Capacity = capacity,
            SectionMultiple = form.SectionMultiple,
            IncludeAssemblies = header[7] != 0,
            EntryAssemblyIndex = entryAssembly,
            HighestAssemblyIndex = highestAssembly,
            AssemblyTable = header[20] == 0 ? [] : [.. table[(int)header[20]..]],
            IncludeTypeAttributes = form.IncludeTypeAttributes,
            IncludeInterfaces = form.IncludeInterfaces,
        };
    }

    private static (int, int, int, int, int) Widths(uint field) =>
        ((int)(field & 63), (int)(field >> 6 & 63), (int)(field >> 12 & 63), (int)(field >> 18 & 63), (int)(field >> 24));

    private static uint[] Fields(ReadOnlySpan<byte> table, long start, int count, int width)
    {
        var reader = new RuntimeTypeTableBitReader(table, start);
        var fields = new uint[count];
        for (var index = 0; index < count; index++) fields[index] = reader.Read(width);
        return fields;
    }

    private static uint[][] Shapes(ReadOnlySpan<byte> table, long start, uint count, int[] widths)
    {
        var reader = new RuntimeTypeTableBitReader(table, start);
        var shapes = new uint[count][];
        for (var index = 0; index < count; index++)
        {
            shapes[index] = new uint[widths.Length];
            for (var part = 0; part < widths.Length; part++) shapes[index][part] = reader.Read(widths[part]);
        }
        return shapes;
    }

    private static (int ObjectSize, ImmutableArray<int> ReferenceOffsets, RuntimeValueLayout Value)[] Layouts(ReadOnlySpan<byte> table, uint[] header, int referenceSize)
    {
        var (sizeBits, bitmapIndexBits, payloadBits, _, _) = Widths(header[11]);
        var (poolOffsetBits, lengthBits, _, _, _) = Widths(header[14]);
        var bitmaps = new ImmutableArray<int>[header[12] + 1];
        bitmaps[0] = [];
        var pool = new RuntimeTypeTableBitReader(table, header[13]);
        // Each bitmap follows the one before.
        pool.Skip((long)poolOffsetBits * header[12]);
        for (var bitmap = 1; bitmap < bitmaps.Length; bitmap++)
        {
            var offsets = ImmutableArray.CreateBuilder<int>();
            var length = pool.Read(lengthBits);
            for (var slot = 0; slot < length; slot++)
            {
                if (pool.Read(1) != 0) offsets.Add(slot * referenceSize);
            }
            bitmaps[bitmap] = offsets.ToImmutable();
        }
        var reader = new RuntimeTypeTableBitReader(table, header[10]);
        var layouts = new (int, ImmutableArray<int>, RuntimeValueLayout)[header[9]];
        for (var index = 0; index < layouts.Length; index++)
        {
            var (size, references) = ((int)reader.Read(sizeBits), bitmaps[reader.Read(bitmapIndexBits)]);
            var (valueSize, payload) = ((int)reader.Read(sizeBits), (int)reader.Read(payloadBits));
            layouts[index] = (size, references, new(valueSize, payload, bitmaps[reader.Read(bitmapIndexBits)]));
        }
        return layouts;
    }

    private static int[] Bases(ReadOnlySpan<byte> table, uint[] header, int idBits, int capacity, int words, uint[] shapeOf, uint[][] shapes)
    {
        var defaults = Fields(table, header[5], words, idBits);
        var bases = shapeOf.Select(shape => (int)defaults[shapes[shape][0]]).ToArray();
        var reader = new RuntimeTypeTableBitReader(table, header[15]);
        foreach (var id in Marked(ref reader, capacity)) bases[id] = (int)reader.Read(idBits);
        return bases;
    }

    // The types of a section's presence bits, which end where the reader is left.
    private static List<int> Marked(ref RuntimeTypeTableBitReader reader, int capacity)
    {
        var marked = new List<int>();
        for (var id = 0; id < capacity; id++)
        {
            if (reader.Read(1) != 0) marked.Add(id);
        }
        return marked;
    }

    private static Dictionary<int, (ImmutableArray<int> Types, ImmutableArray<int> Implemented)> Assignable(
        ReadOnlySpan<byte> table, long start, int capacity, int countBits, int idBits, bool includeInterfaces)
    {
        var reader = new RuntimeTypeTableBitReader(table, start);
        var marked = Marked(ref reader, capacity);
        var lists = new Dictionary<int, (ImmutableArray<int> Types, ImmutableArray<int> Implemented)>(marked.Count);
        foreach (var id in marked) lists.Add(id, (List(ref reader, (int)reader.Read(countBits), idBits, []), []));
        if (!includeInterfaces) return lists;
        foreach (var id in marked)
        {
            var implemented = ImmutableArray.CreateBuilder<int>();
            foreach (var type in lists[id].Types)
            {
                if (reader.Read(1) != 0) implemented.Add(type);
            }
            lists[id] = (lists[id].Types, implemented.ToImmutable());
        }
        return lists;
    }

    private static Dictionary<int, ImmutableArray<int>> GenericArguments(
        ReadOnlySpan<byte> table, uint[] header, int capacity, int idBits, int countBits, int sampleBits, long ranks)
    {
        var reader = new RuntimeTypeTableBitReader(table, header[17]);
        var (ids, valueBits) = Ids(ref reader, idBits);
        var marked = Marked(ref reader, capacity);
        const int Interval = RuntimeTypeTableEncoder.ListSampleInterval;
        reader.Skip(ranks + (long)sampleBits * ((header[18] + Interval - 1) / Interval));
        var lists = new Dictionary<int, ImmutableArray<int>>(marked.Count);
        foreach (var id in marked) lists.Add(id, List(ref reader, (int)reader.Read(countBits), valueBits, ids));
        return lists;
    }

    private static Dictionary<int, int> Related(ReadOnlySpan<byte> table, long start, int capacity, int idBits, long ranks)
    {
        var reader = new RuntimeTypeTableBitReader(table, start);
        var (ids, valueBits) = Ids(ref reader, idBits);
        var marked = Marked(ref reader, capacity);
        reader.Skip(ranks);
        var related = new Dictionary<int, int>(marked.Count);
        foreach (var id in marked) related.Add(id, List(ref reader, 1, valueBits, ids)[0]);
        return related;
    }

    // A section's dictionary of type IDs, and the width of the values that follow.
    private static (uint[] Ids, int ValueBits) Ids(ref RuntimeTypeTableBitReader reader, int idBits)
    {
        var ids = new uint[reader.Read(idBits + 1)];
        for (var index = 0; index < ids.Length; index++) ids[index] = reader.Read(idBits);
        return (ids, ids.Length == 0 ? idBits : RuntimeTypeTableBitWriter.Width(ids.Length - 1));
    }

    private static ImmutableArray<int> List(ref RuntimeTypeTableBitReader reader, int count, int width, uint[] ids)
    {
        var list = ImmutableArray.CreateBuilder<int>(count);
        for (var index = 0; index < count; index++)
        {
            var value = reader.Read(width);
            list.Add((int)(ids.Length == 0 ? value : ids[value]));
        }
        return list.MoveToImmutable();
    }

    // Each run reaches up to the next one's first type. The highest index is the highest the width holds, which gives the width again.
    private static (int Entry, int Highest, int[] OfType) Assemblies(ReadOnlySpan<byte> table, uint start, int idBits, int capacity)
    {
        var assemblies = new int[capacity];
        if (start == 0) return (0, 0, assemblies);
        var reader = new RuntimeTypeTableBitReader(table, start);
        var width = (int)reader.Read(6);
        var entry = (int)reader.Read(width);
        var runs = reader.Read(idBits + 1);
        for (var run = 0; run < runs; run++)
        {
            var (first, assembly) = ((int)reader.Read(idBits), (int)reader.Read(width));
            assemblies.AsSpan(first).Fill(assembly);
        }
        return (entry, (int)((1L << width) - 1), assemblies);
    }
}
