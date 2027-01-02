// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ValueSets.Audit;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.Audit;

public sealed class AuditReturnCheckerTests
{
    // The branch to the second return lands on its check.
    [Fact]
    public void EachReturnChecksFirst()
    {
        var body = Body(Take, [], At(CilOperation.LoadArgument, 0), At(CilOperation.LoadArgument, 0), To(CilOperation.BranchIfTrue, 4),
            Op(CilOperation.Return), Op(CilOperation.Return)).Body;

        var instructions = new AuditReturnChecker(new Checks()).Check(body).Instructions;

        Assert.Equal(
        [
            CilOperation.LoadArgument, CilOperation.LoadArgument, CilOperation.BranchIfTrue, CilOperation.Call, CilOperation.Return,
            CilOperation.Call, CilOperation.Return,
        ], instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.BranchTarget(instructions[5].Offset), instructions[2].Operand);
        Assert.Equal(new CilOperand.MethodInstance(Main), instructions[5].Operand);
    }

    [Fact]
    public void TheBodyIsRequired() => Assert.Throws<ArgumentNullException>(() => new AuditReturnChecker(new Checks()).Check(null!));

    private sealed class Checks : IAuditMethodFinder
    {
        public MethodInstanceModel Find() => Main;
    }
}
