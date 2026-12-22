// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Outlining.Regions;

// The analyzer has failed a region that starts before the body, as one that comes before the region before it.
internal sealed class OutlineDropChecker : IOutlineDropChecker
{
    private const byte Call = 0x10;

    public void Check(WasmBody body, WasmOutlineRegion region, Func<uint, bool> takesAndReturnsNothing)
    {
        var instructions = body.Instructions;
        if (region.DropLeading < 0 || region.Start + region.DropLeading > instructions.Length - 1)
        {
            throw OutlineFailure.Of(region, $"drops {region.DropLeading} instructions from {region.Start}, past the body");
        }
        for (var drop = region.Start; drop < region.Start + region.DropLeading; drop++)
        {
            if (instructions[drop].Opcode != Call || !takesAndReturnsNothing(instructions[drop].Index))
            {
                throw OutlineFailure.Of(region, $"drops instruction {drop}, which is no call of a function that takes and returns nothing");
            }
        }
    }
}
