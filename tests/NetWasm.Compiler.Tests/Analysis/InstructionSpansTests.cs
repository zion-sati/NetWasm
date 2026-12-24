// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// The shapes the branch-to-select rewriters share, over the entry stacks validated IL gives each instruction.
public sealed class InstructionSpansTests
{
    // The splice renumbers a branch's target with everything else.
    [Fact]
    public void ABranchsTargetSurvivesTheSplice()
    {
        var body = Body() with
        {
            Instructions =
            [
                new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
                new(1, 2, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(3)),
                new(2, 3, CilOperation.Nop, new CilOperand.None()),
                new(3, 4, CilOperation.Return, new CilOperand.None()),
            ],
        };

        var spliced = InstructionSpans.Splice(body, [new(2, 2, [])]);

        // The removed nop moves the target one back.
        Assert.Equal(new CilOperand.BranchTarget(2), spliced.Instructions[1].Operand);
    }

    // Each replacement that keeps its condition in a local has its own, past the method's.
    [Fact]
    public void AReplacementsConditionLocalIsItsOwn()
    {
        CilInstruction Nop(int offset) => new(offset, offset + 1, CilOperation.Nop, new CilOperand.None());
        var body = Body() with
        {
            Locals = [CliValueKind.I8],
            LocalSignatureTypes = [CliTypeIdentity.Primitive("i8", CliValueKind.I8)],
            Instructions = [Nop(0), Nop(1), Nop(2)],
        };
        ImmutableArray<CilInstruction> held = [InstructionSpans.Synthetic(Nop(0), CilOperation.StoreLocal, new CilOperand.Index(1)),
            InstructionSpans.Synthetic(Nop(0), CilOperation.LoadLocal, new CilOperand.Index(0))];

        var spliced = InstructionSpans.Splice(body, [new(0, 0, held, true), new(1, 1, held, true)]);

        Assert.Equal([1, 0, 2, 0], spliced.Instructions.Select(instruction => instruction.Operand).OfType<CilOperand.Index>().Select(index => index.Value));
        Assert.Equal([CliValueKind.I8, CliValueKind.I4, CliValueKind.I4], spliced.Locals);
        Assert.Equal(body.MaxStack + 2, spliced.MaxStack);
    }

    [Fact]
    public void ASpanIsEnteredWhereABranchReachesAnInstructionInIt()
    {
        var body = Body() with { Instructions = [.. Enumerable.Range(0, 3).Select(at => new CilInstruction(at * 2, at * 2 + 2, CilOperation.Nop, new CilOperand.None()))] };
        var entries = new Dictionary<int, int> { [2] = 1 };

        Assert.Equal(new Dictionary<int, int> { [0] = 0, [2] = 1, [4] = 2 }, InstructionSpans.Indices(body));
        Assert.True(InstructionSpans.Entered(body.Instructions, entries, 0, 2));
        Assert.False(InstructionSpans.Entered(body.Instructions, entries, 0, 1));
        Assert.False(InstructionSpans.Entered(body.Instructions, entries, 2, 3));
    }

    private static CilMethodBody Body()
    {
        var assembly = new AssemblyIdentity("Shapes");
        var definition = new MethodDefinitionModel(new(assembly, 0x06000001), new(assembly, 0x02000001), "Run", true,
            MethodSignatureModel.Create(CliValueKind.Void), 1);
        return new CilMethodBody(definition, 2, [], []);
    }
}
