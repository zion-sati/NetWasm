// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

using Code = (CilOperation Operation, CilOperand? Operand);

// The integer ranges that decide which integer checks a method keeps, on CIL
// that C# rarely or never emits: stores that truncate, conversions of every
// width, masks and shifts, unsigned operations, calls, handlers, branches that
// cannot go one way, and loops whose bounds widen to their limits. Each body
// divides last, so the proof for that division says what its operands held.
public sealed class IntegerRangeTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    private static readonly CliTypeIdentity Int64 = CliTypeIdentity.FromStackKind(CliValueKind.I8);
    private static readonly CliTypeIdentity Object = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);

    // A store to a byte keeps the low byte: 256 stored is zero. A bool is a byte and a char 16 bits alike.
    [Theory]
    [InlineData("u1", 256, false)]
    [InlineData("u1", 255, true)]
    [InlineData("bool", 256, false)]
    [InlineData("bool", 2, true)]
    [InlineData("char", 65536, false)]
    [InlineData("char", 65535, true)]
    public void AStoreToASmallIntegerKeepsItsRange(string type, int stored, bool nonZero)
    {
        var proof = Prove([Int32], [CliTypeIdentity.Primitive(type, CliValueKind.I4)],
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(stored)), Local(CilOperation.StoreLocal, 0),
            Argument(0), Local(CilOperation.LoadLocal, 0), I(CilOperation.Divide), I(CilOperation.Return));
        Assert.Equal(nonZero, NonZero(proof, 4));
    }

    // conv.i4 keeps a long that fits and wraps one that does not; conv.i8
    // widens; conv.u1 wraps; conv.ovf.u1 keeps what it does not throw for; an
    // unsigned source's checked conversion knows nothing of a negative value;
    // native and floating conversions are not followed.
    [Theory]
    [InlineData(7L, CilOperation.ConvertInt32, null, true)]
    [InlineData(1L << 32, CilOperation.ConvertInt32, null, false)]
    [InlineData(9L, CilOperation.ConvertNumeric, "u1", true)]
    [InlineData(256L, CilOperation.ConvertNumeric, "u1", false)]
    [InlineData(9L, CilOperation.ConvertNumeric, "ovf.u1", true)]
    [InlineData(300L, CilOperation.ConvertNumeric, "ovf.u1", false)]
    [InlineData(-3L, CilOperation.ConvertNumeric, "ovf.u1.un", false)]
    [InlineData(5L, CilOperation.ConvertNumeric, "ovf.i", false)]
    public void ConversionsKeepTheValuesTheyCanHold(long value, CilOperation operation, string? conversion, bool nonZero)
    {
        CilOperand operand = conversion switch
        {
            null => new CilOperand.None(),
            "u1" => new CilOperand.NumericConversion(8, true, false, false, false),
            "ovf.u1" => new CilOperand.NumericConversion(8, true, true, false, false),
            "ovf.u1.un" => new CilOperand.NumericConversion(8, true, true, true, false),
            _ => new CilOperand.NumericConversion(0, false, true, false, true),
        };
        var proof = Prove([Int32], [],
            Argument(0), I(CilOperation.LoadInt64, new CilOperand.ConstantI8(value)), I(operation, operand),
            I(CilOperation.Divide), I(CilOperation.Pop), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(CilOperation.Return));
        Assert.Equal(nonZero, NonZero(proof, 3));
    }

    // conv.ovf.u4 of 3,000,000,000 fits its target, and is negative as an int.
    [Fact]
    public void ACheckedUnsignedConversionPastIntsRangeIsAnyInt()
    {
        var proof = Prove([Int32], [],
            Argument(0), I(CilOperation.LoadInt64, new CilOperand.ConstantI8(3_000_000_000)),
            I(CilOperation.ConvertNumeric, new CilOperand.NumericConversion(32, true, true, false, false)),
            I(CilOperation.Divide), I(CilOperation.Return));
        Assert.True(NonOverflowing(proof, 2));
        Assert.False(NonZero(proof, 3));
    }

    // A 64-bit local keeps what is stored to it, signed or not: 7 stored divides without a zero check.
    [Theory]
    [InlineData("i8")]
    [InlineData("u8")]
    public void AStoreToASixtyFourBitIntegerKeepsItsValue(string type)
    {
        var proof = ProveBody([Int64], [CliTypeIdentity.Primitive(type, CliValueKind.I8)],
            [I(CilOperation.LoadInt64, new CilOperand.ConstantI8(7)), Local(CilOperation.StoreLocal, 0),
             Argument(0), Local(CilOperation.LoadLocal, 0), I(CilOperation.Divide), I(CilOperation.Return)], returns: Int64);
        Assert.True(NonZero(proof, 4));
    }

    // A shift by a native int count is not followed.
    [Fact]
    public void AShiftByANativeIntIsNotFollowed()
    {
        var proof = ProveBody([Int64], [],
            [Argument(0), I(CilOperation.LoadInt64, new CilOperand.ConstantI8(64)),
             I(CilOperation.LoadInt32, new CilOperand.ConstantI4(2)), I(CilOperation.ConvertNativeInt),
             I(CilOperation.ShiftRightSigned), I(CilOperation.Divide), I(CilOperation.Return)], returns: Int64);
        Assert.False(NonZero(proof, 5));
    }

    // A value tested twice through a copy: once it is at least 5, it is never
    // below 3, so that edge reaches nothing.
    [Fact]
    public void ACopyTestedAgainCannotTakeAnEdgeTheFirstTestRuledOut()
    {
        var proof = Prove([Int32], [],
            Argument(0), I(CilOperation.Duplicate), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(5)),
            I(CilOperation.BranchIfLessThanSigned, new CilOperand.BranchTarget(14)),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(3)),
            I(CilOperation.BranchIfLessThanSigned, new CilOperand.BranchTarget(10)),
            Argument(0), Argument(0), I(CilOperation.Divide), I(CilOperation.Return),
            Argument(0), Argument(0), I(CilOperation.Divide), I(CilOperation.Return),
            I(CilOperation.Pop), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(CilOperation.Return));
        Assert.True(NonZero(proof, 8));
        Assert.False(NonZero(proof, 12));
    }

    [Fact]
    public void AnIntWidenedToALongKeepsItsRange()
    {
        var proof = ProveBody([Int64], [],
            [Argument(0), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(3)), I(CilOperation.ConvertInt64),
             I(CilOperation.Divide), I(CilOperation.Return)], returns: Int64);
        Assert.True(NonZero(proof, 3));
        Assert.True(NonOverflowing(proof, 3));
    }

    // (7 & 6) + 1 is between 1 and 7: a mask with a value that is not negative
    // is within it, and a mask of two negative values is not followed.
    [Theory]
    [InlineData(6, 7, true)]
    [InlineData(-6, 7, true)]
    [InlineData(6, -7, true)]
    [InlineData(-6, -7, false)]
    public void AMaskWithANonNegativeValueStaysWithinIt(int mask, int other, bool nonZero)
    {
        var proof = Prove([Int32], [],
            Argument(0),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(other)), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(mask)),
            I(CilOperation.BitwiseAnd), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(CilOperation.Add),
            I(CilOperation.Divide), I(CilOperation.Return));
        Assert.Equal(nonZero, NonZero(proof, 6));
    }

    // 100 >> 2 is 25; -100 >>> 1 is somewhere below 2^31; shifts by zero,
    // by a range, or by more than the width are not followed.
    [Theory]
    [InlineData(CilOperation.ShiftRightSigned, 100, 2, true)]
    [InlineData(CilOperation.ShiftRightSigned, 100, 40, false)]
    [InlineData(CilOperation.ShiftRightUnsigned, 100, 2, true)]
    [InlineData(CilOperation.ShiftRightUnsigned, -100, 1, false)]
    [InlineData(CilOperation.ShiftRightUnsigned, -100, 0, false)]
    public void ShiftsByAConstantMoveTheBounds(CilOperation shift, int value, int count, bool nonZero)
    {
        var proof = Prove([Int32], [],
            Argument(0), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(value)),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(count)), I(shift),
            I(CilOperation.Divide), I(CilOperation.Return));
        Assert.Equal(nonZero, NonZero(proof, 4));
    }

    [Fact]
    public void AShiftByAnUnknownCountIsNotFollowed()
    {
        var proof = Prove([Int32, Int32], [],
            Argument(0), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(64)), Argument(1),
            I(CilOperation.ShiftRightSigned), I(CilOperation.Divide), I(CilOperation.Return));
        Assert.False(NonZero(proof, 4));
    }

    // A comparison is 0 or 1, so 1 plus a comparison is never zero.
    [Fact]
    public void AComparisonIsZeroOrOne()
    {
        var proof = Prove([Int32, Int32], [],
            Argument(0), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Argument(0), Argument(1),
            I(CilOperation.CompareLessThanSigned), I(CilOperation.Add), I(CilOperation.Divide), I(CilOperation.Return));
        Assert.True(NonZero(proof, 6));
    }

    // An unsigned division of values that may be negative is not followed.
    [Theory]
    [InlineData(40, true)]
    [InlineData(-40, false)]
    public void AnUnsignedQuotientIsFollowedOnlyForNonNegativeOperands(int dividend, bool nonZero)
    {
        var proof = Prove([Int32], [],
            Argument(0), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(dividend)),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(4)), I(CilOperation.DivideUnsigned),
            I(CilOperation.Divide), I(CilOperation.Return));
        Assert.Equal(nonZero, NonZero(proof, 4));
    }

    // 7 % 0 and 7 / 0 always throw, so what they push is never read.
    [Theory]
    [InlineData(CilOperation.Remainder)]
    [InlineData(CilOperation.Divide)]
    public void ADivisionByOnlyZeroPushesAnyValue(CilOperation operation)
    {
        var proof = Prove([Int32], [],
            Argument(0), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(7)), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            I(operation), I(CilOperation.Divide), I(CilOperation.Return));
        Assert.False(NonZero(proof, 3));
        Assert.False(NonZero(proof, 4));
    }

    // A quotient by a divisor of either sign spans both signs' quotients:
    // 12 / (-3..4) is between -12 and 12, and plus 13 never zero.
    [Fact]
    public void AQuotientByEitherSignUnitesBoth()
    {
        var proof = Prove([Int32, Int32], [],
            Argument(1), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(-3)),
            I(CilOperation.BranchIfLessThanSigned, new CilOperand.BranchTarget(14)),
            Argument(1), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(4)),
            I(CilOperation.BranchIfGreaterThanSigned, new CilOperand.BranchTarget(14)),
            Argument(0), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(12)), Argument(1), I(CilOperation.Divide),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(13)), I(CilOperation.Add), I(CilOperation.Divide),
            I(CilOperation.Return),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(CilOperation.Return));
        Assert.False(NonZero(proof, 9));
        Assert.True(NonZero(proof, 12));
    }

    // Checked arithmetic keeps what it does not throw for; unsigned checked
    // arithmetic of values that may be negative is not followed.
    [Theory]
    [InlineData(CilOperation.AddChecked, 2147483640, 20, false, false)]
    [InlineData(CilOperation.AddChecked, 3, 4, true, true)]
    [InlineData(CilOperation.AddCheckedUnsigned, 3, 4, true, true)]
    [InlineData(CilOperation.SubtractCheckedUnsigned, 3, 4, false, false)]
    [InlineData(CilOperation.MultiplyCheckedUnsigned, -3, 4, false, false)]
    [InlineData(CilOperation.MultiplyChecked, -3, 4, true, true)]
    public void CheckedArithmeticKeepsWhatItDoesNotThrowFor(CilOperation operation, int left, int right, bool fits, bool nonZero)
    {
        var proof = Prove([Int32], [],
            Argument(0), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(left)),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(right)), I(operation),
            I(CilOperation.Divide), I(CilOperation.Return));
        Assert.Equal(fits, NonOverflowing(proof, 3));
        Assert.Equal(nonZero, NonZero(proof, 4));
    }

    // An array's length is a native integer, and the target says what one holds. C# converts it before it adds; other
    // compilers need not.
    [Theory]
    [InlineData(CilOperation.AddChecked)]
    [InlineData(CilOperation.MultiplyCheckedUnsigned)]
    [InlineData(CilOperation.Divide)]
    public void ArithmeticOnArrayLengthsKeepsItsCheck(CilOperation operation)
    {
        var proof = Prove([CliTypeIdentity.SzArray(Int32)], [],
            Argument(0), I(CilOperation.LoadArrayLength), Argument(0), I(CilOperation.LoadArrayLength), I(operation),
            I(CilOperation.ConvertInt32), I(CilOperation.Return));

        Assert.False(NonOverflowing(proof, 4));
        Assert.False(NonZero(proof, 4));
    }

    // A call leaves its result, and an instruction whose effect is unknown
    // leaves the stack the next instruction starts with; neither changes a slot.
    [Fact]
    public void CallsAndUnknownInstructionsLeaveValuesOfAnyValue()
    {
        var callee = Method("Callee", Int32);
        var proof = Prove([Int32], [Int32],
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(3)), Local(CilOperation.StoreLocal, 0),
            I(CilOperation.Call, new CilOperand.MethodInstance(callee)), I(CilOperation.Pop),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(16)), I(CilOperation.LocalAllocate),
            I(CilOperation.Pop),
            Argument(0), Local(CilOperation.LoadLocal, 0), I(CilOperation.Divide),
            Argument(0), I(CilOperation.Call, new CilOperand.MethodInstance(callee)), I(CilOperation.Divide),
            I(CilOperation.Add), I(CilOperation.Return));
        Assert.True(NonZero(proof, 9));
        Assert.False(NonZero(proof, 12));
    }

    // A branch that cannot go one way leaves nothing on that edge, so the
    // division on it is never reached and keeps its checks.
    [Fact]
    public void ABranchThatCannotBeTakenReachesNothing()
    {
        var proof = Prove([Int32], [],
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(3)), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(3)),
            I(CilOperation.BranchIfLessThanSigned, new CilOperand.BranchTarget(7)),
            Argument(0), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(3)), I(CilOperation.Divide), I(CilOperation.Return),
            Argument(0), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(5)), I(CilOperation.Divide), I(CilOperation.Return));
        Assert.True(NonZero(proof, 5));
        Assert.False(NonZero(proof, 9));
    }

    // value != 3 says nothing of 3 when 3 is the other operand's only value.
    [Fact]
    public void AnInequalityWithASingleValueNarrowsTheOtherSide()
    {
        var proof = Prove([Int32, Int32], [],
            Argument(1), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            I(CilOperation.BranchIfLessThanSigned, new CilOperand.BranchTarget(10)),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), Argument(1),
            I(CilOperation.BranchIfEqual, new CilOperand.BranchTarget(10)),
            Argument(0), Argument(1), I(CilOperation.Divide), I(CilOperation.Return),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(CilOperation.Return));
        Assert.True(NonZero(proof, 8));
    }

    // if (divisor > 0) as cgt and brfalse: the comparison's result carries what it compared into the branch.
    [Fact]
    public void ABranchOnAComparisonsResultNarrowsWhatItCompared()
    {
        var proof = Prove([Int32, Int32], [],
            Argument(1), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(CilOperation.CompareGreaterThanSigned),
            I(CilOperation.BranchIfFalse, new CilOperand.BranchTarget(8)),
            Argument(0), Argument(1), I(CilOperation.Divide), I(CilOperation.Return),
            Argument(0), Argument(1), I(CilOperation.Divide), I(CilOperation.Return));
        Assert.True(NonZero(proof, 6));
        Assert.False(NonZero(proof, 10));
    }

    // 0 | (divisor > 0) and 1 & (divisor > 0), as a folded platform check leaves a test it was joined to, and the
    // test's opposite, (divisor < 1) == 0.
    [Theory]
    [InlineData("0 | test")]
    [InlineData("test | 0")]
    [InlineData("1 & test")]
    [InlineData("test & 3")]
    [InlineData("opposite")]
    public void AResultJoinedToAConstantThatKeepsItOrTestedAgainstZeroStillNarrows(string shape)
    {
        Code zero = I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0));
        Code[] positive = [Argument(1), zero, I(CilOperation.CompareGreaterThanSigned)];
        Code[] test = shape switch
        {
            "0 | test" => [zero, .. positive, I(CilOperation.BitwiseOr), I(CilOperation.Nop)],
            "test | 0" => [.. positive, zero, I(CilOperation.BitwiseOr), I(CilOperation.Nop)],
            "1 & test" => [I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), .. positive, I(CilOperation.BitwiseAnd),
                I(CilOperation.Nop)],
            "test & 3" => [.. positive, I(CilOperation.LoadInt32, new CilOperand.ConstantI4(3)), I(CilOperation.BitwiseAnd),
                I(CilOperation.Nop)],
            _ => [Argument(1), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(CilOperation.CompareLessThanSigned),
                zero, I(CilOperation.CompareEqual), I(CilOperation.Nop)],
        };
        var proof = Prove([Int32, Int32], [],
            [
                .. test, I(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(11)),
                Argument(0), Argument(1), I(CilOperation.Divide), I(CilOperation.Return),
                Argument(0), Argument(1), I(CilOperation.Divide), I(CilOperation.Return),
            ]);
        Assert.False(NonZero(proof, 9));
        Assert.True(NonZero(proof, 13));
    }

    // (divisor > 0) == 0 is divisor <= 0, so only the edge not taken divides by a non-zero divisor; compared with one,
    // the result says nothing of the divisor.
    [Theory]
    [InlineData("zero", true)]
    [InlineData("one", false)]
    public void AGreaterThansResultComparedWithAConstant(string constant, bool fallthroughNonZero)
    {
        Code zero = I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0));
        Code[] other = constant switch
        {
            "zero" => [zero, I(CilOperation.Nop)],
            _ => [I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(CilOperation.Nop)],
        };
        var proof = Prove([Int32, Int32], [],
            [
                Argument(1), zero, I(CilOperation.CompareGreaterThanSigned), .. other,
                I(CilOperation.CompareEqual), I(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(11)),
                Argument(0), Argument(1), I(CilOperation.Divide), I(CilOperation.Return),
                Argument(0), Argument(1), I(CilOperation.Divide), I(CilOperation.Return),
            ]);

        Assert.Equal(fallthroughNonZero, NonZero(proof, 9));
        Assert.False(NonZero(proof, 13));
    }

    // divisor == 0 as ceq, of a divisor known not to be negative: the edge not taken holds one or more, the edge
    // taken zero, so divisor + 1 is one.
    [Fact]
    public void AnEqualitysResultNarrowsBothWays()
    {
        var proof = Prove([Int32, Int32], [],
            Argument(1), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            I(CilOperation.BranchIfLessThanSigned, new CilOperand.BranchTarget(17)),
            Argument(1), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(CilOperation.CompareEqual),
            I(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(11)),
            Argument(0), Argument(1), I(CilOperation.Divide), I(CilOperation.Return),
            Argument(0), Argument(1), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(CilOperation.Add),
            I(CilOperation.Divide), I(CilOperation.Return),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(CilOperation.Return));
        Assert.True(NonZero(proof, 9));
        Assert.True(NonZero(proof, 15));
    }

    // A result masked with an even constant, or joined to a value that may be one, says nothing of what it compared.
    [Theory]
    [InlineData(CilOperation.BitwiseAnd, 2)]
    [InlineData(CilOperation.BitwiseOr, 1)]
    public void AResultAConstantChangesNarrowsNothing(CilOperation join, int constant)
    {
        var proof = Prove([Int32, Int32], [],
            Argument(1), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(CilOperation.CompareGreaterThanSigned),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(constant)), I(join),
            I(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(10)),
            Argument(0), Argument(1), I(CilOperation.Divide), I(CilOperation.Return),
            Argument(0), Argument(1), I(CilOperation.Divide), I(CilOperation.Return));
        Assert.False(NonZero(proof, 8));
        Assert.False(NonZero(proof, 12));
    }

    // The compared slot is stored between the comparison and the branch, or the comparison is unsigned: nothing is
    // narrowed.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AComparisonOfAStoredSlotOrAnUnsignedOneNarrowsNothing(bool stored)
    {
        var proof = Prove([Int32, Int32, Int32], [],
            Argument(1), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            I(stored ? CilOperation.CompareGreaterThanSigned : CilOperation.CompareGreaterThanUnsigned),
            Argument(2), stored ? (CilOperation.StoreArgument, new CilOperand.Index(1)) : I(CilOperation.Pop),
            I(CilOperation.BranchIfFalse, new CilOperand.BranchTarget(10)),
            Argument(0), Argument(1), I(CilOperation.Divide), I(CilOperation.Return),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(CilOperation.Return));
        Assert.False(NonZero(proof, 8));
    }

    // A branch on a reference narrows nothing.
    [Fact]
    public void ABranchOnAReferenceNarrowsNothing()
    {
        var proof = Prove([Int32, Object], [],
            Argument(1), I(CilOperation.BranchIfFalse, new CilOperand.BranchTarget(6)),
            Argument(0), Argument(0), I(CilOperation.Divide), I(CilOperation.Return),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(CilOperation.Return));
        Assert.False(NonZero(proof, 4));
    }

    // Two counters that grow without bound widen past each other's bounds, then to their limits.
    [Fact]
    public void BoundsThatKeepGrowingWidenToTheirLimits()
    {
        var proof = Prove([Int32], [Int32, Int32],
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Local(CilOperation.StoreLocal, 0),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(2)), Local(CilOperation.StoreLocal, 1),
            Local(CilOperation.LoadLocal, 0), Local(CilOperation.LoadLocal, 1), I(CilOperation.Add), Local(CilOperation.StoreLocal, 0),
            Local(CilOperation.LoadLocal, 1), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(3)), I(CilOperation.Add),
            Local(CilOperation.StoreLocal, 1),
            Argument(0), I(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)),
            Argument(0), Local(CilOperation.LoadLocal, 0), I(CilOperation.Divide), I(CilOperation.Return));
        Assert.False(NonZero(proof, 16));
    }

    // An outer loop's counter keeps the bounds its own test gives it inside an inner loop that never writes it, however
    // many times the inner loop's own values widen first: for (n = 10; n <= 15; n++) { m = n - 1; for (i = 1; i <= m;
    // i++) x = arg0 / m; }, inside for (j = 1; j <= 240000; j++) at three levels, and with the inner loop also growing
    // a sum. m is 9 to 14 at the division; widening n there, as a join from outside the inner loop once did, lets it
    // grow past 14.
    [Theory]
    [InlineData(2, false)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(3, true)]
    public void AnOuterCounterKeepsItsBoundsInAnInnerLoop(int levels, bool sum)
    {
        var code = new CilBuilder();
        if (levels == 3)
        {
            code.Op(CilOperation.LoadInt32, 1).Local(CilOperation.StoreLocal, 0).Branch(CilOperation.Branch, "j test").Label("j");
        }
        code.Op(CilOperation.LoadInt32, 10).Local(CilOperation.StoreLocal, 1).Branch(CilOperation.Branch, "n test").Label("n")
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Subtract).Local(CilOperation.StoreLocal, 2)
            .Op(CilOperation.LoadInt32, 1).Local(CilOperation.StoreLocal, 3).Branch(CilOperation.Branch, "i test").Label("i")
            .Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadLocal, 2).Op(CilOperation.Divide).Local(CilOperation.StoreLocal, 4);
        if (sum)
        {
            code.Local(CilOperation.LoadLocal, 5).Local(CilOperation.LoadLocal, 3).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 5);
        }
        code.Local(CilOperation.LoadLocal, 3).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 3)
            .Label("i test").Local(CilOperation.LoadLocal, 3).Local(CilOperation.LoadLocal, 2)
            .Branch(CilOperation.BranchIfLessThanOrEqualSigned, "i")
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 1)
            .Label("n test").Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadInt32, 15)
            .Branch(CilOperation.BranchIfLessThanOrEqualSigned, "n");
        if (levels == 3)
        {
            code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0)
                .Label("j test").Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 240000)
                .Branch(CilOperation.BranchIfLessThanOrEqualSigned, "j");
        }
        var instructions = code.Local(CilOperation.LoadLocal, 4).Return().Build();

        var divide = instructions.First(static instruction => instruction.Operation == CilOperation.Divide).Offset;

        var stack = StackAt([Int32], [Int32, Int32, Int32, Int32, Int32, Int32],
            [.. instructions.Select(static instruction => (instruction.Operation, (CilOperand?)instruction.Operand))], divide);

        Assert.Equal(new IntegerRange(9, 14), stack[^1]);
    }

    // A bound that keeps growing around a loop widens to the nearest threshold another range at the head has, four times
    // at most, then straight to its type's limit, so the analysis ends however many thresholds there are: do { n++; }
    // while (n < 50), with locals holding 10, 20, 30, 40 and 60. n passes 10, 20, 30 and 40, then goes to int.MaxValue
    // rather than stopping at 60, so after the loop it is 50 or more with no upper bound.
    [Fact]
    public void AfterFourThresholdsAGrowingBoundGoesToItsLimit()
    {
        var code = new CilBuilder();
        foreach (var (local, value) in (ReadOnlySpan<(int, int)>)[(0, 0), (1, 10), (2, 20), (3, 30), (4, 40), (5, 60)])
        {
            code.Op(CilOperation.LoadInt32, value).Local(CilOperation.StoreLocal, local);
        }
        var instructions = code.Label("n")
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0)
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 50).Branch(CilOperation.BranchIfLessThanSigned, "n")
            .Local(CilOperation.LoadLocal, 0).Return().Build();

        var stack = StackAt([], [Int32, Int32, Int32, Int32, Int32, Int32],
            [.. instructions.Select(static instruction => (instruction.Operation, (CilOperand?)instruction.Operand))],
            instructions[^1].Offset);

        Assert.Equal(new IntegerRange(50, int.MaxValue), stack[^1]);
    }

    // A cycle entered at two of its blocks widens too, since a depth-first walk finds a back edge on every cycle: a counter
    // both blocks step grows to its limits, where it may be zero, and the analysis ends.
    [Fact]
    public void ACycleEnteredTwiceWidens()
    {
        var proof = Prove([Int32], [Int32],
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Local(CilOperation.StoreLocal, 0),
            Argument(0), I(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(8)),
            Local(CilOperation.LoadLocal, 0), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(CilOperation.Add),
            Local(CilOperation.StoreLocal, 0),
            Local(CilOperation.LoadLocal, 0), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(2)), I(CilOperation.Add),
            Local(CilOperation.StoreLocal, 0),
            Argument(0), I(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)),
            Argument(0), Local(CilOperation.LoadLocal, 0), I(CilOperation.Divide), I(CilOperation.Return));
        Assert.False(NonZero(proof, 16));
    }

    // A value on the stack across a loop's back edge widens with the loop.
    [Fact]
    public void StackValuesAcrossALoopWiden()
    {
        var proof = Prove([Int32], [],
            Argument(0), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(CilOperation.Add),
            Argument(0), I(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(2)),
            I(CilOperation.Duplicate), I(CilOperation.Pop), I(CilOperation.Divide), I(CilOperation.Return));
        Assert.False(NonZero(proof, 8));
    }

    // A handler starts with its slots holding any value: the local the try
    // set to 4 may be anything in the catch, while the division after the
    // region, which only the try's leave reaches, sees the 4.
    [Fact]
    public void HandlersStartKnowingNothing()
    {
        var proof = ProveBody([Int32], [Int32],
            [I(CilOperation.LoadInt32, new CilOperand.ConstantI4(4)), Local(CilOperation.StoreLocal, 0),
             Argument(0), Local(CilOperation.LoadLocal, 0), I(CilOperation.Divide), I(CilOperation.Pop),
             I(CilOperation.Leave, new CilOperand.BranchTarget(13)),
             I(CilOperation.Pop), Argument(0), Local(CilOperation.LoadLocal, 0), I(CilOperation.Divide), I(CilOperation.Pop),
             I(CilOperation.Rethrow),
             Argument(0), Local(CilOperation.LoadLocal, 0), I(CilOperation.Divide), I(CilOperation.Return)],
            regions: [new(CilExceptionRegionKind.Catch, 0, 7, 7, 6, null, null) { CatchTypeIdentity = Object }]);
        Assert.True(NonZero(proof, 4));
        Assert.False(NonZero(proof, 10));
        Assert.True(NonZero(proof, 15));
    }

    // An instance method's receiver is not an integer.
    [Fact]
    public void AnInstanceMethodsReceiverIsNotFollowed()
    {
        var proof = ProveBody([Int32], [],
            [Argument(1), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
             I(CilOperation.BranchIfLessThanSigned, new CilOperand.BranchTarget(7)),
             Argument(1), Argument(1), I(CilOperation.Divide), I(CilOperation.Return),
             I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(CilOperation.Return)],
            instance: true);
        Assert.True(NonZero(proof, 5));
    }

    // A float division is not an integer check, and a division unreachable
    // from the entry has no ranges.
    [Fact]
    public void FloatsAndUnreachableDivisionsKeepTheirChecks()
    {
        var proof = Prove([Int32], [],
            I(CilOperation.LoadFloat64, new CilOperand.ConstantF8(1)), I(CilOperation.LoadFloat64, new CilOperand.ConstantF8(2)),
            I(CilOperation.Divide), I(CilOperation.Pop),
            Argument(0), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(3)), I(CilOperation.Divide), I(CilOperation.Return),
            Argument(0), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(3)), I(CilOperation.Divide), I(CilOperation.Return));
        Assert.False(NonZero(proof, 2));
        Assert.True(NonZero(proof, 6));
        Assert.False(NonZero(proof, 10));
    }

    // A method whose blocks times slots pass the budget is not analyzed: its states would hold every slot at every
    // block. One fewer block is analyzed.
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void AMethodPastTheSlotBudgetIsNotAnalyzed(int extraBlocks, bool analyzed)
    {
        const int locals = 4095;
        var blocks = (int)(RangeSlotPlanner.MaximumSlotRanges / (locals + 1)) + extraBlocks;
        var code = new List<CilInstruction>();
        for (var block = 0; block < blocks - 1; block++)
        {
            code.Add(new(code.Count, code.Count + 1, CilOperation.LoadArgument, new CilOperand.Index(0)));
            code.Add(new(code.Count, code.Count + 1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(code.Count + 1)));
        }
        code.Add(new(code.Count, code.Count + 1, CilOperation.Return, new CilOperand.None()));
        var graph = Validator().Validate(new ControlFlowGraphBuilderFactory().Create().Build(new CilMethodBody(
            new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Chain", true,
                new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [Int32]), 1),
            1, [.. Enumerable.Repeat(CliValueKind.I4, locals)], [.. code])));

        var stacks = IntegerRangeAnalysisFactory.Create(new StackEffectResolver(new Calls()), NoDeclaredValueRanges.Instance)
            .StacksAt(graph, new HashSet<int> { 1 });

        Assert.Equal(blocks, graph.Graph.ReachableBlocks.Count);
        Assert.Equal(analyzed, stacks.ContainsKey(1));
    }

    // `if ((uint)x < 10u) read x`: only the analysis for unsigned tests knows what x is there.
    [Fact]
    public void AnUnsignedTestNarrowsOnlyWhereAskedFor()
    {
        var graph = Validator().Validate(new ControlFlowGraphBuilderFactory().Create().Build(new CilMethodBody(
            new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Test", true, new MethodSignatureModel(Int32, [Int32]), 1), 2, [],
            [
                .. ((Code[])
                [
                    Argument(0), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(10)), I(CilOperation.BranchIfLessThanUnsigned, new CilOperand.BranchTarget(5)),
                    I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(CilOperation.Return), Argument(0), I(CilOperation.Return),
                ]).Select(static (code, index) => new CilInstruction(index, index + 1, code.Operation, code.Operand ?? new CilOperand.None())),
            ])));
        var effects = new StackEffectResolver(new Calls());

        IntegerRange? Read(IntegerRangeAnalysis analysis) => analysis.StacksAt(graph, new HashSet<int> { 6 })[6][^1];

        Assert.Equal(new IntegerRange(0, 9), Read(IntegerRangeAnalysisFactory.CreateForUnsignedTests(effects, NoDeclaredValueRanges.Instance)));
        Assert.Equal(IntegerRange.Int32, Read(IntegerRangeAnalysisFactory.Create(effects, NoDeclaredValueRanges.Instance)));
    }

    [Fact]
    public void TheEliminatorAndAnalysisRequireTheirInputs()
    {
        var ranges = IntegerRangeAnalysisFactory.Create(new StackEffectResolver(new Calls()), NoDeclaredValueRanges.Instance);
        var graph = Validator().Validate(new ControlFlowGraphBuilderFactory().Create().Build(new CilMethodBody(
            new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Empty", true,
                new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), []), 1),
            0, [], [new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())])));
        Assert.Throws<ArgumentNullException>(() =>
            new IntegerCheckEliminator(new ControlFlowGraphBuilderFactory().Create(), Validator(), ranges, DivRems(), Guards(), true).Rewrite(null!));
        Assert.Throws<ArgumentNullException>(() =>
            new IntegerCheckEliminator(new ControlFlowGraphBuilderFactory().Create(), Validator(), ranges, null!, Guards(), true));
        Assert.Throws<ArgumentNullException>(() =>
            new IntegerCheckEliminator(new ControlFlowGraphBuilderFactory().Create(), Validator(), ranges, DivRems(), null!, true));
        Assert.Throws<ArgumentNullException>(() => new IntegerDivRemCalls(null!, new Intrinsics()));
        Assert.Throws<ArgumentNullException>(() => new IntegerDivRemCalls(new Calls(), null!));
        Assert.Throws<ArgumentNullException>(() => DivRems().ElementOf(null!));
        Assert.Throws<ArgumentNullException>(() => ranges.StacksAt(null!, new HashSet<int>()));
        Assert.Throws<ArgumentNullException>(() => ranges.StacksAt(graph, null!));
    }

    // A DivRem call checks its operands as a division does, so its proof is a division's: a divisor kept from zero, and for
    // int, long and nint one kept from -1. Unsigned and narrow elements never overflow, so nothing proves that for them.
    // A call to another method is no check.
    [Theory]
    [InlineData("i4", 100, true, true)]
    [InlineData("i4", 0, false, true)]
    [InlineData("i4", -1, true, false)]
    [InlineData("u4", -1, true, false)]
    [InlineData("i2", 7, true, false)]
    public void ADivRemCallIsProvenAsADivision(string element, int divisor, bool nonZero, bool noOverflow)
    {
        var type = CliTypeIdentity.Primitive(element, CliValueKind.I4);
        var proof = Prove([type], [],
            Argument(0), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(divisor)),
            I(CilOperation.Call, new CilOperand.MethodInstance(DivRem("DivRem", type))), I(CilOperation.Pop),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(CilOperation.Return));

        Assert.Equal(nonZero, NonZero(proof, 2));
        Assert.Equal(noOverflow, NonOverflowing(proof, 2));
    }

    [Fact]
    public void ACallToAnotherMethodIsNoCheck()
    {
        var proof = Prove([Int32], [],
            Argument(0), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(100)),
            I(CilOperation.Call, new CilOperand.MethodInstance(DivRem("Other", Int32))), I(CilOperation.Pop),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(CilOperation.Return));

        Assert.Null(proof);
        Assert.Null(DivRems().ElementOf(new CilInstruction(0, 1, CilOperation.Call, new CilOperand.None())));
        Assert.Null(DivRems().ElementOf(new CilInstruction(0, 1, CilOperation.CallVirtual,
            new CilOperand.MethodInstance(DivRem("DivRem", Int32)))));
    }

    // A branch on an argument or local proves it non-zero where only its non-zero edge leads and nothing on the way
    // stores to it; the division must read the slot itself. Each body divides argument 1 by the slot at the given offset.
    public static TheoryData<string, Code[], int, bool> Guarded => new()
    {
        { "brfalse, fall-through divides", [Argument(0), Branch(CilOperation.BranchIfFalse, 6), Argument(1), Argument(0), I(CilOperation.Divide),
            I(CilOperation.Return), Constant(0), I(CilOperation.Return)], 4, true },
        { "brtrue, target divides, a store on the zero edge", [Argument(0), Branch(CilOperation.BranchIfTrue, 6), Constant(0),
            Store(CilOperation.StoreArgument, 0), Constant(0), I(CilOperation.Return), Argument(1), Argument(0), I(CilOperation.Divide),
            I(CilOperation.Return)], 8, true },
        { "the zero edge divides", [Argument(0), Branch(CilOperation.BranchIfTrue, 6), Argument(1), Argument(0), I(CilOperation.Divide),
            I(CilOperation.Return), Constant(0), I(CilOperation.Return)], 4, false },
        { "stored after the test", [Argument(0), Branch(CilOperation.BranchIfFalse, 8), Constant(0), Store(CilOperation.StoreArgument, 0),
            Argument(1), Argument(0), I(CilOperation.Divide), I(CilOperation.Return), Constant(0), I(CilOperation.Return)], 6, false },
        { "a local stored in both arms before the test", [Argument(1), Branch(CilOperation.BranchIfFalse, 5), Constant(3),
            Store(CilOperation.StoreLocal, 0), Branch(CilOperation.Branch, 7), Argument(0), Store(CilOperation.StoreLocal, 0),
            Local(CilOperation.LoadLocal, 0), Branch(CilOperation.BranchIfFalse, 13), Argument(1), Local(CilOperation.LoadLocal, 0),
            I(CilOperation.Divide), I(CilOperation.Return), Constant(0), I(CilOperation.Return)], 11, true },
        { "its address taken", [Argument(0), Branch(CilOperation.BranchIfFalse, 8), I(CilOperation.LoadArgumentAddress, new CilOperand.Index(0)),
            I(CilOperation.Pop), Argument(1), Argument(0), I(CilOperation.Divide), I(CilOperation.Return), Constant(0), I(CilOperation.Return)], 6, false },
        { "another way in", [Argument(1), Branch(CilOperation.BranchIfTrue, 5), Argument(0), Branch(CilOperation.BranchIfFalse, 9),
            I(CilOperation.Nop), Argument(1), Argument(0), I(CilOperation.Divide), I(CilOperation.Return), Constant(0), I(CilOperation.Return)], 7, false },
        { "a computed divisor", [Argument(0), Branch(CilOperation.BranchIfFalse, 8), Argument(1), Argument(0), Constant(1), I(CilOperation.Add),
            I(CilOperation.Divide), I(CilOperation.Return), Constant(0), I(CilOperation.Return)], 6, false },
        { "another slot tested", [Argument(0), Branch(CilOperation.BranchIfFalse, 6), Argument(0), Argument(1), I(CilOperation.Divide),
            I(CilOperation.Return), Constant(0), I(CilOperation.Return)], 4, false },
        { "a branch to the next instruction", [Argument(0), Branch(CilOperation.BranchIfFalse, 2), Argument(1), Argument(0), I(CilOperation.Divide),
            I(CilOperation.Return)], 4, false },
        { "a loop that stores before its test", [Argument(0), Store(CilOperation.StoreLocal, 0), Local(CilOperation.LoadLocal, 0),
            Branch(CilOperation.BranchIfFalse, 9), Argument(1), Local(CilOperation.LoadLocal, 0), I(CilOperation.Divide),
            Store(CilOperation.StoreArgument, 1), Branch(CilOperation.Branch, 0), Constant(0), I(CilOperation.Return)], 6, true },
        { "a loop that stores after its division", [Argument(0), Store(CilOperation.StoreLocal, 0), Local(CilOperation.LoadLocal, 0),
            Branch(CilOperation.BranchIfFalse, 9), Argument(1), Local(CilOperation.LoadLocal, 0), I(CilOperation.Divide),
            Store(CilOperation.StoreLocal, 0), Branch(CilOperation.Branch, 2), Constant(0), I(CilOperation.Return)], 6, false },
        { "a test whose non-zero edge enters the method", [Argument(1), Argument(0), I(CilOperation.Divide), Store(CilOperation.StoreArgument, 1),
            Argument(0), Branch(CilOperation.BranchIfTrue, 0), Constant(0), I(CilOperation.Return)], 2, false },
    };

    [Theory]
    [MemberData(nameof(Guarded))]
    public void ABranchOnTheDivisorsSlotProvesItNonZero(string shape, Code[] code, int division, bool nonZero)
    {
        Assert.True(nonZero == NonZero(Prove([Int32, Int32], [Int32], code), division), shape);
    }

    // The divisor is argument 0. A handler or filter that stores it can run between the test and the division: a finally
    // between a leave and its target, a catch or filter whenever the protected block throws.
    public static TheoryData<string, Code[], CilExceptionRegion, int, bool> GuardedAcrossHandlers => new()
    {
        { "a finally stores the divisor", [Argument(0), Branch(CilOperation.BranchIfFalse, 11), I(CilOperation.Nop),
            Branch(CilOperation.Leave, 7), Constant(0), Store(CilOperation.StoreArgument, 0), I(CilOperation.EndFinally), Argument(1),
            Argument(0), I(CilOperation.Divide), I(CilOperation.Return), Constant(0), I(CilOperation.Return)],
            new(CilExceptionRegionKind.Finally, 2, 2, 4, 3, null, null), 9, false },
        { "a finally stores another argument", [Argument(0), Branch(CilOperation.BranchIfFalse, 11), I(CilOperation.Nop),
            Branch(CilOperation.Leave, 7), Constant(0), Store(CilOperation.StoreArgument, 1), I(CilOperation.EndFinally), Argument(1),
            Argument(0), I(CilOperation.Divide), I(CilOperation.Return), Constant(0), I(CilOperation.Return)],
            new(CilExceptionRegionKind.Finally, 2, 2, 4, 3, null, null), 9, true },
        { "a catch stores the divisor", [Argument(0), Branch(CilOperation.BranchIfFalse, 12), I(CilOperation.Nop),
            Branch(CilOperation.Leave, 8), I(CilOperation.Pop), Constant(0), Store(CilOperation.StoreArgument, 0), Branch(CilOperation.Leave, 8),
            Argument(1), Argument(0), I(CilOperation.Divide), I(CilOperation.Return), Constant(0), I(CilOperation.Return)],
            new(CilExceptionRegionKind.Catch, 2, 2, 4, 4, null, null) { CatchTypeIdentity = Object }, 10, false },
        { "a catch that ends the method stores the divisor", [Argument(0), Branch(CilOperation.BranchIfFalse, 8), I(CilOperation.Nop),
            Branch(CilOperation.Leave, 4), Argument(1), Argument(0), I(CilOperation.Divide), I(CilOperation.Return), Constant(0),
            I(CilOperation.Return), I(CilOperation.Pop), Constant(0), Store(CilOperation.StoreArgument, 0), Branch(CilOperation.Leave, 4)],
            new(CilExceptionRegionKind.Catch, 2, 2, 10, 4, null, null) { CatchTypeIdentity = Object }, 6, false },
        { "a filter stores the divisor", [Argument(0), Branch(CilOperation.BranchIfFalse, 15), I(CilOperation.Nop),
            Branch(CilOperation.Leave, 11), I(CilOperation.Pop), Constant(0), Store(CilOperation.StoreArgument, 0), Constant(1),
            I(CilOperation.EndFilter), I(CilOperation.Pop), Branch(CilOperation.Leave, 11), Argument(1), Argument(0), I(CilOperation.Divide),
            I(CilOperation.Return), Constant(0), I(CilOperation.Return)],
            new(CilExceptionRegionKind.Filter, 2, 2, 9, 2, null, 4), 13, false },
    };

    [Theory]
    [MemberData(nameof(GuardedAcrossHandlers))]
    public void AStoreInAHandlerOrFilterRulesItsSlotOut(string shape, Code[] code, CilExceptionRegion region, int division, bool nonZero)
    {
        Assert.True(nonZero == NonZero(ProveBody([Int32, Int32], [Int32], code, [region]), division), shape);
    }

    [Fact]
    public void TheGuardedDivisorProverRejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => GuardedDivisorProverFactory.Create(null!));
        var body = new CilMethodBody(new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Empty", true,
                new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), []), 1),
            0, [], [new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())]);
        var controlFlow = Validator().Validate(new ControlFlowGraphBuilderFactory().Create().Build(body));
        Assert.Throws<ArgumentNullException>(() => Guards().Prove(null!, new HashSet<int>()));
        Assert.Throws<ArgumentNullException>(() => Guards().Prove(controlFlow, null!));
        Assert.Empty(Guards().Prove(controlFlow, new HashSet<int> { 0 }));
    }

    private static Code Branch(CilOperation operation, int target) => (operation, new CilOperand.BranchTarget(target));

    private static Code Constant(int value) => (CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static Code Store(CilOperation operation, int index) => (operation, new CilOperand.Index(index));

    private static IntegerDivRemCalls DivRems() => new(new Calls(), new Intrinsics());

    private static IGuardedDivisorProver Guards() =>
        GuardedDivisorProverFactory.Create(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()));

    // A static method of two operands of one type, returning both results: DivRem's shape.
    private static MethodInstanceModel DivRem(string name, CliTypeIdentity element)
    {
        var signature = new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.ValueType), [element, element]);
        var definition = new MethodDefinitionModel(new(Assembly, name == "DivRem" ? 0x06000003 : 0x06000004),
            new(Assembly, 0x02000002), name, true, signature, 1);
        return new(definition, CliTypeIdentity.Named(Assembly, "System", "Math", isValueType: false), [], signature);
    }

    private static bool NonZero(IntegerCheckProof? proof, int offset) => proof?.NonZeroDivisors.Contains(offset) == true;

    private static bool NonOverflowing(IntegerCheckProof? proof, int offset) => proof?.NonOverflowing.Contains(offset) == true;

    private static IntegerCheckProof? Prove(CliTypeIdentity[] parameters, CliTypeIdentity[] locals, params Code[] code) =>
        ProveBody(parameters, locals, code);

    // The ranges of the values on the stack as the instruction at the offset runs, of a static method returning an int32.
    private static ImmutableArray<IntegerRange?> StackAt(CliTypeIdentity[] parameters, CliTypeIdentity[] locals, Code[] code, int offset)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Probe", true,
            new MethodSignatureModel(Int32, [.. parameters]), 1);
        var body = new CilMethodBody(method, 8, [.. locals.Select(static local => local.StackKind)],
            [.. code.Select(static (instruction, index) =>
                new CilInstruction(index, index + 1, instruction.Operation, instruction.Operand ?? new CilOperand.None()))])
        {
            LocalSignatureTypes = [.. locals],
        };
        var graph = Validator().Validate(new ControlFlowGraphBuilderFactory().Create().Build(body));
        return IntegerRangeAnalysisFactory.Create(new StackEffectResolver(new Calls()), NoDeclaredValueRanges.Instance)
            .StacksAt(graph, new HashSet<int> { offset })[offset];
    }

    private static IntegerCheckProof? ProveBody(CliTypeIdentity[] parameters, CliTypeIdentity[] locals, Code[] code,
        CilExceptionRegion[]? regions = null, CliTypeIdentity? returns = null, bool instance = false)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Probe", !instance,
            new MethodSignatureModel(returns ?? Int32, [.. parameters]), 1);
        var body = new CilMethodBody(method, 8, [.. locals.Select(static local => local.StackKind)],
            [.. code.Select(static (instruction, index) =>
                new CilInstruction(index, index + 1, instruction.Operation, instruction.Operand ?? new CilOperand.None()))])
        {
            LocalSignatureTypes = [.. locals],
            ExceptionRegions = [.. regions ?? []],
        };
        var kindRanges = IntegerRangeAnalysisFactory.Create(new StackEffectResolver(new Calls()), NoDeclaredValueRanges.Instance);
        return new IntegerCheckEliminator(new ControlFlowGraphBuilderFactory().Create(), Validator(), kindRanges,
            DivRems(), Guards(), true).Rewrite(body).IntegerCheckProof;
    }

    private static ITypedStackValidator Validator() =>
        new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(new Repository(), new Repository(), new Repository());

    private static Code I(CilOperation operation, CilOperand? operand = null) => (operation, operand);

    private static Code Argument(int index) => (CilOperation.LoadArgument, new CilOperand.Index(index));

    private static Code Local(CilOperation operation, int index) => (operation, new CilOperand.Index(index));

    private static MethodInstanceModel Method(string name, CliTypeIdentity returns)
    {
        var signature = new MethodSignatureModel(returns, []);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000002), new(Assembly, 0x02000002), name, true, signature, 1);
        return new(definition, CliTypeIdentity.Named(Assembly, "Fixture", "Owner", isValueType: false), [], signature);
    }

    // DivRem is the integer DivRem intrinsic; no other method is one.
    private sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = RuntimeIntrinsic.IntegerDivRem;
            return method.MetadataToken == 0x06000003;
        }
    }

    private sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance method ? method.Value : null;
    }

    private sealed class Repository : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new NotSupportedException();

        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }
}
