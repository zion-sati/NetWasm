// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

// KnownLocalConstantRewriter answers RuntimeHelpers.IsKnownConstant of a local with true where every path into it stored
// the same int32 constant: the load becomes a nop and the call ldc.i4 1.
public sealed class KnownLocalConstantRewriterTests
{
    private static readonly MethodInstanceModel Query = Method(2);
    private static readonly CilOperand Local = new CilOperand.Index(0);

    // An inlined callee's parameter. The store stays for the other loads.
    [Fact]
    public void ALocalHoldingAConstantIsKnown()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(3)),
            Instruction(1, CilOperation.StoreLocal, Local),
            Instruction(2, CilOperation.LoadLocal, Local),
            Instruction(3, CilOperation.Nop),
            Instruction(4, CilOperation.Call, new CilOperand.MethodInstance(Query)),
            Instruction(5, CilOperation.Return));

        var rewritten = Rule(Graph(body)).Rewrite(body);

        Assert.Equal(
            [
                body.Instructions[0],
                body.Instructions[1],
                Instruction(2, CilOperation.Nop),
                body.Instructions[3],
                Instruction(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                body.Instructions[5],
            ],
            rewritten.Instructions);
    }

    // The local holds 3 on one path and this on the other.
    [Theory]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void EveryPathMustStoreTheSame(int other, bool known)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(3)),
            Instruction(1, CilOperation.StoreLocal, Local),
            Instruction(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(3, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(6)),
            Instruction(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(other)),
            Instruction(5, CilOperation.StoreLocal, Local),
            Instruction(6, CilOperation.LoadLocal, Local),
            Instruction(7, CilOperation.Call, new CilOperand.MethodInstance(Query)),
            Instruction(8, CilOperation.Return));

        var rewritten = Rule(Graph(body)).Rewrite(body);

        if (!known) Assert.Same(body, rewritten);
        else Assert.Equal(CilOperation.LoadInt32, rewritten.Instructions[7].Operation);
    }

    // The argument is no load (the call starts its block, after a nop or not), no local's, or a null reference.
    [Theory]
    [InlineData("block")]
    [InlineData("nop")]
    [InlineData("argument")]
    [InlineData("null")]
    public void OtherArgumentsLeaveTheCall(string shape)
    {
        CilInstruction[] argument = shape switch
        {
            "argument" => [Instruction(3, CilOperation.LoadArgument, new CilOperand.Index(0))],
            "null" =>
            [
                Instruction(1, CilOperation.LoadNull),
                Instruction(2, CilOperation.StoreLocal, new CilOperand.Index(1)),
                Instruction(3, CilOperation.LoadLocal, new CilOperand.Index(1)),
            ],
            _ =>
            [
                Instruction(shape == "nop" ? 1 : 2, CilOperation.LoadArgument, new CilOperand.Index(0)),
                Instruction(shape == "nop" ? 2 : 3, CilOperation.Branch, new CilOperand.BranchTarget(shape == "nop" ? 3 : 4)),
                .. shape == "nop" ? new[] { Instruction(3, CilOperation.Nop) } : [],
            ],
        };
        var body = Body(
            [
                .. argument,
                Instruction(4, CilOperation.Call, new CilOperand.MethodInstance(Query)),
                Instruction(5, CilOperation.Return),
            ]) with
        { Locals = [CliValueKind.I4, CliValueKind.ManagedReference] };

        Assert.Same(body, Rule(Graph(body)).Rewrite(body));
    }

    // Another intrinsic's call, a method's that is none and a virtual call ask nothing, and such a body is not analyzed.
    [Fact]
    public void OtherCallsAreNotAnalyzed()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(3)),
            Instruction(1, CilOperation.StoreLocal, Local),
            Instruction(2, CilOperation.LoadLocal, Local),
            Instruction(3, CilOperation.Call, new CilOperand.MethodInstance(Method(3))),
            Instruction(4, CilOperation.Call, new CilOperand.MethodInstance(Method(4))),
            Instruction(5, CilOperation.CallVirtual, new CilOperand.MethodInstance(Query)),
            Instruction(6, CilOperation.Return));

        Assert.Same(body, Rule(new UnusedGraphs()).Rewrite(body));
    }

    [Fact]
    public void ANullBodyThrows() => Assert.Throws<ArgumentNullException>(() => Rule(new UnusedGraphs()).Rewrite(null!));

    private static KnownLocalConstantRewriter Rule(IControlFlowGraphBuilder graphs)
    {
        var facts = new MethodFacts();
        facts.Intrinsics[Query.Definition.Key] = RuntimeIntrinsic.IsKnownConstant;
        facts.Intrinsics[Method(3).Definition.Key] = RuntimeIntrinsic.StringLength;
        return new(facts, graphs, Flow());
    }

    private sealed class UnusedGraphs : IControlFlowGraphBuilder
    {
        public ControlFlowGraph Build(CilMethodBody body) => throw new InvalidOperationException("Not analyzed.");
    }
}
