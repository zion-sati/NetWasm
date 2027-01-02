// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using System.Collections.Immutable;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests;

public sealed class InstructionStacksTests
{
    private static readonly ImmutableArray<BasicBlock> Blocks =
    [
        new(0, 0, [I(0, CilOperation.Nop), I(2, CilOperation.Nop)]),
        new(1, 3, [I(3, CilOperation.Nop)]),
        new(2, 7, [I(7, CilOperation.Return)]),
    ];

    // Block 2 is run before block 0, and block 1 never.
    [Fact]
    public void TheBlocksRunGiveTheirInstructionsInTheBodysOrder()
    {
        var stacks = new InstructionStacks(Blocks);
        stacks.Of(2)[0] = [CliValueKind.F8];
        var first = stacks.Of(0);
        first[0] = [];
        first[1] = [CliValueKind.I4];

        Assert.Equal(["0:", "2: I4", "7: F8"], stacks.ToTable().Select(stack => string.Join(" ", [$"{stack.Key}:", .. stack.Value.Select(kind => $"{kind}")])));
    }

    [Fact]
    public void ABlockRunAgainWritesOverItsStacks()
    {
        var stacks = new InstructionStacks(Blocks);
        stacks.Of(1)[0] = [CliValueKind.F8];
        stacks.Of(1)[0] = [CliValueKind.I4];

        Assert.Equal([CliValueKind.I4], Assert.Single(stacks.ToTable()).Value);
    }

    [Fact]
    public void WithoutABlockRunThereIsNone() => Assert.Same(StackDictionary.Empty, new InstructionStacks(Blocks).ToTable());
}
