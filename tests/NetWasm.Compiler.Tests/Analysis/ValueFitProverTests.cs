// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NarrowingFixtures;

namespace NetWasm.Compiler.Tests.Analysis;

// A value fits a narrow type when the instruction that pushed it in the consumer's block bounds it to that type's values
// (by its operation, its declared type, or, for a bitwise operation, its operands), or, failing that, when the range
// the analysis found for it across the paths that join before it does.
public sealed class ValueFitProverTests
{
    private static readonly NarrowIntegerType Byte = NarrowIntegerType.Of(ToByte)!;
    private static readonly NarrowIntegerType SignedByte = NarrowIntegerType.Of(ToSignedByte)!;
    private static readonly NarrowIntegerType Short = NarrowIntegerType.Of(ToShort)!;

    [Fact]
    public void ConstructorRejectsMissingDependency() =>
        Assert.Throws<ArgumentNullException>(() => new ValueFitProver(null!));

    [Theory]
    [InlineData(255, "byte", true)]
    [InlineData(0, "byte", true)]
    [InlineData(256, "byte", false)]
    [InlineData(-1, "byte", false)]
    [InlineData(-1, "sbyte", true)]
    [InlineData(127, "sbyte", true)]
    [InlineData(128, "sbyte", false)]
    public void AConstantFitsWhenItIsWithinTheTypesValues(int value, string target, bool fits) =>
        Assert.Equal(fits, Fits(code => code.Ld(value), Target(target)));

    [Theory]
    [InlineData(8, true, "byte", true)]
    [InlineData(8, false, "byte", false)]
    [InlineData(16, true, "byte", false)]
    [InlineData(16, true, "short", true)]
    [InlineData(8, true, "short", true)]
    [InlineData(32, true, "short", false)]
    public void ANarrowingConversionFitsWhenItsResultIsWithinTheTypesValues(int bits, bool zeroExtends, string target, bool fits) =>
        Assert.Equal(fits, Fits(
            code => code.Arg(0).Op(CilOperation.ConvertNumeric, new CilOperand.NumericConversion(bits, zeroExtends, false, false, false)),
            Target(target)));

    // A conversion to the native width is no narrow type at all.
    [Fact]
    public void ANativeConversionNeverFits() =>
        Assert.False(Fits(
            code => code.Arg(0).Op(CilOperation.ConvertNumeric, new CilOperand.NumericConversion(8, true, false, false, true)), Byte));

    [Theory]
    [InlineData(CilOperation.CompareEqual)]
    [InlineData(CilOperation.CompareGreaterThanSigned)]
    [InlineData(CilOperation.CompareGreaterThanUnsigned)]
    [InlineData(CilOperation.CompareLessThanSigned)]
    [InlineData(CilOperation.CompareLessThanUnsigned)]
    public void AComparisonFitsAnyNarrowType(CilOperation comparison)
    {
        Assert.True(Fits(code => code.Arg(0).Arg(1).Op(comparison), Byte));
        Assert.True(Fits(code => code.Arg(0).Arg(1).Op(comparison), SignedByte));
    }

    [Theory]
    [InlineData(0, 255, true)]
    [InlineData(10, 20, true)]
    [InlineData(0, 256, false)]
    [InlineData(-1, 10, false)]
    public void AnyOtherValueFitsWhenItsDeclaredTypeBoundsItToTheTypesValues(int low, int high, bool fits) =>
        Assert.Equal(fits, Fits(code => code.Arg(0), Byte, declared: _ => new IntegerRange(low, high)));

    [Fact]
    public void AValueOfADeclaredTypeWithNoBoundDoesNotFit() =>
        Assert.False(Fits(code => code.Arg(0), Byte, declared: _ => null));

    // The and is at most its lesser operand; the or and the xor at most 2^n - 1 for the greater operand's n bits.
    [Theory]
    [InlineData(CilOperation.BitwiseAnd, 255, 1000, "byte", true)]
    [InlineData(CilOperation.BitwiseAnd, 1000, 255, "byte", true)]
    [InlineData(CilOperation.BitwiseAnd, 1000, 1000, "byte", false)]
    [InlineData(CilOperation.BitwiseAnd, 1000, 1000, "short", true)]
    [InlineData(CilOperation.BitwiseOr, 100, 100, "byte", true)]
    [InlineData(CilOperation.BitwiseOr, 200, 100, "byte", true)]
    [InlineData(CilOperation.BitwiseOr, 256, 1, "byte", false)]
    [InlineData(CilOperation.BitwiseOr, 256, 1, "short", true)]
    [InlineData(CilOperation.BitwiseXor, 255, 255, "byte", true)]
    [InlineData(CilOperation.BitwiseXor, 256, 256, "byte", false)]
    public void ABitwiseOperationFitsWhenItsOperandsBoundItToTheTypesValues(
        CilOperation operation, int left, int right, string target, bool fits) =>
        Assert.Equal(fits, Fits(
            code => code.Arg(0).Arg(1).Op(operation),
            Target(target),
            declared: instruction => new IntegerRange(0, ((CilOperand.Index)instruction.Operand).Value == 0 ? left : right)));

    // A negative operand makes the result unbounded below, and an operand with no bound makes it unbounded.
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    public void ABitwiseOperationWithAnOperandBelowZeroOrWithoutABoundDoesNotFit(int operand, bool negative) =>
        Assert.False(Fits(
            code => code.Arg(0).Arg(1).Op(CilOperation.BitwiseOr),
            Byte,
            declared: instruction => ((CilOperand.Index)instruction.Operand).Value != operand ? new IntegerRange(0, 1)
                : negative ? new IntegerRange(-1, 1) : null));

