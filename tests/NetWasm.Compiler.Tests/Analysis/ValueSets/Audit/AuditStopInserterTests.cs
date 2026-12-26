// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ValueSets.Audit;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.Audit;

public sealed class AuditStopInserterTests
{
    private static readonly MethodInstanceModel Fail = Method(80, "Fail", Program, isStatic: true, NoResult, AnyObject);

    // The branch to the block at 4 lands on its stop.
    [Fact]
    public void AStopFailsBeforeItsCodeWhereverItIsEnteredFrom()
    {
        var body = Body(Take, [], At(CilOperation.LoadArgument, 0), To(CilOperation.BranchIfTrue, 4), Number(1), Op(CilOperation.Return),
            Number(2), Op(CilOperation.Return)).Body;

        var stopped = new AuditStopInserter(new Failure()).Insert(body, [new(4, "never")]);

        Assert.Equal(
        [
            CilOperation.LoadArgument, CilOperation.BranchIfTrue, CilOperation.LoadInt32, CilOperation.Return,
            CilOperation.LoadString, CilOperation.Call, CilOperation.LoadInt32, CilOperation.Return,
        ], stopped.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.BranchTarget(4), stopped.Instructions[1].Operand);
        Assert.Equal(new CilOperand.UserString("never"), stopped.Instructions[4].Operand);
        Assert.Equal(new CilOperand.MethodInstance(Fail), stopped.Instructions[5].Operand);
        Assert.Equal(body.MaxStack + 1, stopped.MaxStack);
    }

    // The instruction's value stays under the message.
    [Fact]
    public void AStopFailsAfterItsInstruction()
    {
        var body = Body(Take, [], Number(1), With(CilOperation.Call, Take), Op(CilOperation.Return)).Body;

        var stopped = new AuditStopInserter(new Failure()).Insert(body, [new(1, "never") { After = true }]);

        Assert.Equal([CilOperation.LoadInt32, CilOperation.Call, CilOperation.LoadString, CilOperation.Call, CilOperation.Return],
            stopped.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.UserString("never"), stopped.Instructions[2].Operand);
        Assert.Equal(new CilOperand.MethodInstance(Fail), stopped.Instructions[3].Operand);
    }

    [Fact]
    public void TheBodyIsRequired() => Assert.Throws<ArgumentNullException>(() => new AuditStopInserter(new Failure()).Insert(null!, []));

    private sealed class Failure : IAuditMethodFinder
    {
        public MethodInstanceModel Find() => Fail;
    }
}
