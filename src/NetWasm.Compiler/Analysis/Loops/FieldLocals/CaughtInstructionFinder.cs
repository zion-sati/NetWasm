// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// A protected block that holds the whole loop has its handlers outside it, and control enters a protected block at its start
// alone, so from there it comes back only by starting the loop again.
internal sealed class CaughtInstructionFinder : ICaughtInstructionFinder
{
    public bool[] Find(CilMethodBody body, RoslynLoop loop)
    {
        ArgumentNullException.ThrowIfNull(body);
        var (first, last) = (body.Instructions[loop.Jump].Offset, body.Instructions[loop.End].Offset);
        var caught = new bool[loop.End - loop.Jump];
        foreach (var region in body.ExceptionRegions.Where(region => !Protects(region, first) || !Protects(region, last)))
        {
            for (var index = loop.Jump + 1; index <= loop.End; index++)
            {
                caught[index - loop.Jump - 1] |= Protects(region, body.Instructions[index].Offset);
            }
        }
        return caught;
    }

    private static bool Protects(CilExceptionRegion region, int offset) =>
        offset >= region.TryOffset && offset < region.TryOffset + region.TryLength;
}
