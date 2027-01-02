// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

// KnownArrayLengthRewriter reads the length of an array made with a constant one as that constant: ldlen becomes pop; ldc.i4.
public sealed class KnownArrayLengthRewriterTests
{
    private static readonly EntityKey Empty = new(Assembly, 0x04000001);
    private static readonly EntityKey Unknown = new(Assembly, 0x04000002);
    private static readonly CilOperand Local = new CilOperand.Index(0);

    [Fact]
    public void TheLengthOfANewArrayInALocalIsItsConstant()
    {
        var rewritten = Rewrite(ArrayBody(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(1, CilOperation.NewArray),
            Instruction(2, CilOperation.StoreLocal, Local),
            Instruction(3, CilOperation.LoadLocal, Local),
            Instruction(4, CilOperation.LoadArrayLength),
            Instruction(5, CilOperation.Return)));

        AssertReads(rewritten, 0);
    }

    // `items.Length == 0`, `items.Length > 3` and `if (items.Length)`, with nops and the conversion C# writes.
    [Fact]
    public void ALengthThatDecidesATestIsItsConstant()
    {
        AssertTests(Tested(Constant(3), I(CilOperation.CompareGreaterThanSigned)));
        AssertTests(Tested(I(CilOperation.Nop), I(CilOperation.ConvertInt32), I(CilOperation.Nop), Constant(0), I(CilOperation.CompareEqual)));
        AssertTests(Tested(I(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(7)), I(CilOperation.Nop)));
        AssertTests(Tested(I(CilOperation.ConvertInt32), I(CilOperation.BranchIfFalse, new CilOperand.BranchTarget(8)), I(CilOperation.Nop)));

        static void AssertTests(CilMethodBody body)
        {
            Assert.DoesNotContain(body.Instructions, static instruction => instruction.Operation == CilOperation.LoadArrayLength);
            Assert.Contains(body.Instructions, static instruction => instruction.Operand == new CilOperand.ConstantI4(5) && instruction.Offset > 1);
        }
    }

    // `index < items.Length` says that items has an element at index, `index < 5` does not; nor is there a test to decide in
    // `items.Length - 1` or in a length that is kept.
    [Fact]
    public void AnyOtherReadKeepsTheLength()
    {
        AssertStays(Rewrite(ArrayBody(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(5)),
            Instruction(1, CilOperation.NewArray),
            Instruction(2, CilOperation.StoreLocal, Local),
            Instruction(3, CilOperation.LoadLocal, new CilOperand.Index(1)),
            Instruction(4, CilOperation.LoadLocal, Local),
            Instruction(5, CilOperation.LoadArrayLength),
            Instruction(6, CilOperation.ConvertInt32),
            Instruction(7, CilOperation.BranchIfLessThanSigned, new CilOperand.BranchTarget(9)),
            Instruction(8, CilOperation.Nop),
            Instruction(9, CilOperation.Return))));
        AssertStays(Tested(Constant(1), I(CilOperation.Subtract)));
        AssertStays(Tested(Constant(1)));
        AssertStays(Tested(I(CilOperation.ConvertInt32), I(CilOperation.StoreLocal, new CilOperand.Index(1))));
        AssertStays(Tested());
        AssertStays(Tested(I(CilOperation.ConvertInt32)));

