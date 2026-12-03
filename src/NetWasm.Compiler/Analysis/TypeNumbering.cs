// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Concurrent;
using System.Threading;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

/// <summary>
/// Dense numbers for type identities, from 1, which each identity keeps so a lookup needs no table. An identity has one
/// slot, named by the numbering that wrote it: memos that share a numbering (a compile's classifier and its receiver
/// flow) share the slot, while two numberings over the same identities overwrite each other's numbers, and each then
/// finds its own in its table instead. Equal identities get one number.
/// </summary>
internal sealed class TypeNumbering
{
    private static int s_lastNumbering;
    private readonly int _numbering = NextNumbering();
    private readonly ConcurrentDictionary<CliTypeIdentity, int> _numbers = new();
    private int _lastNumber;

    internal bool TryNumber(CliTypeIdentity type, out int number)
    {
        if (type.TryGetNumber(_numbering, out number)) return true;
        if (!_numbers.TryGetValue(type, out number)) return false;
        type.SetNumber(_numbering, number);
        return true;
    }

    internal int Number(CliTypeIdentity type)
    {
        if (TryNumber(type, out var number)) return number;
        number = _numbers.GetOrAdd(type, static (_, numbering) => Interlocked.Increment(ref numbering._lastNumber), this);
        type.SetNumber(_numbering, number);
        return number;
    }

    private static int NextNumbering()
    {
        // Zero names no numbering (an identity no numbering has numbered).
        int numbering;
        do numbering = Interlocked.Increment(ref s_lastNumbering);
        while (numbering == 0);
        return numbering;
    }
}
