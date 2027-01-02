// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

/// <summary>Leaves out the copies whose loop calls a short function that the other copies do not call.</summary>
/// <remarks>
/// A shared body calls such a function through a table, which takes about ten machine instructions more than a direct call. In a loop that does little else
/// that is more than a tenth of each turn: 11 to 17% for loops around a math function. What a turn runs is not known here, so the bytes of the loop and of the
/// function stand for it. The limit costs programs without such loops nothing, and a program with
/// 60 JSON types 3.5% of its size (0.1% compressed).
/// </remarks>
public sealed class WasmSharedCopySelector(IWasmLoopCallReader loopCalls) : IWasmSharedCopySelector
{
    internal const int ShortTurnBytes = 1024;

    private readonly IWasmLoopCallReader _loopCalls = loopCalls ?? throw new ArgumentNullException(nameof(loopCalls));

    public WasmSimilarFunctions Choose(byte[] coreModule, WasmSimilarFunctions functions, IReadOnlyList<int?> lengths)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentNullException.ThrowIfNull(lengths);
        var first = functions.Copies[0];
        var loops = _loopCalls.Read(coreModule, first.Body).ToDictionary(static call => call.Offset, static call => call.LoopLength);
        // The copies have the same loops, so the first one's stand for all.
        (int Place, int LoopLength)[] calls =
        [
            .. Enumerable.Range(0, first.Places.Count)
                .Where(place => loops.ContainsKey(first.Places[place].Offset) &&
                    functions.Copies.Any(copy => copy.Places[place].Value != first.Places[place].Value))
                .Select(place => (place, loops[first.Places[place].Offset])),
        ];
        if (calls.Length == 0) return functions;
        return functions with
        {
            Copies = [.. functions.Copies.Where(copy => !calls.Any(call =>
                lengths[(int)copy.Places[call.Place].Value] is { } length && call.LoopLength + length < ShortTurnBytes))],
        };
    }
}
