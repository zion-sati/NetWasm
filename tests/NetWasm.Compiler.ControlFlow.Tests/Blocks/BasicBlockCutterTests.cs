// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Blocks;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.Blocks;

public sealed class BasicBlockCutterTests
{
    [Fact]
    public void EachLeaderStartsABlock()
    {
        ImmutableArray<CilInstruction> instructions =
            [I(0, CilOperation.Nop), I(1, CilOperation.Nop), I(2, CilOperation.Return)];

        var cut = ((IBasicBlockCutter)new BasicBlockCutter()).Cut(instructions, [true, false, true, false]);

        Assert.Equal([0, 2], cut.Blocks.Select(block => block.StartOffset));
        Assert.Equal([0, 1], cut.Blocks.Select(block => block.Index));
        Assert.Equal([2, 1], cut.Blocks.Select(block => block.Instructions.Length));
        Assert.Equal([0, -1, 1, -1], cut.BlockAtOffset);
    }
}
