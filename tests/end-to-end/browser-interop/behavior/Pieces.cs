// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

#if HOST_BEHAVIOR_SERVICES
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices.JavaScript;
using System.Threading.Tasks;
using NetWasm.Splitting;

// Only the pieces use this.
public sealed class Tally
{
    private readonly SortedDictionary<string, int> _counts = new(StringComparer.Ordinal);

    public string Count(string words)
    {
        if (words.Length == 0) throw new InvalidOperationException("nothing to count");
        foreach (var word in words.Split(' ')) _counts[word] = _counts.GetValueOrDefault(word) + 1;
        return string.Join(',', _counts);
    }
}

public static class Pieces
{
    [JSExport("countInPiece")]
    public static Task<string> Count(string words) => LazyModule.LoadAsync("tally", () => new Tally().Count(words));

    // What the main module catches, from the piece or from its load.
    [JSExport("failInPiece")]
    public static async Task<string> Fail()
    {
        try
        {
            return await Count("");
        }
        catch (Exception exception)
        {
            return $"{exception.GetType().Name}: {exception.Message}";
        }
    }
}
#endif
