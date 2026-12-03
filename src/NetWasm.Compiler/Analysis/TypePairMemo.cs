// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Threading;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

/// <summary>
/// A concurrent memo of one byte per ordered pair of types, compact enough for the hundred million pairs a large
/// program's classification asks: as a ConcurrentDictionary keyed by the two type identities it took 7.4 GB of an
/// 11.6 GB heap on Devolutions' SampleApp (about 70 bytes per pair for a three-bit answer). Each type gets a dense
/// number once (TypeNumbering), which the identity keeps so a lookup needs no table. Each second type of a pair has a row: an
/// open-addressed table of the first types' numbers and their bytes, about seven bytes a pair. Callers ask one target
/// about many candidates (a site's declared type, a bound, a cast), so its row stays in cache while they do; with one
/// table of every pair, nearly every lookup missed the cache, which took 76 of the 105 s the sole allocated type
/// reducer spent on the issue-253 three-app at Oz. Reads take no lock: a row publishes a table only once it is filled,
/// and a slot's value is written before its key, so a reader that finds a key finds its value, and one holding an
/// older table at worst misses and computes the answer again. Writes lock their row's stripe.
/// </summary>
internal sealed class TypePairMemo
{
    private const int StripeBits = 8;
    private const int InitialRows = 1024;
    private const int InitialCapacityBits = 2;
    private readonly TypeNumbering _numbering;
    private readonly Lock[] _stripes = new Lock[1 << StripeBits];
    private readonly Lock _rowsGate = new();
    private Row?[] _rows = new Row?[InitialRows];

    // Memos over the same types share a numbering, or they overwrite each other's numbers on the identities.
    internal TypePairMemo(TypeNumbering? numbering = null)
    {
        _numbering = numbering ?? new TypeNumbering();
        for (var stripe = 0; stripe < _stripes.Length; stripe++) _stripes[stripe] = new();
    }

    // The pairs remembered.
    internal long Count
    {
        get
        {
            long count = 0;
            foreach (var row in Volatile.Read(ref _rows))
            {
                if (row is not null) count += Volatile.Read(ref row.Count);
            }
            return count;
        }
    }

    internal bool TryGet(CliTypeIdentity first, CliTypeIdentity second, out byte value)
    {
        value = 0;
        if (!_numbering.TryNumber(second, out var b) || !_numbering.TryNumber(first, out var a)) return false;
        var rows = Volatile.Read(ref _rows);
        if (b >= rows.Length || Volatile.Read(ref rows[b]) is not { } row) return false;
        var table = Volatile.Read(ref row.Table);
        for (var slot = SlotOf(a, table); ; slot = (slot + 1) & table.Mask)
        {
            var found = Volatile.Read(ref table.Keys[slot]);
            if (found == a)
            {
                value = table.Values[slot];
                return true;
            }
            if (found == 0) return false;
        }
    }

    // Remembers a pair's byte; a pair already remembered keeps its first byte, as every answer for a pair is the same.
    internal void Add(CliTypeIdentity first, CliTypeIdentity second, byte value)
    {
        var a = _numbering.Number(first);
        var b = _numbering.Number(second);
        var row = RowOf(b);
        lock (_stripes[b & ((1 << StripeBits) - 1)])
        {
            var table = row.Table;
            if ((row.Count + 1) * 4L > table.Keys.Length * 3L)
            {
                table = Grown(table);
                Volatile.Write(ref row.Table, table);
            }
            var slot = SlotOf(a, table);
            for (; table.Keys[slot] != 0; slot = (slot + 1) & table.Mask)
            {
                if (table.Keys[slot] == a) return;
            }
            table.Values[slot] = value;
            Volatile.Write(ref table.Keys[slot], a);
            Volatile.Write(ref row.Count, row.Count + 1);
        }
    }

    // The second type's row, made the first time a pair with it is remembered. Rows are made and the list of them grown
    // under one gate, so a number has one row; a reader holding an older list at worst misses.
    private Row RowOf(int number)
    {
        var rows = Volatile.Read(ref _rows);
        if (number < rows.Length && Volatile.Read(ref rows[number]) is { } known) return known;
        lock (_rowsGate)
        {
            rows = _rows;
            if (number >= rows.Length)
            {
                var grown = new Row?[Math.Max(rows.Length * 2, number + 1)];
                Array.Copy(rows, grown, rows.Length);
                rows = grown;
                Volatile.Write(ref _rows, rows);
            }
            if (rows[number] is { } row) return row;
            row = new Row();
            Volatile.Write(ref rows[number], row);
            return row;
        }
    }

    // Fibonacci hashing: the product's high bits pick the slot. Numbers start at 1, so a zero key is an empty slot.
    private static int SlotOf(int number, Table table) => (int)(unchecked((uint)number * 0x9E3779B9u) >> table.Shift);

    // A table twice the size holding every pair, filled before any reader can see it.
    private static Table Grown(Table table)
    {
        var grown = new Table(table.Bits + 1);
        for (var slot = 0; slot < table.Keys.Length; slot++)
        {
            var key = table.Keys[slot];
            if (key == 0) continue;
            var at = SlotOf(key, grown);
            while (grown.Keys[at] != 0) at = (at + 1) & grown.Mask;
            grown.Keys[at] = key;
            grown.Values[at] = table.Values[slot];
        }
        return grown;
    }

    private sealed class Row
    {
        internal Table Table = new(InitialCapacityBits);
        internal int Count;
    }

    private sealed class Table(int bits)
    {
        internal readonly int Bits = bits;
        internal readonly int[] Keys = new int[1 << bits];
        internal readonly byte[] Values = new byte[1 << bits];
        internal int Mask => Keys.Length - 1;
        internal int Shift => 32 - Bits;
    }
}
