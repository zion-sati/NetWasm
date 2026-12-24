// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

public sealed class UnreachableInstructionRewriterTests
{
    private static readonly CilMethodBody Straight = Body(Instruction(0, CilOperation.Return));

    [Fact]
    public void RejectsMissingCollaboratorsAndBody()
    {
        Assert.Throws<ArgumentNullException>(() => new UnreachableInstructionRewriter(null!, new Eraser()));
        Assert.Throws<ArgumentNullException>(() => new UnreachableInstructionRewriter(Graph(Straight), null!));
        Assert.Throws<ArgumentNullException>(() => new UnreachableInstructionRewriter(Graph(Straight), new Eraser()).Rewrite(null!));
    }

    [Fact]
    public void ErasesTheBodyByItsOwnGraph()
    {
        var eraser = new Eraser();
        var rule = new UnreachableInstructionRewriter(Graph(Straight), eraser);

        var rewritten = rule.Rewrite(Straight);

        Assert.Same(eraser.Result, rewritten);
        Assert.Same(Straight, eraser.Body);
        Assert.Same(Straight, eraser.Graph!.MethodBody);
    }

    private sealed class Eraser : IUnreachableInstructionEraser
    {
        public CilMethodBody Result { get; } = ConstantRewriteTestSupport.Body(Instruction(0, CilOperation.Nop), Instruction(1, CilOperation.Return));
        public CilMethodBody? Body { get; private set; }
        public ControlFlowGraph? Graph { get; private set; }

        public CilMethodBody Erase(CilMethodBody body, ControlFlowGraph graph)
        {
            (Body, Graph) = (body, graph);
            return Result;
        }
    }
}
