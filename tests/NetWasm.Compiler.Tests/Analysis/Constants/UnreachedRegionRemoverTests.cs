// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

// A region control never enters goes, and a throw takes the place of what ended its handler; a region that is entered, or a
// body with none, stays as it is.
public sealed class UnreachedRegionRemoverTests
{
    [Fact]
    public void AFinallyThatIsNeverEnteredGoes()
    {
        var body = Finally(entered: false);

        var rewritten = Remover().Rewrite(body);

        Assert.Empty(rewritten.ExceptionRegions);
        Assert.Equal("Branch>5 Nop Leave>5 Nop Throw Return", Render(rewritten));
        new ControlFlowGraphBuilderFactory().Create().Build(rewritten);
    }

    [Fact]
    public void AnEnteredFinallyStays()
    {
        var body = Finally(entered: true);

        Assert.Same(body, Remover().Rewrite(body));
    }

    [Fact]
    public void ABodyWithoutRegionsIsNotLookedAt()
    {
        var body = Body(Instruction(0, CilOperation.Return));

        Assert.Same(body, new UnreachedRegionRemover(new NoGraphs()).Rewrite(body));
    }

    // 1-2 try, 3-4 its finally, entered; 6-7 try, 8 its filter, 9-10 the handler, which rethrows, never entered.
    [Fact]
    public void OnlyTheUnreachedOfTwoRegionsGoes()
    {
        var body = Body(
            Instruction(0, CilOperation.Nop),
            Instruction(1, CilOperation.Nop),
            Instruction(2, CilOperation.Leave, new CilOperand.BranchTarget(5)),
            Instruction(3, CilOperation.Nop),
            Instruction(4, CilOperation.EndFinally),
            Instruction(5, CilOperation.Branch, new CilOperand.BranchTarget(13)),
            Instruction(6, CilOperation.Nop),
            Instruction(7, CilOperation.Leave, new CilOperand.BranchTarget(13)),
            Instruction(8, CilOperation.Pop),
            Instruction(9, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(10, CilOperation.EndFilter),
            Instruction(11, CilOperation.Pop),
            Instruction(12, CilOperation.Rethrow),
            Instruction(13, CilOperation.Return)) with
        {
            ExceptionRegions =
            [
                new(CilExceptionRegionKind.Finally, 1, 2, 3, 2, null, null),
                new(CilExceptionRegionKind.Filter, 6, 2, 11, 2, null, 8),
            ],
        };

        var rewritten = Remover().Rewrite(body);

        Assert.Equal(body.ExceptionRegions[0], Assert.Single(rewritten.ExceptionRegions));
        Assert.Equal("Nop Nop Leave>5 Nop EndFinally Branch>13 Nop Leave>13 Pop LoadInt32 Throw Pop Throw Return", Render(rewritten));
        new ControlFlowGraphBuilderFactory().Create().Build(rewritten);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new UnreachedRegionRemover(null!));
        Assert.Throws<ArgumentNullException>(() => Remover().Rewrite(null!));
    }

    // br after (or a nop that falls into the try); try { nop; leave after } finally { nop } after: ret
    private static CilMethodBody Finally(bool entered) => Body(
        entered ? Instruction(0, CilOperation.Nop) : Instruction(0, CilOperation.Branch, new CilOperand.BranchTarget(5)),
        Instruction(1, CilOperation.Nop),
        Instruction(2, CilOperation.Leave, new CilOperand.BranchTarget(5)),
        Instruction(3, CilOperation.Nop),
        Instruction(4, CilOperation.EndFinally),
        Instruction(5, CilOperation.Return)) with
    {
        ExceptionRegions = [new(CilExceptionRegionKind.Finally, 1, 2, 3, 2, null, null)],
    };

    private static UnreachedRegionRemover Remover() => new(new ControlFlowGraphBuilderFactory().Create());

    private static string Render(CilMethodBody body) => string.Join(" ", body.Instructions.Select(static instruction =>
        instruction.Operand is CilOperand.BranchTarget { Offset: var target } ? $"{instruction.Operation}>{target}" : $"{instruction.Operation}"));

    private sealed class NoGraphs : IControlFlowGraphBuilder
    {
        public ControlFlowGraph Build(CilMethodBody body) => throw new InvalidOperationException();
    }
}
