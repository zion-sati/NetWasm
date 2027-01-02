// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Inlining.Expansion;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.Expansion;

public sealed class InliningOutputTests
{
    private static readonly CilMethodBody Method = Body([Integer],
        [I(0, CilOperation.LoadLocal, Local(0)), I(1, CilOperation.Pop), I(2, CilOperation.Return)]) with
    { PinnedLocals = [0] };

    [Fact]
    public void ItStartsWithTheBodysLocalsAndNoInstructions()
    {
        var output = new InliningOutput(Method);

        Assert.Equal([CliValueKind.I4], output.Locals);
        Assert.Equal([Integer], output.LocalTypes);
        Assert.Equal([0], output.Pinned);
        Assert.Equal((0, 0), (output.Instructions.Count, output.Instructions.Instructions));
        Assert.Empty(output.Offsets);
        Assert.Empty(output.Regions);
    }

    [Fact]
    public void ADeclaredLocalFollowsTheOthers()
    {
        var output = new InliningOutput(Method);

        Assert.Equal(1, output.AddLocal(Point));
        Assert.Equal([CliValueKind.I4, CliValueKind.ValueType], output.Locals);
        Assert.Equal([Integer, Point], output.LocalTypes);
    }

    [Fact]
    public void AnInstructionsValueIsHeldOnceNoted()
    {
        var output = new InliningOutput(Method);

        output.Hold(Method.Instructions[0]);

        Assert.True(output.Holds(Method.Instructions[0]));
        Assert.False(output.Holds(Method.Instructions[1]));
    }

    [Fact]
    public void AnInstructionLeftOutBecomesANopThatCountsAsNone()
    {
        var output = new InliningOutput(Method);
        output.Offsets.Add(0, 0);
        output.Keep(Method.Instructions[0]);
        output.Skip(Method.Instructions[1]);
        output.Add(Method.Instructions[2]);
        Assert.Equal((3, 2), (output.Instructions.Count, output.Instructions.Instructions));

        output.Drop(Method.Instructions[0]);

        Assert.Equal((3, 1), (output.Instructions.Count, output.Instructions.Instructions));
        Assert.Equal(new PendingInstruction(I(0, CilOperation.Nop), RemapCallerBranch: true), output.Instructions[0]);
        Assert.Equal(new PendingInstruction(I(1, CilOperation.Nop), RemapCallerBranch: true), output.Instructions[1]);
        Assert.Equal(new PendingInstruction(Method.Instructions[2], RemapCallerBranch: false), output.Instructions[2]);
    }
}
