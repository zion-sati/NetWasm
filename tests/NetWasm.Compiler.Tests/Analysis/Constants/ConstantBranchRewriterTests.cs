// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

public sealed class ConstantBranchRewriterTests
{
    [Fact]
    public void UnknownAssignmentInvalidatesAnEarlierLocalConstant()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(3, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(4, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Instruction(5, CilOperation.Return));

        Assert.Same(body, Rule(body).Rewrite(body));
    }

    // The null an unwritten reference-typed static field folds to decides the branches on it.
    [Theory]
    [InlineData(CilOperation.BranchIfTrue, false)]
    [InlineData(CilOperation.BranchIfFalse, true)]
    public void FoldsBranchesOnANullReference(CilOperation branch, bool taken)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadNull),
            Instruction(1, branch, new CilOperand.BranchTarget(3)),
            Instruction(2, CilOperation.Return),
            Instruction(3, CilOperation.Return));

        var rewritten = Rule(body).Rewrite(body);

        Assert.Equal(CilOperation.Nop, rewritten.Instructions[0].Operation);
        Assert.Equal(taken ? CilOperation.Branch : CilOperation.Nop, rewritten.Instructions[1].Operation);
    }

    // `field ?? fallback`: the dup the branch reads goes, and the null it copied stays for the fallthrough's pop.
    [Fact]
    public void FoldsTheNullCoalescingBranchOnADuplicatedNull()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadNull),
            Instruction(1, CilOperation.Duplicate),
            Instruction(2, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(5)),
            Instruction(3, CilOperation.Pop),
            Instruction(4, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(5, CilOperation.Return));

        var rewritten = Rule(body).Rewrite(body);

        Assert.Equal(CilOperation.LoadNull, rewritten.Instructions[0].Operation);
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[1].Operation);
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[2].Operation);
        Assert.Equal(CilOperation.Pop, rewritten.Instructions[3].Operation);
    }

    // `fixed (byte* p = array)` with a null array: the dup the local takes stays, so when the branch folds the
    // null it copied away, the dup pushes the null itself.
    [Fact]
    public void ADupStillReadAfterItsFoldedSourcePushesTheNullItself()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadNull),
            Instruction(1, CilOperation.Duplicate),
            Instruction(2, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(3, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(5)),
            Instruction(4, CilOperation.Return),
            Instruction(5, CilOperation.Return));

        var rewritten = Rule(body).Rewrite(body);

        Assert.Equal(
            [CilOperation.Nop, CilOperation.LoadNull, CilOperation.StoreLocal, CilOperation.Branch],
            rewritten.Instructions.Take(4).Select(static instruction => instruction.Operation));
    }

    // A dup folded before the null it copied stays folded.
    [Fact]
    public void ADupFoldedBeforeItsSourceStaysFolded()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadNull),
            Instruction(1, CilOperation.Duplicate),
            Instruction(2, CilOperation.LoadNull),
            Instruction(3, CilOperation.CompareEqual),
            Instruction(4, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(5, CilOperation.LoadNull),
            Instruction(6, CilOperation.CompareEqual),
            Instruction(7, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(9)),
            Instruction(8, CilOperation.Return),
            Instruction(9, CilOperation.Return));

        var rewritten = Rule(body).Rewrite(body);

        Assert.Equal(
            [CilOperation.Nop, CilOperation.Nop, CilOperation.Nop, CilOperation.LoadInt32, CilOperation.StoreLocal,
                CilOperation.Nop, CilOperation.Nop, CilOperation.Branch],
            rewritten.Instructions.Take(8).Select(static instruction => instruction.Operation));
    }

    // `field != null` compiles to cgt.un against null.
    [Fact]
    public void FoldsAnUnsignedComparisonOfTwoNulls()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadNull),
            Instruction(1, CilOperation.LoadNull),
            Instruction(2, CilOperation.CompareGreaterThanUnsigned),
            Instruction(3, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(5)),
            Instruction(4, CilOperation.Return),
            Instruction(5, CilOperation.Return));

        var rewritten = Rule(body).Rewrite(body);

        Assert.Equal(CilOperation.Branch, rewritten.Instructions[3].Operation);
        Assert.All(rewritten.Instructions.Take(3), instruction => Assert.Equal(CilOperation.Nop, instruction.Operation));
    }

    // Whatever x is, x <u 0 is never true and x >=u 0 always is: the 0's push pops x, and the branch goes or always
    // jumps. Against any other constant the branch waits for x.
    [Theory]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, 0, false)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 0, true)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, 1, null)]
    [InlineData(CilOperation.BranchIfLessThanSigned, 0, null)]
    public void FoldsAnUnsignedComparisonWithZero(CilOperation branch, int right, bool? taken)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(right)),
            Instruction(2, branch, new CilOperand.BranchTarget(4)),
            Instruction(3, CilOperation.Return),
            Instruction(4, CilOperation.Return));

        var rewritten = Rule(body).Rewrite(body);

        if (taken is not { } jumps)
        {
            Assert.Same(body, rewritten);
            return;
        }
        Assert.Equal(CilOperation.Pop, rewritten.Instructions[1].Operation);
        Assert.Equal(jumps ? CilOperation.Branch : CilOperation.Nop, rewritten.Instructions[2].Operation);
    }

    // A branch decided on two constants leaves alone what was pushed before them: a 0 still on the stack under its
    // operands (a call's argument) is no operand of x <u 0, and stays.
    [Theory]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, true)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, false)]
    public void ABranchOnTwoConstantsLeavesAZeroPushedBeforeThemAlone(CilOperation branch, bool taken)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(16)),
            Instruction(3, branch, new CilOperand.BranchTarget(5)),
            Instruction(4, CilOperation.Nop),
            Instruction(5, CilOperation.Pop),
            Instruction(6, CilOperation.Return));

        var rewritten = Rule(body).Rewrite(body);

        Assert.Equal(body.Instructions[0], rewritten.Instructions[0]);
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[1].Operation);
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[2].Operation);
        Assert.Equal(taken ? CilOperation.Branch : CilOperation.Nop, rewritten.Instructions[3].Operation);
    }

    // A null stored to a local decides the branches on the local's loads, as an earlier pass leaves a static field read
    // once and kept in a local; the store stays, and a load is never turned into an int32 constant.
    [Fact]
    public void FoldsBranchesOnANullStoredToALocal()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadNull),
            Instruction(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(2, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Instruction(3, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(6)),
            Instruction(4, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Instruction(5, CilOperation.Return),
            Instruction(6, CilOperation.Return));

        var rewritten = Rule(body).Rewrite(body);

        Assert.Equal(CilOperation.StoreLocal, rewritten.Instructions[1].Operation);
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[2].Operation);
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[3].Operation);
        Assert.Equal(CilOperation.LoadLocal, rewritten.Instructions[4].Operation);
    }

    // A null pushed in one block and stored to a local in another decides the branch on the local's load, as an
    // inlined callee's guard reads an argument pushed before the bounds checks of the arguments after it.
    [Fact]
    public void FoldsABranchOnANullStoredInALaterBlock()
    {
        var body = new CilMethodBody(Method().Definition, 4, [CliValueKind.ManagedReference], [
            Instruction(0, CilOperation.LoadNull),
            Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(2, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)),
            Instruction(3, CilOperation.Nop),
            Instruction(4, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(5, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Instruction(6, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(9)),
            Instruction(7, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(8, CilOperation.Return),
            Instruction(9, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
            Instruction(10, CilOperation.Return)]);

        var rewritten = Rule(body).Rewrite(body);

        Assert.Equal(CilOperation.StoreLocal, rewritten.Instructions[4].Operation);
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[5].Operation);
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[6].Operation);
    }

    // An argument every path stores the same constant to decides its branches as a local would: a specialized copy
    // stores its constant argument at entry, and an int32 argument's loads become the int32.
    [Theory]
    [InlineData(CilOperation.LoadNull, CilOperation.BranchIfTrue, CilOperation.Nop)]
    [InlineData(CilOperation.LoadString, CilOperation.BranchIfFalse, CilOperation.Nop)]
    [InlineData(CilOperation.LoadInt32, CilOperation.BranchIfTrue, CilOperation.Branch)]
    public void FoldsABranchOnAStoredArgument(CilOperation stored, CilOperation branch, CilOperation folded)
    {
        var definition = Method().Definition with
        {
            Signature = stored == CilOperation.LoadInt32
                ? MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4, CliValueKind.I4)
                : Method().Definition.Signature,
        };
        var body = new CilMethodBody(definition, 4, [CliValueKind.I4], [
            stored switch
            {
                CilOperation.LoadString => Instruction(0, stored, new CilOperand.UserString("x")),
                CilOperation.LoadInt32 => Instruction(0, stored, new CilOperand.ConstantI4(3)),
                _ => Instruction(0, stored),
            },
            Instruction(1, CilOperation.StoreArgument, new CilOperand.Index(1)),
            Instruction(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(3, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(5)),
            Instruction(4, CilOperation.Nop),
            Instruction(5, CilOperation.LoadArgument, new CilOperand.Index(1)),
            Instruction(6, branch, new CilOperand.BranchTarget(9)),
            Instruction(7, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(8, CilOperation.Return),
            Instruction(9, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
            Instruction(10, CilOperation.Return)]);

        var rewritten = Rule(body).Rewrite(body);

        Assert.Equal(CilOperation.StoreArgument, rewritten.Instructions[1].Operation);
        Assert.Equal(folded, rewritten.Instructions[6].Operation);
    }

    // A null never compares with an integer constant, which verifiable IL does not do.
    [Fact]
    public void DoesNotCompareANullWithAnInteger()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadNull),
            Instruction(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(2, CilOperation.CompareEqual),
            Instruction(3, CilOperation.Return));

        Assert.Same(body, Rule(body).Rewrite(body));
    }

    [Fact]
    public void RejectsMissingGraphBuilderAndBody()
    {
        var body = Body(Instruction(0, CilOperation.Return));
        Assert.Throws<ArgumentNullException>(() => new ConstantBranchRewriter(null!, Flow(), new IntegerComparisonOperationDecider()));
        Assert.Throws<ArgumentNullException>(() => new ConstantBranchRewriter(Graph(body), null!, new IntegerComparisonOperationDecider()));
        Assert.Throws<ArgumentNullException>(() => new ConstantBranchRewriter(Graph(body), Flow(), null!));
        Assert.Throws<ArgumentNullException>(() => Rule(body).Rewrite(null!));
    }

    [Theory]
    [InlineData(0, CilOperation.BranchIfTrue, false)]
    [InlineData(1, CilOperation.BranchIfTrue, true)]
    [InlineData(-1, CilOperation.BranchIfTrue, true)]
    [InlineData(0, CilOperation.BranchIfFalse, true)]
    [InlineData(1, CilOperation.BranchIfFalse, false)]
    public void FoldsBlockLocalBooleanCopies(int value, CilOperation branch, bool taken)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(value)),
            Instruction(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(2, CilOperation.Nop),
            Instruction(3, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Instruction(4, branch, new CilOperand.BranchTarget(6)),
            Instruction(5, CilOperation.Return),
            Instruction(6, CilOperation.Return));
        var rule = Rule(body);

        var rewritten = rule.Rewrite(body);

        Assert.Equal(CilOperation.StoreLocal, rewritten.Instructions[1].Operation);
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[3].Operation);
        Assert.Equal(taken ? CilOperation.Branch : CilOperation.Nop, rewritten.Instructions[4].Operation);
        Assert.Equal(body.Instructions[4].SourceOffset, rewritten.Instructions[4].SourceOffset);
    }

    [Theory]
    [InlineData(CilOperation.Add, 7, 5, 12)]
    [InlineData(CilOperation.Subtract, int.MinValue, 1, int.MaxValue)]
    [InlineData(CilOperation.Multiply, 16, -2, -32)]
    [InlineData(CilOperation.Divide, -7, 2, -3)]
    [InlineData(CilOperation.Remainder, -7, 2, -1)]
    [InlineData(CilOperation.DivideUnsigned, -2, 2, int.MaxValue)]
    [InlineData(CilOperation.RemainderUnsigned, -1, 10, 5)]
    [InlineData(CilOperation.BitwiseAnd, 12, 10, 8)]
    [InlineData(CilOperation.BitwiseOr, 12, 10, 14)]
    [InlineData(CilOperation.BitwiseXor, 12, 10, 6)]
    [InlineData(CilOperation.ShiftLeft, 1, 33, 2)]
    [InlineData(CilOperation.ShiftRightSigned, -64, 34, -16)]
    [InlineData(CilOperation.ShiftRightUnsigned, -64, 28, 15)]
    [InlineData(CilOperation.CompareGreaterThanSigned, -1, 0, 0)]
    [InlineData(CilOperation.CompareGreaterThanUnsigned, -1, 0, 1)]
    [InlineData(CilOperation.CompareLessThanSigned, -1, 0, 1)]
    [InlineData(CilOperation.CompareLessThanUnsigned, -1, 0, 0)]
    public void FoldsBinaryOperationsOnConstants(CilOperation operation, int left, int right, int expected)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(left)),
            Instruction(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(right)),
            Instruction(2, operation),
            Instruction(3, CilOperation.Return));

        var rewritten = new ConstantBranchRewriter(Graph(body), Flow(), new IntegerComparisonOperationDecider()).Rewrite(body);

        Assert.Equal(CilOperation.Nop, rewritten.Instructions[0].Operation);
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[1].Operation);
        Assert.Equal(CilOperation.LoadInt32, rewritten.Instructions[2].Operation);
        Assert.Equal(new CilOperand.ConstantI4(expected), rewritten.Instructions[2].Operand);
    }

    // Each of these throws at run time, so it stays.
    [Theory]
    [InlineData(CilOperation.Divide, 1, 0)]
    [InlineData(CilOperation.Remainder, 1, 0)]
    [InlineData(CilOperation.DivideUnsigned, 1, 0)]
    [InlineData(CilOperation.RemainderUnsigned, 1, 0)]
    [InlineData(CilOperation.Divide, int.MinValue, -1)]
    [InlineData(CilOperation.Remainder, int.MinValue, -1)]
    public void KeepsOperationsThatThrow(CilOperation operation, int left, int right)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(left)),
            Instruction(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(right)),
            Instruction(2, operation),
            Instruction(3, CilOperation.Return));

        Assert.Same(body, new ConstantBranchRewriter(Graph(body), Flow(), new IntegerComparisonOperationDecider()).Rewrite(body));
    }

    [Theory]
    [InlineData(CilOperation.Negate, 5, -5)]
    [InlineData(CilOperation.Negate, int.MinValue, int.MinValue)]
    [InlineData(CilOperation.OnesComplement, 5, -6)]
    public void FoldsUnaryOperationsOnConstants(CilOperation operation, int value, int expected)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(value)),
            Instruction(1, operation),
            Instruction(2, CilOperation.Return));

        var rewritten = new ConstantBranchRewriter(Graph(body), Flow(), new IntegerComparisonOperationDecider()).Rewrite(body);

        Assert.Equal(CilOperation.Nop, rewritten.Instructions[0].Operation);
        Assert.Equal(new CilOperand.ConstantI4(expected), rewritten.Instructions[1].Operand);
    }

    [Theory]
    [InlineData(CilOperation.BranchIfEqual, 4, 4, true)]
    [InlineData(CilOperation.BranchIfNotEqual, 4, 4, false)]
    [InlineData(CilOperation.BranchIfGreaterThanSigned, -1, 2, false)]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned, -1, 2, true)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned, 2, 2, true)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 1, -1, false)]
    [InlineData(CilOperation.BranchIfLessThanSigned, -1, 2, true)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, -1, 2, false)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned, 3, 2, false)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, 2, -1, true)]
    public void FoldsTwoOperandBranchesOnConstants(CilOperation branch, int left, int right, bool taken)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(left)),
            Instruction(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(right)),
            Instruction(2, branch, new CilOperand.BranchTarget(4)),
            Instruction(3, CilOperation.Return),
            Instruction(4, CilOperation.Return));

        var rewritten = new ConstantBranchRewriter(Graph(body), Flow(), new IntegerComparisonOperationDecider()).Rewrite(body);

        Assert.Equal(CilOperation.Nop, rewritten.Instructions[0].Operation);
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[1].Operation);
        Assert.Equal(taken ? CilOperation.Branch : CilOperation.Nop, rewritten.Instructions[2].Operation);
    }

    [Theory]
    [InlineData(2, 2, 1)]
    [InlineData(2, 3, 0)]
    public void FoldsConstantEquality(int left, int right, int expected)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(left)),
            Instruction(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(right)),
            Instruction(2, CilOperation.CompareEqual),
            Instruction(3, CilOperation.Return));

        var rewritten = new ConstantBranchRewriter(Graph(body), Flow(), new IntegerComparisonOperationDecider()).Rewrite(body);

        Assert.Equal(CilOperation.Nop, rewritten.Instructions[0].Operation);
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[1].Operation);
        Assert.Equal(new CilOperand.ConstantI4(expected), rewritten.Instructions[2].Operand);
    }

    // Only a store or the local's address writes it: a call or a store through another address leaves the constant,
    // and a local whose address is taken is never followed.
    [Theory]
    [InlineData(CilOperation.Call, true)]
    [InlineData(CilOperation.StoreObject, true)]
    [InlineData(CilOperation.LoadLocalAddress, false)]
    public void KeepsLocalFactsAcrossEffectsThatCannotWriteTheLocal(CilOperation effect, bool folds)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            effect == CilOperation.LoadLocalAddress
                ? Instruction(2, effect, new CilOperand.Index(0))
                : Instruction(2, effect),
            Instruction(3, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Instruction(4, CilOperation.Return));

        var rewritten = new ConstantBranchRewriter(Graph(body), Flow(), new IntegerComparisonOperationDecider()).Rewrite(body);

        if (folds) Assert.Equal(CilOperation.LoadInt32, rewritten.Instructions[3].Operation);
        else Assert.Same(body, rewritten);
    }

    // A literal is a reference that is not null: brtrue on it always jumps and brfalse never does, as an inlined
    // callee's null test of the literal a caller passed.
    [Theory]
    [InlineData(CilOperation.BranchIfTrue, true)]
    [InlineData(CilOperation.BranchIfFalse, false)]
    public void FoldsBranchesOnALiteral(CilOperation branch, bool taken)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadString, new CilOperand.UserString("lit")),
            Instruction(1, branch, new CilOperand.BranchTarget(3)),
            Instruction(2, CilOperation.Return),
            Instruction(3, CilOperation.Return));

        var rewritten = Rule(body).Rewrite(body);

        Assert.Equal(CilOperation.Nop, rewritten.Instructions[0].Operation);
        Assert.Equal(taken ? CilOperation.Branch : CilOperation.Nop, rewritten.Instructions[1].Operation);
    }

    // A local every path stored a reference that is not null to decides the branch on its load: a literal, a new object
    // of a class, a new array of a length not known, or a literal on one path and an array of 3 on the other. A new
    // value of a value type is no reference.
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    public void FoldsABranchOnALocalHoldingANonNullReference(int producer, bool folds)
    {
        var literal = new[] { (CilOperation.LoadString, (CilOperand)new CilOperand.UserString("lit")), (CilOperation.Nop, new CilOperand.None()), (CilOperation.Nop, new CilOperand.None()) };
        (CilOperation, CilOperand)[] produced = producer switch
        {
            0 or 4 => literal,
            1 => [(CilOperation.LoadNull, new CilOperand.None()), (CilOperation.LoadNull, new CilOperand.None()),
                (CilOperation.NewObject, new CilOperand.MethodInstance(Method(2)))],
            2 => [(CilOperation.LoadNull, new CilOperand.None()), (CilOperation.LoadNull, new CilOperand.None()),
                (CilOperation.NewObject, new CilOperand.MethodInstance(Method(2) with
                {
                    DeclaringType = CliTypeIdentity.Named(ConstantRewriteTestSupport.Assembly, "Fixture", "Pair", true),
                }))],
            _ => [(CilOperation.LoadArgument, new CilOperand.Index(0)), (CilOperation.LoadArrayLength, new CilOperand.None()),
                (CilOperation.NewArray, new CilOperand.TypeIdentity(CliTypeIdentity.FromStackKind(CliValueKind.I4)))],
        };
        (CilOperation, CilOperand)[] other = producer == 4
            ? new[] { (CilOperation.LoadInt32, (CilOperand)new CilOperand.ConstantI4(3)),
                (CilOperation.NewArray, new CilOperand.TypeIdentity(CliTypeIdentity.FromStackKind(CliValueKind.I4))), (CilOperation.Nop, new CilOperand.None()) }
            : produced;
        var body = new CilMethodBody(Method().Definition, 4, [CliValueKind.ManagedReference], [
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(6)),
            .. produced.Select(static (step, index) => Instruction(2 + index, step.Item1, step.Item2)),
            Instruction(5, CilOperation.Branch, new CilOperand.BranchTarget(9)),
            .. other.Select(static (step, index) => Instruction(6 + index, step.Item1, step.Item2)),
            Instruction(9, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(10, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Instruction(11, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(14)),
            Instruction(12, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(13, CilOperation.Return),
            Instruction(14, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
            Instruction(15, CilOperation.Return)]);

        var rewritten = Rule(body).Rewrite(body);

        Assert.Equal(folds ? CilOperation.Nop : CilOperation.LoadLocal, rewritten.Instructions[10].Operation);
        Assert.Equal(folds ? CilOperation.Branch : CilOperation.BranchIfTrue, rewritten.Instructions[11].Operation);
    }

    // A reference that is not null is never a null: ceq says unequal and cgt.un puts the reference above the null, in
    // either order.
    [Theory]
    [InlineData(CilOperation.CompareEqual, false, 0)]
    [InlineData(CilOperation.CompareEqual, true, 0)]
    [InlineData(CilOperation.CompareGreaterThanUnsigned, false, 1)]
    [InlineData(CilOperation.CompareGreaterThanUnsigned, true, 0)]
    public void ComparesANonNullReferenceWithANull(CilOperation comparison, bool nullFirst, int expected)
    {
        var body = Body(
            nullFirst ? Instruction(0, CilOperation.LoadNull) : Instruction(0, CilOperation.LoadString, new CilOperand.UserString("lit")),
            nullFirst ? Instruction(1, CilOperation.LoadString, new CilOperand.UserString("lit")) : Instruction(1, CilOperation.LoadNull),
            Instruction(2, comparison),
            Instruction(3, CilOperation.Return));

        var rewritten = Rule(body).Rewrite(body);

        Assert.Equal([CilOperation.Nop, CilOperation.Nop, CilOperation.LoadInt32],
            rewritten.Instructions.Take(3).Select(static instruction => instruction.Operation));
        Assert.Equal(expected, ((CilOperand.ConstantI4)rewritten.Instructions[2].Operand).Value);
    }

    [Theory]
    [InlineData(CilOperation.BranchIfEqual, false)]
    [InlineData(CilOperation.BranchIfNotEqual, true)]
    public void BranchesOnANonNullReferenceAgainstANull(CilOperation branch, bool taken)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadString, new CilOperand.UserString("lit")),
            Instruction(1, CilOperation.LoadNull),
            Instruction(2, branch, new CilOperand.BranchTarget(4)),
            Instruction(3, CilOperation.Return),
            Instruction(4, CilOperation.Return));

        var rewritten = Rule(body).Rewrite(body);

        Assert.Equal([CilOperation.Nop, CilOperation.Nop, taken ? CilOperation.Branch : CilOperation.Nop],
            rewritten.Instructions.Take(3).Select(static instruction => instruction.Operation));
    }

    // Two references that are not null may or may not be the same (two equal literals are one string): nothing folds.
    [Theory]
    [InlineData(CilOperation.CompareEqual)]
    [InlineData(CilOperation.CompareGreaterThanUnsigned)]
    [InlineData(CilOperation.BranchIfEqual)]
    [InlineData(CilOperation.BranchIfNotEqual)]
    public void DoesNotCompareTwoNonNullReferences(CilOperation comparison)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadString, new CilOperand.UserString("a")),
            Instruction(1, CilOperation.LoadString, new CilOperand.UserString("a")),
            Instruction(2, comparison, comparison is CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual
                ? new CilOperand.BranchTarget(4)
                : null),
            Instruction(3, CilOperation.Return),
            Instruction(4, CilOperation.Return));

        Assert.Same(body, Rule(body).Rewrite(body));
    }

    // `literal ?? fallback`: the branch on the dup always jumps, and the literal it copied stays for the code after.
    [Fact]
    public void FoldsTheNullCoalescingBranchOnADuplicatedLiteral()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadString, new CilOperand.UserString("lit")),
            Instruction(1, CilOperation.Duplicate),
            Instruction(2, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(5)),
            Instruction(3, CilOperation.Pop),
            Instruction(4, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(5, CilOperation.Return));

        var rewritten = Rule(body).Rewrite(body);

        Assert.Equal([CilOperation.LoadString, CilOperation.Nop, CilOperation.Branch],
            rewritten.Instructions.Take(3).Select(static instruction => instruction.Operation));
    }

    // A dup stored before the branch reads the literal it copied: the literal goes with the branch, and the dup reads it
    // again for the store.
    [Fact]
    public void ADuplicatedLiteralStoredBeforeTheBranchReadsItAgain()
    {
        var body = new CilMethodBody(Method().Definition, 4, [CliValueKind.ManagedReference], [
            Instruction(0, CilOperation.LoadString, new CilOperand.UserString("lit")),
            Instruction(1, CilOperation.Duplicate),
            Instruction(2, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(3, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(5)),
            Instruction(4, CilOperation.Return),
            Instruction(5, CilOperation.Return)]);

        var rewritten = Rule(body).Rewrite(body);

        Assert.Equal([CilOperation.Nop, CilOperation.LoadString, CilOperation.StoreLocal, CilOperation.Branch],
            rewritten.Instructions.Take(4).Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.UserString("lit"), rewritten.Instructions[1].Operand);
    }

    // A float64 local's constant is no int32: its load stays a load, for the floating rule to read.
    [Fact]
    public void AFloatingLocalsLoadIsNoInt32()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadFloat64, new CilOperand.ConstantF8(0)),
            Instruction(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(2, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Instruction(3, CilOperation.Return)) with
        { Locals = [CliValueKind.F8] };

        Assert.Same(body, Rule(body).Rewrite(body));
    }

    internal static IMethodRewriteRule Rule(CilMethodBody body) => new ConstantBranchRewriter(Graph(body), Flow(), new IntegerComparisonOperationDecider());
}
