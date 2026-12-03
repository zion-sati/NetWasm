// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// A loop's copy costs the code it emits: nops count for nothing.
public sealed class LoopCopyCostTests
{
    [Fact]
    public void NopsAreFreeInTheCountBeforeEachInstruction()
    {
        CilOperation[] operations =
            [CilOperation.Nop, CilOperation.LoadInt32, CilOperation.Nop, CilOperation.Nop, CilOperation.Pop, CilOperation.Return];
        var instructions = operations
            .Select((operation, offset) => new CilInstruction(offset, offset + 1, operation, new CilOperand.None()))
            .ToImmutableArray();

        var before = LoopCopyCost.EmittedBefore(instructions);

        Assert.Equal([0, 0, 1, 1, 1, 2, 3], before);
        // The loop from 1 to 4 emits two instructions, not four.
        Assert.Equal(2, before[5] - before[1]);
    }
}
