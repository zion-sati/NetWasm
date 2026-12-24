// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IHandlerInstructionFinder
{
    // Whether each instruction lies in a handler or a filter, found once for the method.
    bool[] Find(CilMethodBody body);
}

// Each region's handler, from its filter when it has one, marked by a running count over the ordered offsets.
internal sealed class HandlerInstructionFinder : IHandlerInstructionFinder
{
    public bool[] Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var starts = new int[instructions.Length + 1];
        foreach (var region in body.ExceptionRegions)
        {
            Mark(region.FilterOffset ?? region.HandlerOffset, region.HandlerOffset + region.HandlerLength);
        }
        var handlers = new bool[instructions.Length];
        var depth = 0;
        for (var index = 0; index < instructions.Length; index++)
        {
            depth += starts[index];
            handlers[index] = depth > 0;
        }
        return handlers;

        // The instructions at offsets [start, end), found by binary search over the ordered offsets.
        void Mark(int start, int end)
        {
            starts[First(start)]++;
            starts[First(end)]--;
        }

        int First(int offset)
        {
            int low = 0, high = instructions.Length;
            while (low < high)
            {
                var middle = (low + high) / 2;
                if (instructions[middle].Offset < offset) low = middle + 1;
                else high = middle;
            }
            return low;
        }
    }
}
