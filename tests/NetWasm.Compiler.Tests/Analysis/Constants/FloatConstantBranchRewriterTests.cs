// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

public sealed class FloatConstantBranchRewriterTests
{
    // A decided comparison pushes its 0 or 1, and a decided branch jumps or falls through, with both operands gone; the
    // decider is asked once, with the operation and the two constants. What it leaves undecided stays as it is.
    [Theory]
    [InlineData(CilOperation.CompareLessThanSigned, true)]
    [InlineData(CilOperation.CompareLessThanSigned, false)]
    [InlineData(CilOperation.BranchIfLessThanSigned, true)]
    [InlineData(CilOperation.BranchIfLessThanSigned, false)]
    [InlineData(CilOperation.BranchIfLessThanSigned, null)]
    public void TheDecisionRewritesTheComparison(CilOperation operation, bool? decision)
    {
        var branch = operation == CilOperation.BranchIfLessThanSigned;
        var body = Floats(
            Instruction(0, CilOperation.LoadFloat64, new CilOperand.ConstantF8(1)),
            Instruction(1, CilOperation.LoadFloat64, new CilOperand.ConstantF8(2)),
            Instruction(2, operation, branch ? new CilOperand.BranchTarget(5) : null),
            Instruction(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(4, CilOperation.Return),
            Instruction(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(6, CilOperation.Return));
        var decider = new FixedDecider(decision);

        var rewritten = new FloatConstantBranchRewriter(Graph(body), Flow(), new FloatingConstantReader(), decider).Rewrite(body);

        Assert.Equal([(operation, 1.0, 2.0)], decider.Asked);
        if (decision is not { } holds)
        {
            Assert.Same(body, rewritten);
            return;
        }
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[0].Operation);
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[1].Operation);
        var decided = body.Instructions[2];
        Assert.Equal(
            !branch ? decided with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(holds ? 1 : 0) }
                : holds ? decided with { Operation = CilOperation.Branch }
                : decided with { Operation = CilOperation.Nop, Operand = new CilOperand.None() },
            rewritten.Instructions[2]);
    }

    // `double debug = 0;` and later `if (debug != 0)`: the load reads the constant every path stored, so the test
    // decides and the branch falls through.
    [Fact]
    public void ALocalHoldingAConstantDecides()
    {
        var body = Floats(
            Instruction(0, CilOperation.LoadFloat64, new CilOperand.ConstantF8(0)),
            Instruction(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(2, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Instruction(3, CilOperation.LoadFloat64, new CilOperand.ConstantF8(0)),
            Instruction(4, CilOperation.BranchIfNotEqual, new CilOperand.BranchTarget(7)),
            Instruction(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(6, CilOperation.Return),
            Instruction(7, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(8, CilOperation.Return));

        var rewritten = Rule(body).Rewrite(body);

        Assert.All(rewritten.Instructions[2..5], instruction => Assert.Equal(CilOperation.Nop, instruction.Operation));
        Assert.Equal(body.Instructions[5..], rewritten.Instructions[5..]);
    }

    // Where two paths meet a local holds a constant only when both stored the same bits: +0.0 and -0.0 differ, as do
    // NaNs of different payloads, though IEEE 754 compares the zeroes equal.
    [Theory]
    [InlineData(0L, 0L, true)]
    [InlineData(long.MinValue, 0L, false)]
    [InlineData(0x7FF8000000000000L, 0x7FF8000000000000L, true)]
    [InlineData(0x7FF8000000000000L, 0x7FF8000000000001L, false)]
    public void AJoinKnowsAConstantOnlyWhenItsBitsAgree(long left, long right, bool decides)
    {
        var body = Floats(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(5)),
            Instruction(2, CilOperation.LoadFloat64, new CilOperand.ConstantF8(BitConverter.Int64BitsToDouble(left))),
            Instruction(3, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(4, CilOperation.Branch, new CilOperand.BranchTarget(7)),
            Instruction(5, CilOperation.LoadFloat64, new CilOperand.ConstantF8(BitConverter.Int64BitsToDouble(right))),
            Instruction(6, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(7, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Instruction(8, CilOperation.LoadFloat64, new CilOperand.ConstantF8(1)),
            Instruction(9, CilOperation.BranchIfEqual, new CilOperand.BranchTarget(12)),
            Instruction(10, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(11, CilOperation.Return),
            Instruction(12, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(13, CilOperation.Return));

        var rewritten = Rule(body).Rewrite(body);

        Assert.Equal(decides ? CilOperation.Nop : CilOperation.BranchIfEqual, rewritten.Instructions[9].Operation);
    }

    // A float32 local holds what an ldc.r4 stored, which widens exactly: 1.5f is 1.5, and 0.1f is not 0.1.
    [Theory]
    [InlineData(1.5f, 1.5, true)]
    [InlineData(0.1f, 0.1, false)]
    public void AFloat32ConstantWidensExactly(float stored, double compared, bool equal)
    {
        var body = Floats(
            Instruction(0, CilOperation.LoadFloat32, new CilOperand.ConstantF4(stored)),
            Instruction(1, CilOperation.StoreLocal, new CilOperand.Index(1)),
            Instruction(2, CilOperation.LoadLocal, new CilOperand.Index(1)),
            Instruction(3, CilOperation.LoadFloat64, new CilOperand.ConstantF8(compared)),
            Instruction(4, CilOperation.CompareEqual),
            Instruction(5, CilOperation.Return));

        var rewritten = Rule(body).Rewrite(body);

        Assert.Equal(new CilOperand.ConstantI4(equal ? 1 : 0), rewritten.Instructions[4].Operand);
    }

    // Float32 constants alone decide too: `float f = 2; if (f == 2f)`.
    [Fact]
    public void Float32ConstantsAloneDecide()
    {
        var body = Floats(
            Instruction(0, CilOperation.LoadFloat32, new CilOperand.ConstantF4(2)),
            Instruction(1, CilOperation.StoreLocal, new CilOperand.Index(1)),
            Instruction(2, CilOperation.LoadLocal, new CilOperand.Index(1)),
            Instruction(3, CilOperation.LoadFloat32, new CilOperand.ConstantF4(2)),
            Instruction(4, CilOperation.CompareEqual),
            Instruction(5, CilOperation.Return));

        Assert.Equal(new CilOperand.ConstantI4(1), Rule(body).Rewrite(body).Instructions[4].Operand);
    }

    // A reference local's known value is no floating one: a string and a null compared are left to the int32 rule,
    // which knows they differ.
    [Fact]
    public void ReferencesAreNoFloats()
    {
        var body = new CilMethodBody(Method().Definition, 4, [CliValueKind.F8, CliValueKind.ManagedReference, CliValueKind.ManagedReference],
        [
            Instruction(0, CilOperation.LoadFloat64, new CilOperand.ConstantF8(0)),
            Instruction(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(2, CilOperation.LoadString, new CilOperand.UserString("text")),
            Instruction(3, CilOperation.StoreLocal, new CilOperand.Index(1)),
            Instruction(4, CilOperation.LoadNull),
            Instruction(5, CilOperation.StoreLocal, new CilOperand.Index(2)),
            Instruction(6, CilOperation.LoadLocal, new CilOperand.Index(1)),
            Instruction(7, CilOperation.LoadLocal, new CilOperand.Index(2)),
            Instruction(8, CilOperation.CompareEqual),
            Instruction(9, CilOperation.Return),
        ]);

        Assert.Same(body, Rule(body).Rewrite(body));
    }

    // What the analysis does not follow decides nothing: an ldc.r8 stored to a float32 local (it narrows), a local whose
    // address is taken, an argument nothing stores, an operand an add computes; and an add of two constants is no
    // comparison.
    [Theory]
    [InlineData("float64 into a float32 local")]
    [InlineData("local with its address taken")]
    [InlineData("argument nothing stores")]
    [InlineData("operand an add computes")]
    [InlineData("add of two constants")]
    public void WhatIsNotFollowedDecidesNothing(string shape)
    {
        CilInstruction[] instructions = shape switch
        {
            "float64 into a float32 local" =>
            [
                Instruction(0, CilOperation.LoadFloat64, new CilOperand.ConstantF8(1.5)),
                Instruction(1, CilOperation.StoreLocal, new CilOperand.Index(1)),
                Instruction(2, CilOperation.LoadLocal, new CilOperand.Index(1)),
                Instruction(3, CilOperation.LoadFloat64, new CilOperand.ConstantF8(1.5)),
                Instruction(4, CilOperation.CompareEqual),
                Instruction(5, CilOperation.Return),
            ],
            "local with its address taken" =>
            [
                Instruction(0, CilOperation.LoadFloat64, new CilOperand.ConstantF8(1.5)),
                Instruction(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
                Instruction(2, CilOperation.LoadLocalAddress, new CilOperand.Index(0)),
                Instruction(3, CilOperation.Pop),
                Instruction(4, CilOperation.LoadLocal, new CilOperand.Index(0)),
                Instruction(5, CilOperation.LoadFloat64, new CilOperand.ConstantF8(1.5)),
                Instruction(6, CilOperation.CompareEqual),
                Instruction(7, CilOperation.Return),
            ],
            "argument nothing stores" =>
            [
                Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(1)),
                Instruction(1, CilOperation.LoadFloat64, new CilOperand.ConstantF8(1.5)),
                Instruction(2, CilOperation.CompareEqual),
                Instruction(3, CilOperation.Return),
            ],
            "operand an add computes" =>
            [
                Instruction(0, CilOperation.LoadFloat64, new CilOperand.ConstantF8(1)),
                Instruction(1, CilOperation.LoadFloat64, new CilOperand.ConstantF8(0.5)),
                Instruction(2, CilOperation.Add),
                Instruction(3, CilOperation.LoadFloat64, new CilOperand.ConstantF8(1.5)),
                Instruction(4, CilOperation.CompareEqual),
                Instruction(5, CilOperation.Return),
            ],
            _ =>
            [
                Instruction(0, CilOperation.LoadFloat64, new CilOperand.ConstantF8(1)),
                Instruction(1, CilOperation.LoadFloat64, new CilOperand.ConstantF8(0.5)),
                Instruction(2, CilOperation.Add),
                Instruction(3, CilOperation.Return),
            ],
        };
        var body = Floats(instructions) with { Method = Floating() };

        Assert.Same(body, Rule(body).Rewrite(body));
    }

    // A float64 argument the method stores a constant to holds it for the loads after.
    [Fact]
    public void AStoredArgumentDecides()
    {
        var body = Floats(
            Instruction(0, CilOperation.LoadFloat64, new CilOperand.ConstantF8(2)),
            Instruction(1, CilOperation.StoreArgument, new CilOperand.Index(1)),
            Instruction(2, CilOperation.LoadArgument, new CilOperand.Index(1)),
            Instruction(3, CilOperation.LoadFloat64, new CilOperand.ConstantF8(2)),
            Instruction(4, CilOperation.BranchIfEqual, new CilOperand.BranchTarget(7)),
            Instruction(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(6, CilOperation.Return),
            Instruction(7, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(8, CilOperation.Return)) with
        { Method = Floating() };

        var rewritten = Rule(body).Rewrite(body);

        Assert.Equal(new CilInstruction(4, 5, CilOperation.Branch, new CilOperand.BranchTarget(7)), rewritten.Instructions[4]);
    }

    // A body that pushes no floating constant is returned as it is, unsolved.
    [Fact]
    public void ABodyWithoutFloatingConstantsIsKept()
    {
        var body = Floats(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(2, CilOperation.CompareEqual),
            Instruction(3, CilOperation.Return));

        Assert.Same(body, new FloatConstantBranchRewriter(new UnusedGraphs(), Flow(), new FloatingConstantReader(),
            new FloatingComparisonOperationDecider()).Rewrite(body));
    }

    [Fact]
    public void NullArgumentsThrow()
    {
        var (reader, decider) = (new FloatingConstantReader(), new FloatingComparisonOperationDecider());
        Assert.Throws<ArgumentNullException>(() => new FloatConstantBranchRewriter(null!, Flow(), reader, decider));
        Assert.Throws<ArgumentNullException>(() => new FloatConstantBranchRewriter(new UnusedGraphs(), null!, reader, decider));
        Assert.Throws<ArgumentNullException>(() => new FloatConstantBranchRewriter(new UnusedGraphs(), Flow(), null!, decider));
        Assert.Throws<ArgumentNullException>(() => new FloatConstantBranchRewriter(new UnusedGraphs(), Flow(), reader, null!));
        Assert.Throws<ArgumentNullException>(() => new FloatConstantBranchRewriter(new UnusedGraphs(), Flow(), reader, decider)
            .Rewrite(null!));
    }

    // Locals: a float64, a float32 and an int32.
    private static CilMethodBody Floats(params CilInstruction[] instructions) =>
        new(Method().Definition, 4, [CliValueKind.F8, CliValueKind.F4, CliValueKind.I4], [.. instructions]);

    // A static method of an int32 and a float64.
    private static MethodDefinitionModel Floating() =>
        Method().Definition with { Signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4, CliValueKind.F8) };

    private static FloatConstantBranchRewriter Rule(CilMethodBody body) =>
        new(Graph(body), Flow(), new FloatingConstantReader(), new FloatingComparisonOperationDecider());

    // Gives one answer and records each question.
    private sealed class FixedDecider(bool? decision) : IComparisonOperationDecider<double>
    {
        public List<(CilOperation Operation, double Left, double Right)> Asked { get; } = [];

        public bool? Decide(CilOperation operation, double left, double right)
        {
            Asked.Add((operation, left, right));
            return decision;
        }
    }

    private sealed class UnusedGraphs : IControlFlowGraphBuilder
    {
        public ControlFlowGraph Build(CilMethodBody body) => throw new InvalidOperationException("no graph is built");
    }
}