        static void AssertStays(CilMethodBody body) =>
            Assert.Contains(body.Instructions, static instruction => instruction.Operation == CilOperation.LoadArrayLength);
    }

    [Fact]
    public void TheLengthOfAStaticFieldsArrayIsItsConstant() =>
        AssertReads(Rewrite(ArrayBody(
            Instruction(0, CilOperation.LoadStaticField, new CilOperand.Entity(Empty)),
            Instruction(1, CilOperation.LoadArrayLength),
            Instruction(2, CilOperation.Return))), 0);

    // The local holds the empty array on one path and an argument on the other.
    [Fact]
    public void EveryPathMustBringAnArrayOfTheLength()
    {
        var body = ArrayBody(
            Instruction(0, CilOperation.LoadStaticField, new CilOperand.Entity(Empty)),
            Instruction(1, CilOperation.StoreLocal, Local),
            Instruction(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(3, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(6)),
            Instruction(4, CilOperation.LoadArgument, new CilOperand.Index(1)),
            Instruction(5, CilOperation.StoreLocal, Local),
            Instruction(6, CilOperation.LoadLocal, Local),
            Instruction(7, CilOperation.LoadArrayLength),
            Instruction(8, CilOperation.Return));

        Assert.Same(body, Rewrite(body));
    }

    // Neither pays for the flow: nothing reads a length, or no array's length is known.
    [Fact]
    public void ABodyWithoutALengthOrAKnownArrayStaysUnread()
    {
        var graphs = new NoGraphs();
        var made = ArrayBody(Instruction(0, CilOperation.LoadStaticField, new CilOperand.Entity(Empty)), Instruction(1, CilOperation.Return));
        var read = ArrayBody(Instruction(0, CilOperation.LoadStaticField, new CilOperand.Entity(Unknown)), Instruction(1, CilOperation.LoadArrayLength),
            Instruction(2, CilOperation.Return));

        Assert.Same(made, Rule(graphs).Rewrite(made));
        Assert.Same(read, Rule(graphs).Rewrite(read));
    }

    [Fact]
    public void NeedsEveryCollaboratorAndABody()
    {
        var flow = Flow();
        Assert.Throws<ArgumentNullException>("graphs", () => new KnownArrayLengthRewriter(null!, flow, UnreadStaticArrayLengths.Instance, new IntegerComparisonOperationDecider()));
        Assert.Throws<ArgumentNullException>("flow", () => new KnownArrayLengthRewriter(new NoGraphs(), null!, UnreadStaticArrayLengths.Instance, new IntegerComparisonOperationDecider()));
        Assert.Throws<ArgumentNullException>("staticArrays", () => new KnownArrayLengthRewriter(new NoGraphs(), flow, null!, new IntegerComparisonOperationDecider()));
        Assert.Throws<ArgumentNullException>("comparisons", () => new KnownArrayLengthRewriter(new NoGraphs(), flow, UnreadStaticArrayLengths.Instance, null!));
        Assert.Throws<ArgumentNullException>("body", () => Rule(new NoGraphs()).Rewrite(null!));
    }

    private static void AssertReads(CilMethodBody body, int length)
    {
        Assert.DoesNotContain(body.Instructions, static instruction => instruction.Operation == CilOperation.LoadArrayLength);
        Assert.Equal([CilOperation.Pop, CilOperation.LoadInt32, CilOperation.Return], body.Instructions.TakeLast(3).Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.ConstantI4(length), body.Instructions[^2].Operand);
    }

    private static CilMethodBody ArrayBody(params CilInstruction[] instructions) =>
        new(Method().Definition, 4, [CliValueKind.ManagedReference, CliValueKind.I4], [.. instructions]);

    // The length of a `new T[5]` in a local, read by the code: its instructions start at offset 5.
    private static CilMethodBody Tested(params CilInstruction[] code) =>
        Rewrite(ArrayBody([.. new[]
            {
                Constant(5),
                I(CilOperation.NewArray),
                I(CilOperation.StoreLocal, Local),
                I(CilOperation.LoadLocal, Local),
                I(CilOperation.LoadArrayLength),
            }.Concat(code).Append(I(CilOperation.Return))
            .Select(static (instruction, offset) => instruction with { Offset = offset, NextOffset = offset + 1 })]));

    private static CilInstruction Constant(int value) => I(CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static CilInstruction I(CilOperation operation, CilOperand? operand = null) => Instruction(0, operation, operand);

    private static CilMethodBody Rewrite(CilMethodBody body) => Rule(Graph(body)).Rewrite(body);

    private static KnownArrayLengthRewriter Rule(IControlFlowGraphBuilder graphs)
    {
        var lengths = new Lengths();
        return new(graphs, new ConstantValueFlow(new StackEffectResolver(OperandCalledMethodResolver.Instance), lengths), lengths, new IntegerComparisonOperationDecider());
    }

    private sealed class Lengths : IStaticArrayLengthReader
    {
        public int? Read(EntityKey field) => field == Empty ? 0 : null;
    }

    private sealed class NoGraphs : IControlFlowGraphBuilder
    {
        public ControlFlowGraph Build(CilMethodBody body) => throw new InvalidOperationException("The body is not read.");
    }
}
