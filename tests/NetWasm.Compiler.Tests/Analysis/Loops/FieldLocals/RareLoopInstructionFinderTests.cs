// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals;

using static FieldLocalsKit;

public sealed class RareLoopInstructionFinderTests
{
    private static readonly RareLoopInstructionFinder Finder = new(new SkippableLoopInstructionFinder(new LoopExitFinder()));

    // An outer loop goes by without its inner one, but the inner one's every iteration makes its first call.
    [Fact]
    public void AnInnerLoopsEveryIterationCounts()
    {
        var (method, _) = Last(Body(static code => code.Loop(3, static outer => outer.Maybe(static arm => arm.Of(0).Call(Grower))
            .Loop(2, static inner => inner.Of(0).Call(Harmless).Maybe(static arm => arm.Of(0).Call(Keeper)))).Int(0).Return()));
        var loop = method.Loops.MinBy(static loop => loop.Jump);

        var rare = Finder.Find(method, loop);

        Assert.Equal(2, method.Loops.Count);
        Assert.Equal(loop.End - loop.Jump, rare.Length);
        Assert.Equal(["M22 True", "M21 False", "M20 True"], method.Body.Instructions
            .Select((instruction, index) => (Callee: (instruction.Operand as CilOperand.MethodInstance)?.Value.Definition.Name, Index: index))
            .Where(static call => call.Callee is not null)
            .Select(call => $"{call.Callee} {rare[call.Index - loop.Jump - 1]}"));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new RareLoopInstructionFinder(null!));
        Assert.Throws<ArgumentNullException>(() => Finder.Find(null!, default));
    }
}
