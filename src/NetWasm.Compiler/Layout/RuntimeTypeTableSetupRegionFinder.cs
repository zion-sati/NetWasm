// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

// The runtime decodes the type table (RuntimeTypeTableEncoder) once. A program that asks no type a question never reads it
// again. One that does reads it in place (CoreLib's RuntimeTypeTable), but not the default base types, nor the sections
// from the layouts to the explicit base types, nor, unless it lists interfaces, the extra assignable types.
internal sealed class RuntimeTypeTableSetupRegionFinder : IRuntimeTypeTableSetupRegionFinder
{
    private const int DefaultBases = 5;
    private const int TypeRecords = 6;
    private const int LayoutCount = 9;
    private const int Layouts = 10;
    private const int AssignableTypes = 16;
    private const int AssemblyTable = 20;
    // The sections that may follow the assignable types, which a table without them gives as 0.
    private static readonly ImmutableArray<int> LaterSections = [7, 17, 19];

    public ImmutableArray<MemoryRegion> Find(int address, ImmutableArray<byte> table, bool readsFacts, bool readsInterfaces)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(address);
        if (table.IsDefault)
        {
            throw new ArgumentException("The type table must be initialized.", nameof(table));
        }
        if (!readsFacts)
        {
            return [new(address, table.Length)];
        }
        var firstReadField = readsInterfaces ? AssignableTypes : AssignableTypes + 1;
        ImmutableArray<MemoryRegion> regions =
        [
            Fields(DefaultBases, DefaultBases + 1),
            Fields(LayoutCount, firstReadField),
            Bits(Header(DefaultBases), Header(TypeRecords)),
            Bits(Header(Layouts), readsInterfaces ? Header(AssignableTypes) : EndOfAssignableTypes()),
        ];
        return [.. regions.Where(region => region.Size > 0)];

        long Header(int field) => BinaryPrimitives.ReadUInt32LittleEndian(table.AsSpan()[(field * sizeof(uint))..]);

        MemoryRegion Fields(int first, int end) => new(address + first * sizeof(uint), (end - first) * sizeof(uint));

        // The whole bytes between two bit offsets: a byte at either end may hold a neighbour's bits.
        MemoryRegion Bits(long start, long end)
        {
            var first = (int)((start + 7) / 8);
            return new(address + first, (int)(end / 8) - first);
        }

        long EndOfAssignableTypes() => LaterSections.Select(Header)
            .Append(Header(AssemblyTable) * 8)
            .Where(offset => offset != 0)
            .Append(table.Length * 8L)
            .Min();
    }
}
