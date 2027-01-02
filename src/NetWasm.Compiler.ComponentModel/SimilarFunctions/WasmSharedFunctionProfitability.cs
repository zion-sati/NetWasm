// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

/// <summary>Whether sharing one body makes the module enough smaller, also once it is compressed for the download.</summary>
/// <remarks>
/// A compressor already writes a copy of a function as a reference to the first one and the values that differ. What a
/// copy hands over to a shared body compresses badly: its callees and constants are the same values again, and its table
/// slots are new. So sharing a few small functions makes the module smaller and its download larger. Measured at Oz with
/// Brotli 11, sharing whatever makes the module smaller grew the download of small programs by 0.5 to 0.8%. These two
/// limits leave those programs unchanged, and keep the gain of programs with many copies: 10% of the download and 75% of the
/// module for 325 JSON types, 3% and 50% for collections of eight classes. A higher limit on either lost a part of it.
/// </remarks>
public sealed class WasmSharedFunctionProfitability : IWasmSharedFunctionProfitability
{
    internal const int MinimumCopies = 4;
    internal const int MinimumSavedBytes = 1024;

    // The most parameters engines take (the WebAssembly JavaScript interface's implementation limits).
    internal const int MaximumParameters = 1000;

    public bool Pays(WasmSharedFunction merged, uint functionCount)
    {
        ArgumentNullException.ThrowIfNull(merged);
        var copies = merged.Copied.Copies;
        return copies.Count >= MinimumCopies &&
            merged.ParameterCount + merged.AddedParameterCount <= MaximumParameters &&
            Saved(merged, functionCount) >= MinimumSavedBytes;
    }

    // The bytes the module loses. An index or a table slot is taken to be as long as the module's highest function index.
    private static long Saved(WasmSharedFunction merged, uint functionCount)
    {
        var index = WasmSharedFunctionCode.Length(functionCount);
        var copies = merged.Copied.Copies;
        var varying = merged.Values.Count(static value => value.Source != WasmPlaceSource.Body);
        var tableEntries = (long)copies.Count * merged.Callees.Count * index;
        // A parameter is read where the value stood, which takes a byte or two more; the new type names its parameters.
        var sharedBody = copies[0].Body.Length + 2L * varying + merged.ParameterCount + merged.AddedParameterCount;
        var forwarding = copies.Sum(copy => (long)Forwarding(merged, copy, index));
        return copies.Sum(static copy => (long)copy.Body.Length) - sharedBody - forwarding - tableEntries;
    }

    // A copy's body once it calls the shared one: no locals, its arguments, the slot, its constants, the call and the end.
    private static int Forwarding(WasmSharedFunction merged, WasmFunctionCopy copy, int index)
    {
        var arguments = Enumerable.Range(0, merged.ParameterCount).Sum(static parameter => 1 + WasmSharedFunctionCode.Length((uint)parameter));
        var slot = merged.Callees.Count > 0 ? 1 + index : 0;
        var constants = merged.Constants.Sum(place => copy.Places[place].Next - copy.Places[place].Offset);
        return 1 + arguments + slot + constants + 1 + index + 1;
    }
}
