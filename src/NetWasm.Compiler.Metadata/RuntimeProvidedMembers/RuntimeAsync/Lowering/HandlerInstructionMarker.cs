// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class HandlerInstructionMarker : IHandlerInstructionMarker
{
    // Each range is marked at its ends, then one running count.
    public bool[] Mark(CilMethodBody body)
    {
        var instructions = body.Instructions;
        var positions = new Dictionary<int, int>(instructions.Length + 1);
        for (var position = 0; position < instructions.Length; position++) positions[instructions[position].Offset] = position;
        if (instructions.Length > 0) positions[instructions[^1].NextOffset] = instructions.Length;
        var marks = new int[instructions.Length + 1];
        // The body is read before it is validated: a region that does not start and end at instructions (or the body's
        // end) is left for the validator to name.
        void Count(int start, int end)
        {
            if (!positions.TryGetValue(start, out var first) || !positions.TryGetValue(end, out var last)) return;
            marks[first]++;
            marks[last]--;
        }
        foreach (var region in body.ExceptionRegions)
        {
            Count(region.HandlerOffset, region.HandlerOffset + region.HandlerLength);
            if (region.FilterOffset is { } filter) Count(filter, region.HandlerOffset);
        }
        var inside = new bool[instructions.Length];
        var depth = 0;
        for (var position = 0; position < instructions.Length; position++)
        {
            depth += marks[position];
            inside[position] = depth > 0;
        }
        return inside;
    }
}
