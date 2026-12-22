// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// Comparisons of the same operands, each on the side of the last that only it reaches, read the operands once, from new
// locals: the integer types' CompareTo then becomes one expression of selects.
public sealed class RepeatedConditionOperandReuserTests
{
    private static readonly AssemblyIdentity Fixture = new("fixture");
    private static readonly EntityKey ValueType = new(Fixture, 0x02000002);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Value = CliTypeIdentity.Named(Fixture, "Fixture", "Value", true);
    private static readonly FieldDefinitionModel Field =
        new(new(Fixture, 0x04000001), ValueType, "m_value", CliValueKind.I4, false) { SignatureType = Int32 };
    private static readonly CilOperand MValue = new CilOperand.FieldInstance(new FieldInstanceModel(Field, Value, Int32));

    [Fact]
    public void RejectsMissingCollaboratorsAndBodies()
    {
        var program = new Program();
        var validator = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);

        Assert.Throws<ArgumentNullException>(() => new RepeatedConditionOperandReuser(null!, validator, new BranchEntryCounter()));
        Assert.Throws<ArgumentNullException>(() =>
            new RepeatedConditionOperandReuser(new ControlFlowGraphBuilderFactory().Create(), null!, new BranchEntryCounter()));
        Assert.Throws<ArgumentNullException>(() => new RepeatedConditionOperandReuser(new ControlFlowGraphBuilderFactory().Create(), validator, null!));
        Assert.Throws<ArgumentNullException>(() => Reuser().Rewrite(null!));
    }

    // Int32.CompareTo: `if (m_value < value) return -1; if (m_value > value) return 1; return 0;`. The second
    // comparison reads m_value again on the side only the first branch reaches, so both load it from a local, and the
    // select rewriter, which keeps a branch whose condition reads memory, then selects the whole chain. Without the
    // reuse, the inner comparison selects through a condition local and the outer keeps its branch.
    [Fact]
    public void CompareToReadsItsValueOnceAndBecomesSelects()
    {
        var body = CompareTo();

        var reused = Reuser().Rewrite(body);
        var selected = Selects().Rewrite(reused);

        Assert.Equal(
            [
                CilOperation.LoadArgument, CilOperation.LoadField, CilOperation.LoadArgument,
                CilOperation.StoreLocal, CilOperation.StoreLocal, CilOperation.LoadLocal, CilOperation.LoadLocal,
                CilOperation.BranchIfGreaterThanOrEqualSigned, CilOperation.LoadInt32, CilOperation.Return,
                CilOperation.LoadLocal, CilOperation.LoadLocal,
                CilOperation.BranchIfLessThanOrEqualSigned, CilOperation.LoadInt32, CilOperation.Return,
                CilOperation.LoadInt32, CilOperation.Return,
            ],
            Operations(reused));
        Assert.Equal([CliValueKind.I4, CliValueKind.I4], reused.Locals);
        Assert.Equal([Int32, Int32], reused.LocalSignatureTypes);
        Assert.Equal([1, 0, 0, 1, 0, 1], LocalIndices(reused));
        Assert.DoesNotContain(selected.Instructions, static instruction => instruction.Operand is CilOperand.BranchTarget);
        Assert.Equal(2, selected.Instructions.Count(static instruction => instruction.Operation == CilOperation.Select));
        Assert.Contains(Selects().Rewrite(body).Instructions, static instruction => instruction.Operand is CilOperand.BranchTarget);
        _ = Validate(selected);
    }

    // A comparison chain continues through every comparison of the same values, whichever side of its branch each is
    // on: `a < b` branches away to return -1 and falls into `a > b`, which branches away to return 1 and falls into
    // `a == b`.
    [Fact]
    public void AChainFollowsEveryRepeatOnEitherSide()
    {
        var body = InstanceBody(
            I(0, CilOperation.LoadArgument, Arg(0)), I(1, CilOperation.LoadField, MValue), I(2, CilOperation.LoadArgument, Arg(1)),
            I(3, CilOperation.BranchIfLessThanSigned, Target(14)),
            I(4, CilOperation.LoadArgument, Arg(0)), I(5, CilOperation.LoadField, MValue), I(6, CilOperation.LoadArgument, Arg(1)),
            I(7, CilOperation.BranchIfGreaterThanSigned, Target(16)),
            I(8, CilOperation.LoadArgument, Arg(0)), I(9, CilOperation.LoadField, MValue), I(10, CilOperation.LoadArgument, Arg(1)),
            I(11, CilOperation.BranchIfEqual, Target(18)),
            I(12, CilOperation.LoadInt32, Int(2)), I(13, CilOperation.Return),
            I(14, CilOperation.LoadInt32, Int(-1)), I(15, CilOperation.Return),
            I(16, CilOperation.LoadInt32, Int(1)), I(17, CilOperation.Return),
            I(18, CilOperation.LoadInt32, Int(0)), I(19, CilOperation.Return));

        var reused = Reuser().Rewrite(body);

        Assert.Equal(1, reused.Instructions.Count(static instruction => instruction.Operation == CilOperation.LoadField));
        Assert.Equal([1, 0, 0, 1, 0, 1, 0, 1], LocalIndices(reused));
        _ = Validate(reused);
    }

    public static TheoryData<string, CilMethodBody> Kept => new()
    {
        // The second comparison reads another argument.
        {
            "other operands",
            InstanceBody(
                I(0, CilOperation.LoadArgument, Arg(0)), I(1, CilOperation.LoadField, MValue), I(2, CilOperation.LoadArgument, Arg(1)),
                I(3, CilOperation.BranchIfGreaterThanOrEqualSigned, Target(6)),
                I(4, CilOperation.LoadInt32, Int(-1)), I(5, CilOperation.Return),
                I(6, CilOperation.LoadArgument, Arg(0)), I(7, CilOperation.LoadField, MValue), I(8, CilOperation.LoadArgument, Arg(2)),
                I(9, CilOperation.BranchIfLessThanOrEqualSigned, Target(12)),
                I(10, CilOperation.LoadInt32, Int(1)), I(11, CilOperation.Return),
                I(12, CilOperation.LoadInt32, Int(0)), I(13, CilOperation.Return))
        },
        // The arm before the target falls into it, so the target is not reached only from the branch.
        {
            "arm falls in",
            InstanceBody(
                I(0, CilOperation.LoadArgument, Arg(0)), I(1, CilOperation.LoadField, MValue), I(2, CilOperation.LoadArgument, Arg(1)),
                I(3, CilOperation.BranchIfGreaterThanOrEqualSigned, Target(5)),
                I(4, CilOperation.Nop),
                I(5, CilOperation.LoadArgument, Arg(0)), I(6, CilOperation.LoadField, MValue), I(7, CilOperation.LoadArgument, Arg(1)),
                I(8, CilOperation.BranchIfLessThanOrEqualSigned, Target(11)),
                I(9, CilOperation.LoadInt32, Int(1)), I(10, CilOperation.Return),
                I(11, CilOperation.LoadInt32, Int(0)), I(12, CilOperation.Return))
        },
        // Another branch also reaches the repeat.
        {
            "entered twice",
            InstanceBody(
                I(0, CilOperation.LoadArgument, Arg(2)), I(1, CilOperation.BranchIfTrue, Target(8)),
                I(2, CilOperation.LoadArgument, Arg(0)), I(3, CilOperation.LoadField, MValue), I(4, CilOperation.LoadArgument, Arg(1)),
                I(5, CilOperation.BranchIfGreaterThanOrEqualSigned, Target(8)),
                I(6, CilOperation.LoadInt32, Int(-1)), I(7, CilOperation.Return),
                I(8, CilOperation.LoadArgument, Arg(0)), I(9, CilOperation.LoadField, MValue), I(10, CilOperation.LoadArgument, Arg(1)),
                I(11, CilOperation.BranchIfLessThanOrEqualSigned, Target(14)),
                I(12, CilOperation.LoadInt32, Int(1)), I(13, CilOperation.Return),
                I(14, CilOperation.LoadInt32, Int(0)), I(15, CilOperation.Return))
        },
        // The repeated values are compared by a cgt, not branched on.
        {
            "no branch after",
            InstanceBody(
                I(0, CilOperation.LoadArgument, Arg(0)), I(1, CilOperation.LoadField, MValue), I(2, CilOperation.LoadArgument, Arg(1)),
                I(3, CilOperation.BranchIfGreaterThanOrEqualSigned, Target(6)),
                I(4, CilOperation.LoadInt32, Int(-1)), I(5, CilOperation.Return),
                I(6, CilOperation.LoadArgument, Arg(0)), I(7, CilOperation.LoadField, MValue), I(8, CilOperation.LoadArgument, Arg(1)),
                I(9, CilOperation.CompareGreaterThanSigned), I(10, CilOperation.Return))
        },
        // The repeat branches on one of the two values only.
        {
            "fewer operands",
            InstanceBody(
                I(0, CilOperation.LoadArgument, Arg(0)), I(1, CilOperation.LoadField, MValue), I(2, CilOperation.LoadArgument, Arg(1)),
                I(3, CilOperation.BranchIfGreaterThanOrEqualSigned, Target(6)),
                I(4, CilOperation.LoadInt32, Int(-1)), I(5, CilOperation.Return),
                I(6, CilOperation.LoadArgument, Arg(0)), I(7, CilOperation.LoadField, MValue), I(8, CilOperation.LoadArgument, Arg(1)),
                I(9, CilOperation.Pop), I(10, CilOperation.BranchIfFalse, Target(13)),
                I(11, CilOperation.LoadInt32, Int(1)), I(12, CilOperation.Return),
                I(13, CilOperation.LoadInt32, Int(0)), I(14, CilOperation.Return))
        },
        // Operands a call computes may differ from one call to the next.
        {
            "call",
            InstanceBody(
                I(0, CilOperation.LoadArgument, Arg(0)), I(1, CilOperation.LoadField, MValue),
                I(2, CilOperation.LoadArgument, Arg(1)), I(3, CilOperation.LoadArgument, Arg(2)),
                I(4, CilOperation.Call, new CilOperand.Entity(new(Fixture, 0x06000009))),
                I(5, CilOperation.BranchIfGreaterThanOrEqualSigned, Target(8)),
                I(6, CilOperation.LoadInt32, Int(-1)), I(7, CilOperation.Return),
                I(8, CilOperation.LoadArgument, Arg(0)), I(9, CilOperation.LoadField, MValue),
                I(10, CilOperation.LoadArgument, Arg(1)), I(11, CilOperation.LoadArgument, Arg(2)),
                I(12, CilOperation.Call, new CilOperand.Entity(new(Fixture, 0x06000009))),
                I(13, CilOperation.BranchIfLessThanOrEqualSigned, Target(16)),
                I(14, CilOperation.LoadInt32, Int(1)), I(15, CilOperation.Return),
                I(16, CilOperation.LoadInt32, Int(0)), I(17, CilOperation.Return))
        },
        // References are not values a select joins.
        {
            "references",
            InstanceBody(
                I(0, CilOperation.LoadArgument, Arg(4)), I(1, CilOperation.LoadNull),
                I(2, CilOperation.BranchIfEqual, Target(5)),
                I(3, CilOperation.LoadInt32, Int(-1)), I(4, CilOperation.Return),
                I(5, CilOperation.LoadArgument, Arg(4)), I(6, CilOperation.LoadNull),
                I(7, CilOperation.BranchIfNotEqual, Target(10)),
                I(8, CilOperation.LoadInt32, Int(1)), I(9, CilOperation.Return),
                I(10, CilOperation.LoadInt32, Int(0)), I(11, CilOperation.Return))
        },
        // One conditional branch has nothing to repeat.
        {
            "one branch",
            InstanceBody(
                I(0, CilOperation.LoadArgument, Arg(1)), I(1, CilOperation.LoadArgument, Arg(2)),
                I(2, CilOperation.BranchIfGreaterThanOrEqualSigned, Target(5)),
                I(3, CilOperation.LoadInt32, Int(-1)), I(4, CilOperation.Return),
                I(5, CilOperation.LoadInt32, Int(0)), I(6, CilOperation.Return))
        },
    };

    [Theory]
    [MemberData(nameof(Kept))]
    public void OtherBranchesAreKept(string shape, CilMethodBody body)
    {
        Assert.NotNull(shape);
        Assert.Same(body, Reuser().Rewrite(body));
    }

    // A branch into the first computation, or one longer than the limit, is left alone; so is a body with offset proofs.
    [Fact]
    public void EnteredLongAndProvenBodiesAreKept()
    {
        // Another path reaches the load of value with a value of its own beneath it.
        var entered = InstanceBody(
            I(0, CilOperation.LoadArgument, Arg(1)), I(1, CilOperation.LoadArgument, Arg(2)), I(2, CilOperation.BranchIfTrue, Target(6)),
            I(3, CilOperation.Pop),
            I(4, CilOperation.LoadArgument, Arg(0)), I(5, CilOperation.LoadField, MValue), I(6, CilOperation.LoadArgument, Arg(1)),
            I(7, CilOperation.BranchIfGreaterThanOrEqualSigned, Target(10)),
            I(8, CilOperation.LoadInt32, Int(-1)), I(9, CilOperation.Return),
            I(10, CilOperation.LoadArgument, Arg(0)), I(11, CilOperation.LoadField, MValue), I(12, CilOperation.LoadArgument, Arg(1)),
            I(13, CilOperation.BranchIfLessThanOrEqualSigned, Target(16)),
            I(14, CilOperation.LoadInt32, Int(1)), I(15, CilOperation.Return),
            I(16, CilOperation.LoadInt32, Int(0)), I(17, CilOperation.Return));
        var widened = Enumerable.Range(0, RepeatedConditionOperandReuser.OperandInstructionLimit)
            .SelectMany(index => new[] { (CilOperation.LoadInt32, (CilOperand)Int(1)), (CilOperation.Add, new CilOperand.None()) })
            .ToArray();
        CilInstruction[] Long(int at) =>
        [
            I(at, CilOperation.LoadArgument, Arg(1)),
            .. widened.Select((pair, index) => I(at + 1 + index, pair.Item1, pair.Item2)),
            I(at + 1 + widened.Length, CilOperation.LoadArgument, Arg(2)),
        ];
        var length = widened.Length + 2;
        var longBody = InstanceBody(
        [
            .. Long(0), I(length, CilOperation.BranchIfGreaterThanOrEqualSigned, Target(length + 3)),
            I(length + 1, CilOperation.LoadInt32, Int(-1)), I(length + 2, CilOperation.Return),
            .. Long(length + 3), I(2 * length + 3, CilOperation.BranchIfLessThanOrEqualSigned, Target(2 * length + 6)),
            I(2 * length + 4, CilOperation.LoadInt32, Int(1)), I(2 * length + 5, CilOperation.Return),
            I(2 * length + 6, CilOperation.LoadInt32, Int(0)), I(2 * length + 7, CilOperation.Return),
        ]);
        var proven = CompareTo() with { ArrayBoundsProof = new(CompareTo().Instructions, [], [], []) };

        Assert.Same(entered, Reuser().Rewrite(entered));
        Assert.Same(longBody, Reuser().Rewrite(longBody));
        Assert.Same(proven, Reuser().Rewrite(proven));
    }

    private static CilMethodBody CompareTo() => InstanceBody(
        I(0, CilOperation.LoadArgument, Arg(0)), I(1, CilOperation.LoadField, MValue), I(2, CilOperation.LoadArgument, Arg(1)),
        I(3, CilOperation.BranchIfGreaterThanOrEqualSigned, Target(6)),
        I(4, CilOperation.LoadInt32, Int(-1)), I(5, CilOperation.Return),
        I(6, CilOperation.LoadArgument, Arg(0)), I(7, CilOperation.LoadField, MValue), I(8, CilOperation.LoadArgument, Arg(1)),
        I(9, CilOperation.BranchIfLessThanOrEqualSigned, Target(12)),
        I(10, CilOperation.LoadInt32, Int(1)), I(11, CilOperation.Return),
        I(12, CilOperation.LoadInt32, Int(0)), I(13, CilOperation.Return));

    private static RepeatedConditionOperandReuser Reuser()
    {
        var program = new Program();
        return new(new ControlFlowGraphBuilderFactory().Create(),
            new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program), new BranchEntryCounter());
    }

    private static ConditionalSelectRewriter Selects()
    {
        var program = new Program();
        return new(new ControlFlowGraphBuilderFactory().Create(),
            new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program),
            new PureValueReader(new PureInstructionEffectReader(new ArgumentKindReader()), new IntegerConstantReader()),
            new ArgumentKindReader(), new BranchEntryCounter());
    }

    private static ValidatedControlFlowGraph Validate(CilMethodBody body)
    {
        var program = new Program();
        return new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program)
            .Validate(new ControlFlowGraphBuilderFactory().Create().Build(body));
    }

    // An instance method of a value type, `int Run(int value, int other, bool flag, object reference)`.
    private static CilMethodBody InstanceBody(params CilInstruction[] instructions) =>
        new(new MethodDefinitionModel(new(Fixture, 0x06000001), ValueType, "Run", false,
                new MethodSignatureModel(CliValueKind.I4, [CliValueKind.I4, CliValueKind.I4, CliValueKind.I4, CliValueKind.ManagedReference]), 1),
            3, [], [.. instructions]);

    private static CilInstruction I(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());

    private static CilOperand.Index Arg(int index) => new(index);

    private static CilOperand.ConstantI4 Int(int value) => new(value);

    private static CilOperand.BranchTarget Target(int offset) => new(offset);

    private static CilOperation[] Operations(CilMethodBody body) => [.. body.Instructions.Select(instruction => instruction.Operation)];

    private static int[] LocalIndices(CilMethodBody body) => [.. body.Instructions
        .Where(instruction => instruction.Operation is CilOperation.StoreLocal or CilOperation.LoadLocal)
        .Select(instruction => ((CilOperand.Index)instruction.Operand).Value)];

    private sealed class Program : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => new(ValueType, "Fixture", "Value", true, [Field.Key], []);

        public FieldDefinitionModel GetField(EntityKey key) => Field;

        public MethodDefinitionModel GetMethod(EntityKey key) =>
            new(key, ValueType, "Compute", true, new MethodSignatureModel(CliValueKind.I4, [CliValueKind.I4, CliValueKind.I4]), 1);
    }
}
