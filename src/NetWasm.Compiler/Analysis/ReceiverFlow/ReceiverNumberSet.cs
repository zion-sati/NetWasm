// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Numerics;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

/// <summary>
/// The receiver types a dispatched call dispatched for, by their numbers in the call's target list. A call whose
/// receiver the analysis does not follow dispatches for every receiver of its list within its bound, so the calls of
/// one list each hold most of the list: a set of the types themselves cost each of them an entry per receiver.
/// </summary>
/// <remarks>
/// A few numbers are a hash set; once a bit per number up to the highest is smaller than that, they are bits.
/// </remarks>
internal sealed class ReceiverNumberSet
{
    // What a hash set of numbers spends on one, in bits: an entry and a bucket.
    private const int BitsPerListedNumber = 128;

    private HashSet<int>? _listed;
    private ulong[]? _bits;
    private int _highest = -1;

    public int Count { get; private set; }

    internal bool Contains(int number)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(number);
        if (_bits is { } bits) return number >> 6 < bits.Length && (bits[number >> 6] & (1UL << number)) != 0;
        return _listed is { } listed && listed.Contains(number);
    }

    // Whether the set gained the number.
    internal bool Add(int number)
    {
        if (Contains(number)) return false;
        Count++;
        _highest = Math.Max(_highest, number);
        if (_bits is null && (long)Count * BitsPerListedNumber <= _highest) (_listed ??= []).Add(number);
        else Set(number);
        return true;
    }

    // The numbers, in no particular order.
    internal IEnumerable<int> Numbers()
    {
        if (_bits is not { } bits)
        {
            foreach (var number in _listed ?? []) yield return number;
            yield break;
        }
        for (var word = 0; word < bits.Length; word++)
        {
            for (var rest = bits[word]; rest != 0; rest &= rest - 1)
                yield return (word << 6) + BitOperations.TrailingZeroCount(rest);
        }
    }

    private void Set(int number)
    {
        if (_bits is null)
        {
            _bits = new ulong[(_highest >> 6) + 1];
            foreach (var listed in _listed ?? []) _bits[listed >> 6] |= 1UL << listed;
            _listed = null;
        }
        // Receivers are numbered as the list gains them: half as many again saves a resize for each of the next ones.
        if (number >> 6 >= _bits.Length)
        {
            Array.Resize(ref _bits, Math.Max((number >> 6) + 1, _bits.Length + (_bits.Length >> 1)));
        }
        _bits[number >> 6] |= 1UL << number;
    }
}
