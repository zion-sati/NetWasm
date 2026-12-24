// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

// UnfoldedKnownConstantRewriter answers each RuntimeHelpers.IsKnownConstant left once inlining has settled with false:
// the call pops its argument and pushes 0, and branches still reach the instructions they named.
public sealed class UnfoldedKnownConstantRewriterTests
{
    private static readonly MethodInstanceModel Query = Method(2);
    private static readonly MethodInstanceModel Other = Method(3);

    // ldarg 0; call IsKnownConstant; brfalse 5; ldc.i4 1; ret; ldc.i4 2; ret
    [Fact]
    public void AQueryPopsItsArgumentAndAnswersFalse()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.Call, new CilOperand.MethodInstance(Query)),
            Instruction(2, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(5)),
            Instruction(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(4, CilOperation.Return),
            Instruction(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
            Instruction(6, CilOperation.Return));

        var result = new UnfoldedKnownConstantRewriter(new Intrinsics(), enabled: true).Rewrite(body);

        Assert.Equal(
            [
                CilOperation.LoadArgument, CilOperation.Pop, CilOperation.LoadInt32, CilOperation.BranchIfFalse,
                CilOperation.LoadInt32, CilOperation.Return, CilOperation.LoadInt32, CilOperation.Return,
            ],
            result.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.ConstantI4(0), result.Instructions[2].Operand);
        // The branch still reaches ldc.i4 2, one instruction later than before.
        Assert.Equal(new CilOperand.BranchTarget(6), result.Instructions[3].Operand);
        Assert.Equal(new CilOperand.ConstantI4(2), result.Instructions[6].Operand);
    }

    [Fact]
    public void EveryQueryAnswers()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.Call, new CilOperand.MethodInstance(Query)),
            Instruction(2, CilOperation.LoadArgument, new CilOperand.Index(1)),
            Instruction(3, CilOperation.Call, new CilOperand.MethodInstance(Query)),
            Instruction(4, CilOperation.BitwiseAnd),
            Instruction(5, CilOperation.Return));

        var result = new UnfoldedKnownConstantRewriter(new Intrinsics(), enabled: true).Rewrite(body);

        Assert.Equal(
            [
                CilOperation.LoadArgument, CilOperation.Pop, CilOperation.LoadInt32,
                CilOperation.LoadArgument, CilOperation.Pop, CilOperation.LoadInt32, CilOperation.BitwiseAnd, CilOperation.Return,
            ],
            result.Instructions.Select(static instruction => instruction.Operation));
    }

    // A call of another intrinsic, of a method that is none, and an instruction that is no call leave the body as it
    // was.
    [Fact]
    public void OtherCallsStay()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.Call, new CilOperand.MethodInstance(Other)),
            Instruction(2, CilOperation.Call, new CilOperand.MethodInstance(Method(4))),
            Instruction(3, CilOperation.CallVirtual, new CilOperand.MethodInstance(Query)),
            Instruction(4, CilOperation.Return));

        Assert.Same(body, new UnfoldedKnownConstantRewriter(new Intrinsics(), enabled: true).Rewrite(body));
    }

    // With constant folding off, emission answers each query.
    [Fact]
    public void SwitchedOffItLeavesTheQueries()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.Call, new CilOperand.MethodInstance(Query)),
            Instruction(2, CilOperation.Return));

        Assert.Same(body, new UnfoldedKnownConstantRewriter(new Intrinsics(), enabled: false).Rewrite(body));
    }

    [Fact]
    public void ANullBodyThrows() =>
        Assert.Throws<ArgumentNullException>(() => new UnfoldedKnownConstantRewriter(new Intrinsics(), enabled: true).Rewrite(null!));

    // Query is IsKnownConstant, Other another intrinsic; every other method is none.
    private sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic found)
        {
            found = method == Query.Definition.Key ? RuntimeIntrinsic.IsKnownConstant : RuntimeIntrinsic.StringLength;
            return method == Query.Definition.Key || method == Other.Definition.Key;
        }
    }
}
