// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// `a && b` and `a || b` compile to two branches; when the second condition only computes numbers, both are computed
// and one branch takes their combination.
public sealed class ConditionChainRewriterTests
{
    private static readonly AssemblyIdentity Fixture = new("fixture");

    [Fact]
    public void RejectsMissingCollaboratorsAndBodies()
    {
        var program = new Program();
        var validator = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
        var values = new PureValueReader(new PureInstructionEffectReader(new ArgumentKindReader()), new IntegerConstantReader());
        Assert.Throws<ArgumentNullException>(() => new ConditionChainRewriter(null!, validator, values, new BranchEntryCounter()));
        Assert.Throws<ArgumentNullException>(() => new ConditionChainRewriter(new ControlFlowGraphBuilderFactory().Create(), null!, values, new BranchEntryCounter()));
        Assert.Throws<ArgumentNullException>(() => new ConditionChainRewriter(new ControlFlowGraphBuilderFactory().Create(), validator, null!, new BranchEntryCounter()));
        Assert.Throws<ArgumentNullException>(() => new ConditionChainRewriter(new ControlFlowGraphBuilderFactory().Create(), validator, values, null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }

    // if (a <= b && a <= c) return 1; return 2;  ->  branch to the second return on (a > b) | (a > c).
    [Fact]
    public void AnAndChainBranchesOnceOnTheUnionOfItsExits()
    {
        var body = Body(
            I(0, CilOperation.LoadArgument, Arg(0)), I(1, CilOperation.LoadArgument, Arg(1)),
            I(2, CilOperation.BranchIfGreaterThanSigned, Target(8)),
            I(3, CilOperation.LoadArgument, Arg(0)), I(4, CilOperation.LoadArgument, Arg(2)),
            I(5, CilOperation.BranchIfGreaterThanSigned, Target(8)),
            I(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(7, CilOperation.Return),
            I(8, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)), I(9, CilOperation.Return));

        var result = Rewriter().Rewrite(body);

        Assert.Equal(
            [
                CilOperation.LoadArgument, CilOperation.LoadArgument, CilOperation.CompareGreaterThanSigned,
                CilOperation.LoadArgument, CilOperation.LoadArgument, CilOperation.CompareGreaterThanSigned,
                CilOperation.BitwiseOr, CilOperation.BranchIfTrue,
                CilOperation.LoadInt32, CilOperation.Return, CilOperation.LoadInt32, CilOperation.Return,
            ],
            Operations(result));
        Assert.Equal(new CilOperand.BranchTarget(10), result.Instructions[7].Operand);
        _ = Validate(result);
    }

    // if (a == 0 || b >= c) return 1; return 2;  ->  branch to the second return on (a != 0) & (b < c): the first
    // condition negated, as 0 or 1 whatever a holds.
    [Fact]
    public void AnOrChainBranchesOnceWhenNeitherHolds()
    {
        var body = Body(
            I(0, CilOperation.LoadArgument, Arg(0)),
            I(1, CilOperation.BranchIfFalse, Target(5)),
            I(2, CilOperation.LoadArgument, Arg(1)), I(3, CilOperation.LoadArgument, Arg(2)),
            I(4, CilOperation.BranchIfLessThanSigned, Target(7)),
            I(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(6, CilOperation.Return),
            I(7, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)), I(8, CilOperation.Return));

        var result = Rewriter().Rewrite(body);

        Assert.Equal(
            [
                CilOperation.LoadArgument, CilOperation.LoadInt32, CilOperation.CompareGreaterThanUnsigned,
                CilOperation.LoadArgument, CilOperation.LoadArgument, CilOperation.CompareLessThanSigned,
                CilOperation.BitwiseAnd, CilOperation.BranchIfTrue,
                CilOperation.LoadInt32, CilOperation.Return, CilOperation.LoadInt32, CilOperation.Return,
            ],
            Operations(result));
        _ = Validate(result);
    }

    // if (a % 2 == 0 && b % 2 == 0) return 1; return 2;  ->  a remainder by a constant other than 0 and -1 never traps,
    // so the second condition is computed whether or not the first holds: branch on (a % 2 != 0) | (b % 2 != 0).
    [Theory]
    [InlineData(CilOperation.Remainder, 2)]
    [InlineData(CilOperation.Divide, -2)]
    [InlineData(CilOperation.RemainderUnsigned, -1)]
    [InlineData(CilOperation.DivideUnsigned, 3)]
    public void AChainWhoseSecondConditionDividesByASafeConstantBranchesOnce(CilOperation operation, int divisor)
    {
        var body = Body(
            I(0, CilOperation.LoadArgument, Arg(0)), I(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
            I(2, CilOperation.Remainder), I(3, CilOperation.BranchIfTrue, Target(10)),
            I(4, CilOperation.LoadArgument, Arg(1)), I(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(divisor)),
            I(6, operation), I(7, CilOperation.BranchIfTrue, Target(10)),
            I(8, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(9, CilOperation.Return),
            I(10, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)), I(11, CilOperation.Return));

        var result = Rewriter().Rewrite(body);

        Assert.Equal(
            [
                CilOperation.LoadArgument, CilOperation.LoadInt32, CilOperation.Remainder,
                CilOperation.LoadInt32, CilOperation.CompareGreaterThanUnsigned,
                CilOperation.LoadArgument, CilOperation.LoadInt32, operation,
                CilOperation.LoadInt32, CilOperation.CompareGreaterThanUnsigned,
                CilOperation.BitwiseOr, CilOperation.BranchIfTrue,
                CilOperation.LoadInt32, CilOperation.Return, CilOperation.LoadInt32, CilOperation.Return,
            ],
            Operations(result));
        _ = Validate(result);
    }

    // The same chain with a 64-bit dividend, and the divisor as Roslyn writes a small long constant (ldc.i4.s 10; conv.i8).
    [Fact]
    public void ALongRemainderByAWidenedConstantMergesToo()
    {
        var body = Body(
            I(0, CilOperation.LoadArgument, Arg(0)), I(1, CilOperation.BranchIfFalse, Target(10)),
            I(2, CilOperation.LoadArgument, Arg(1)), I(3, CilOperation.ConvertInt64),
            I(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(10)), I(5, CilOperation.ConvertInt64),
            I(6, CilOperation.Remainder), I(7, CilOperation.LoadInt64, new CilOperand.ConstantI8(0)),
            I(8, CilOperation.BranchIfNotEqual, Target(10)),
            I(9, CilOperation.Nop),
            I(10, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(11, CilOperation.Return));

        var result = Rewriter().Rewrite(body);

        Assert.NotSame(body, result);
        Assert.Equal(1, result.Instructions.Count(instruction => BranchCondition.IsForward(instruction)));
        _ = Validate(result);
    }

    public static TheoryData<string, CilMethodBody> Unmergeable => new()
    {
        // A second condition that divides could trap where the first branch skipped it.
        { "divide", Body(
            I(0, CilOperation.LoadArgument, Arg(0)), I(1, CilOperation.BranchIfFalse, Target(7)),
            I(2, CilOperation.LoadArgument, Arg(1)), I(3, CilOperation.LoadArgument, Arg(2)), I(4, CilOperation.Divide),
            I(5, CilOperation.BranchIfFalse, Target(7)),
            I(6, CilOperation.Nop),
            I(7, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(8, CilOperation.Return)) },
        // A divisor of 0 traps, and -1 traps a signed division of MinValue; a divisor computed by more than a
        // constant load is not known.
        { "remainder by 0", RemainderChain(CilOperation.Remainder, I(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(0))) },
        { "remainder by -1", RemainderChain(CilOperation.Remainder, I(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(-1))) },
        { "divide by -1L", RemainderChain(CilOperation.Divide, I(5, CilOperation.LoadInt64, new CilOperand.ConstantI8(-1))) },
        { "unsigned remainder by 0", RemainderChain(CilOperation.RemainderUnsigned, I(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(0))) },
        { "computed divisor", RemainderChain(CilOperation.Remainder, I(5, CilOperation.LoadArgument, Arg(2))) },
        // Branches to unrelated targets are not a chain.
        { "targets", Body(
            I(0, CilOperation.LoadArgument, Arg(0)), I(1, CilOperation.BranchIfFalse, Target(6)),
            I(2, CilOperation.LoadArgument, Arg(1)), I(3, CilOperation.BranchIfFalse, Target(8)),
            I(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(5, CilOperation.Return),
            I(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)), I(7, CilOperation.Return),
            I(8, CilOperation.LoadInt32, new CilOperand.ConstantI4(3)), I(9, CilOperation.Return)) },
        // A jump into the second condition.
        { "entered", Body(
            I(0, CilOperation.LoadArgument, Arg(0)), I(1, CilOperation.BranchIfFalse, Target(3)),
            I(2, CilOperation.Nop),
            I(3, CilOperation.LoadArgument, Arg(1)), I(4, CilOperation.BranchIfFalse, Target(7)),
            I(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(6, CilOperation.Return),
            I(7, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)), I(8, CilOperation.Return)) },
    };

    [Theory]
    [MemberData(nameof(Unmergeable))]
    public void ChainsItCannotMergeAreKept(string shape, CilMethodBody body)
    {
        Assert.NotEmpty(shape);
        Assert.Same(body, Rewriter().Rewrite(body));
    }

    [Fact]
    public void BodiesWithOffsetProofsAreKept()
    {
        var body = Body(
            I(0, CilOperation.LoadArgument, Arg(0)), I(1, CilOperation.BranchIfFalse, Target(4)),
            I(2, CilOperation.LoadArgument, Arg(1)), I(3, CilOperation.BranchIfFalse, Target(4)),
            I(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(5, CilOperation.Return));
        Assert.NotSame(body, Rewriter().Rewrite(body));
        var proven = body with { ArrayBoundsProof = new([], [], [], []) };
        Assert.Same(proven, Rewriter().Rewrite(proven));
        var checkedBody = body with { IntegerCheckProof = new([], [], []) };
        Assert.Same(checkedBody, Rewriter().Rewrite(checkedBody));
    }

    // if (a != 0 && b <op> divisor == 0) ...: the second condition divides by what the instruction at offset 5 loads.
    private static CilMethodBody RemainderChain(CilOperation operation, CilInstruction divisor)
    {
        var dividend = divisor.Operation == CilOperation.LoadInt64
            ? new[] { I(3, CilOperation.LoadArgument, Arg(1)), I(4, CilOperation.ConvertInt64) }
            : [I(3, CilOperation.Nop), I(4, CilOperation.LoadArgument, Arg(1))];
        return Body([
            I(0, CilOperation.LoadArgument, Arg(0)), I(1, CilOperation.BranchIfFalse, Target(10)),
            I(2, CilOperation.Nop), .. dividend, divisor,
            I(6, operation), I(7, CilOperation.BranchIfTrue, Target(10)),
            I(8, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(9, CilOperation.Return),
            I(10, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)), I(11, CilOperation.Return)]);
    }

    private static ConditionChainRewriter Rewriter()
    {
        var program = new Program();
        return new(new ControlFlowGraphBuilderFactory().Create(),
            new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program),
            new PureValueReader(new PureInstructionEffectReader(new ArgumentKindReader()), new IntegerConstantReader()), new BranchEntryCounter());
    }

    private static ValidatedControlFlowGraph Validate(CilMethodBody body)
    {
        var program = new Program();
        return new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program)
            .Validate(new ControlFlowGraphBuilderFactory().Create().Build(body));
    }

    // A static method of three int32 arguments returning an int32.
    private static CilMethodBody Body(params CilInstruction[] instructions) =>
        new(new MethodDefinitionModel(new(Fixture, 0x06000001), new(Fixture, 0x02000002), "Run", true,
                new MethodSignatureModel(CliValueKind.I4, [CliValueKind.I4, CliValueKind.I4, CliValueKind.I4]), 1),
            3, ImmutableArray<CliValueKind>.Empty, [.. instructions]);

    private static CilInstruction I(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());

    private static CilOperand.Index Arg(int index) => new(index);

    private static CilOperand.BranchTarget Target(int offset) => new(offset);

    private static CilOperation[] Operations(CilMethodBody body) => [.. body.Instructions.Select(instruction => instruction.Operation)];

    private sealed class Program : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new NotSupportedException();

        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }
}