    // Four bitwise operations deep are followed back; the fifth is as the declared type bounds it, which is nothing here.
    [Theory]
    [InlineData(4, true)]
    [InlineData(5, false)]
    public void BitwiseOperationsAreFollowedBackAFewDeep(int operations, bool fits) =>
        Assert.Equal(fits, Fits(
            code =>
            {
                code.Arg(1).Arg(1).Op(CilOperation.BitwiseOr);
                for (var more = 1; more < operations; more++) code.Arg(1).Op(CilOperation.BitwiseOr);
                return code;
            },
            Byte,
            declared: instruction => instruction.Operation == CilOperation.LoadArgument ? new IntegerRange(0, 1) : null));

    // A value that arrives over joining paths has no producer in the consumer's block: only the analysis speaks for it.
    [Theory]
    [InlineData(0, 255, true)]
    [InlineData(0, 256, false)]
    [InlineData(-1, 5, false)]
    public void AValueFromJoiningPathsFitsWhenTheAnalysisBoundsItToTheTypesValues(int low, int high, bool fits)
    {
        var (body, producers, consumer) = Prepare(Join);

        var known = Known(body.Instructions[consumer].Offset, new IntegerRange(low, high));

        Assert.Equal(fits, new ValueFitProver(new Declared(_ => null)).Fits(producers, body, consumer, 0, Byte, known));
    }

    [Fact]
    public void AValueFromJoiningPathsDoesNotFitWithoutTheAnalysisOrWhereItFoundNoRange()
    {
        var (body, producers, consumer) = Prepare(Join);
        var prover = new ValueFitProver(new Declared(_ => null));
        var elsewhere = Known(body.Instructions[consumer].Offset + 100, new IntegerRange(0, 1));
        var noRange = ImmutableDictionary<int, ImmutableArray<IntegerRange?>>.Empty
            .Add(body.Instructions[consumer].Offset, [null]);

        Assert.False(prover.Fits(producers, body, consumer, 0, Byte, null));
        Assert.False(prover.Fits(producers, body, consumer, 0, Byte, elsewhere));
        Assert.False(prover.Fits(producers, body, consumer, 0, Byte, noRange));
    }

    // An operand of a bitwise operation that is not pushed in its block (here both, the second over joining paths) is
    // taken from what the analysis found at that operation.
    [Theory]
    [InlineData(1, true)]
    [InlineData(256, false)]
    public void ABitwiseOperandFromJoiningPathsIsTakenFromTheAnalysisAtTheOperation(int high, bool fits)
    {
        var (body, producers, consumer) = Prepare(code => code.Arg(1).Arg(0).Go(CilOperation.BranchIfTrue, "one").Ld(0)
            .Go(CilOperation.Branch, "or").Label("one").Ld(1).Label("or").Op(CilOperation.BitwiseOr));
        var or = body.Instructions.Single(instruction => instruction.Operation == CilOperation.BitwiseOr);
        var known = Known(or.Offset, new IntegerRange(0, 1), new IntegerRange(0, high));
        var prover = new ValueFitProver(new Declared(instruction =>
            instruction.Operation == CilOperation.LoadArgument ? new IntegerRange(0, 1) : null));

        Assert.Equal(fits, prover.Fits(producers, body, consumer, 0, Byte, known));
        Assert.False(prover.Fits(producers, body, consumer, 0, Byte, null));
    }

    private static NarrowIntegerType Target(string name) => name switch
    {
        "byte" => Byte,
        "sbyte" => SignedByte,
        _ => Short,
    };

    private static IntegerCode Join(IntegerCode code) => code.Arg(0).Go(CilOperation.BranchIfTrue, "one").Ld(7)
        .Go(CilOperation.Branch, "store").Label("one").Ld(200).Label("store");

    // The ranges the analysis found for the entry stack at the offset, bottom first.
    private static ImmutableDictionary<int, ImmutableArray<IntegerRange?>> Known(int offset, params IntegerRange?[] stack) =>
        ImmutableDictionary<int, ImmutableArray<IntegerRange?>>.Empty.Add(offset, [.. stack]);

    private static bool Fits(Func<IntegerCode, IntegerCode> shape, NarrowIntegerType target, Func<CilInstruction, IntegerRange?>? declared = null)
    {
        var (body, producers, consumer) = Prepare(shape);
        return new ValueFitProver(new Declared(declared ?? (_ => null))).Fits(producers, body, consumer, 0, target, null);
    }

    // The body that stores what the shape pushes to a local, its producers and the store's index.
    private static (CilMethodBody Body, StackSlotProducers Producers, int Consumer) Prepare(Func<IntegerCode, IntegerCode> shape)
    {
        var body = Typed(shape(new IntegerCode()).Store(0).Ld(0).Op(CilOperation.Return).Body([CliValueKind.I4]),
            locals: [Int32Type], parameters: [Int32Type, Int32Type, Int32Type]);
        var producers = Producers(Validate(body));
        var consumer = body.Instructions.Select((instruction, index) => (instruction, index))
            .Single(pair => pair.instruction.Operation == CilOperation.StoreLocal).index;
        return (body, producers, consumer);
    }

    private sealed class Declared(Func<CilInstruction, IntegerRange?> ranges) : IDeclaredValueRanges
    {
        public IntegerRange? Of(CilMethodBody body, CilInstruction instruction) => ranges(instruction);
    }
}
