// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// Call sites for rewriter tests: each instruction of a body stamped with a site and an inline chain of its own, as
// though every one were a call inlined through a method of its own, so a rewrite's copies show which instruction they
// copy. Only a call's site and chain are read; a rewrite that writes an instruction in another's place keeps both as a
// copy does, so what carries a stamp may be another operation.
internal static class CallSiteStamps
{
    private const long First = 1000;

    public static CilMethodBody Stamp(CilMethodBody body) => body with
    {
        Instructions =
        [
            .. body.Instructions.Select((instruction, index) => instruction with
            {
                CallSite = First + index,
                InlinedFrom = new InlineChain($"Stamp{index}", null),
            }),
        ],
    };

    // How many instructions of a rewritten body carry the stamp of a stamped body's instruction at an index; a copy of a
    // call is that call.
    public static int Copies(CilMethodBody stamped, CilMethodBody rewritten, int index)
    {
        var source = stamped.Instructions[index];
        var copies = rewritten.Instructions.Where(instruction => instruction.CallSite == source.CallSite).ToArray();
        // A copy of a call keeps the methods it was inlined through with its key, and an exception from any copy names the line
        // the code was at.
        Assert.All(copies, copy => Assert.Equal((source.InlinedFrom, source.LineOffset), (copy.InlinedFrom, copy.LineOffset)));
        if (source.Operation is CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject)
            Assert.All(copies, copy => Assert.Equal(source.Operation, copy.Operation));
        return copies.Length;
    }

    // The instruction of a stamped body whose stamp an instruction carries, or null.
    public static int? Source(CilInstruction instruction) =>
        instruction.CallSite >= First ? (int)(instruction.CallSite - First) : null;
}
