// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.DefaultOrder;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.DefaultOrder;

public sealed class DefaultOrderClassifierTests
{
    private static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity UInt = CliTypeIdentity.Primitive("u4", CliValueKind.I4);
    private static readonly CliTypeIdentity Short = CliTypeIdentity.Primitive("i2", CliValueKind.I4);
    private static readonly CliTypeIdentity Long = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    private static readonly CliTypeIdentity Bool = CliTypeIdentity.Primitive("bool", CliValueKind.I4);
    private static readonly CliTypeIdentity Void = CliTypeIdentity.Primitive("void", CliValueKind.Void);
    private static readonly CliTypeIdentity Object = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, false);

    private int _next = 0x100;

    private static CilOperand.BranchTarget Target(int offset) => new CilOperand.BranchTarget(offset);

    private static CilOperand.ConstantI4 Constant(int value) => new CilOperand.ConstantI4(value);

    private static CilOperand.Index Argument(int index) => new CilOperand.Index(index);

    private static CilOperand.MethodInstance Call(MethodInstanceModel method) => new CilOperand.MethodInstance(method);

    private MethodInstanceModel Declare(bool isStatic, CliTypeIdentity returns, params CliTypeIdentity[] parameters)
    {
        var signature = MethodSignatureModel.Create(returns, parameters);
        return new(new(new(Assembly, 0x06000000 + _next++), TypeKey, "Compare", isStatic, signature, 1), Owner, [], signature);
    }

    private static MethodInstanceModel Define(MethodFacts facts, MethodInstanceModel method, params (CilOperation Operation, CilOperand? Operand)[] code)
    {
        facts.Bodies[method.Definition.Key] = new(method.Definition, 8, [CliValueKind.I4, CliValueKind.I4],
            [.. code.Select((instruction, offset) => Instruction(offset, instruction.Operation, instruction.Operand))]);
        return method;
    }

    private static bool Orders(MethodFacts facts, MethodInstanceModel method, int first, CliTypeIdentity element) =>
        new DefaultOrderClassifier(facts, facts, facts, facts, new MethodSpecializer([])).OrdersAsDefault(method, first, element);

    // x < y ? -1 : x > y ? 1 : 0, as early returns, over the given branches and arguments.
    private MethodInstanceModel EarlyReturns(MethodFacts facts, CliTypeIdentity element, CilOperation less, CilOperation greater,
        int first = 0, int second = 1, bool isStatic = true) =>
        Define(facts, isStatic ? Declare(true, Int, element, element) : Declare(false, Int, element, element),
            (CilOperation.LoadArgument, Argument(first)),
            (CilOperation.LoadArgument, Argument(second)),
            (less, Target(5)),
            (CilOperation.LoadInt32, Constant(-1)),
            (CilOperation.Return, null),
            (CilOperation.LoadArgument, Argument(first)),
            (CilOperation.LoadArgument, Argument(second)),
            (greater, Target(10)),
            (CilOperation.LoadInt32, Constant(1)),
            (CilOperation.Return, null),
            (CilOperation.LoadInt32, Constant(0)),
            (CilOperation.Return, null));

    [Fact]
    public void EarlyReturnsOverTheSignedOrderOrderAnInt()
    {
        var facts = new MethodFacts();
        var compare = EarlyReturns(facts, Int, CilOperation.BranchIfGreaterThanOrEqualSigned, CilOperation.BranchIfLessThanOrEqualSigned);
        Assert.True(Orders(facts, compare, 0, Int));
        Assert.True(Orders(facts, compare, 0, Int));
    }

    // An instance method takes the values after its this, which it never reads.
    [Fact]
    public void AnInstanceMethodTakesTheValuesAfterItsThis()
    {
        var facts = new MethodFacts();
        var compare = EarlyReturns(facts, Int, CilOperation.BranchIfGreaterThanOrEqualSigned,
            CilOperation.BranchIfLessThanOrEqualSigned, 1, 2, isStatic: false);
        Assert.True(Orders(facts, compare, 1, Int));
        Assert.False(Orders(facts, compare, 0, Int));
    }

    [Fact]
    public void SwappedValuesOrderTheOtherWay()
    {
        var facts = new MethodFacts();
        var compare = EarlyReturns(facts, Int, CilOperation.BranchIfGreaterThanOrEqualSigned,
            CilOperation.BranchIfLessThanOrEqualSigned, first: 1, second: 0);
        Assert.False(Orders(facts, compare, 0, Int));
    }

    // Unsigned branches order uint; on int they put the negatives last.
    [Fact]
    public void UnsignedBranchesOrderOnlyUnsignedValues()
    {
        var facts = new MethodFacts();
        var unsigned = EarlyReturns(facts, UInt, CilOperation.BranchIfGreaterThanOrEqualUnsigned, CilOperation.BranchIfLessThanOrEqualUnsigned);
        Assert.True(Orders(facts, unsigned, 0, UInt));
        var signed = EarlyReturns(facts, Int, CilOperation.BranchIfGreaterThanOrEqualUnsigned, CilOperation.BranchIfLessThanOrEqualUnsigned);
        Assert.False(Orders(facts, signed, 0, Int));
    }

    // (x > y) - (x < y), and its mirror built from the other comparisons and branches.
    [Fact]
    public void ComparisonsCombineIntoTheOrdersSign()
    {
        var facts = new MethodFacts();
        var compare = Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.CompareGreaterThanSigned, null),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.CompareLessThanSigned, null),
            (CilOperation.Subtract, null),
            (CilOperation.Return, null));
        Assert.True(Orders(facts, compare, 0, Int));

        var unsigned = Define(facts, Declare(true, Int, UInt, UInt),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.CompareGreaterThanUnsigned, null),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.CompareLessThanUnsigned, null),
            (CilOperation.Subtract, null),
            (CilOperation.Return, null));
        Assert.True(Orders(facts, unsigned, 0, UInt));

        // x == y ? 0 : x < y ? -1 : 1, with beq, blt and bgt.
        var branches = Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.BranchIfEqual, Target(9)),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.BranchIfLessThanSigned, Target(7)),
            (CilOperation.Branch, Target(11)),
            (CilOperation.LoadInt32, Constant(-1)),
            (CilOperation.Return, null),
            (CilOperation.LoadInt32, Constant(0)),
            (CilOperation.Return, null),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.BranchIfGreaterThanSigned, Target(16)),
            (CilOperation.LoadInt32, Constant(5)),
            (CilOperation.Return, null),
            (CilOperation.LoadInt32, Constant(1)),
            (CilOperation.Return, null));
        Assert.True(Orders(facts, branches, 0, Int));

        // x != y ? (x < y ? -1 : 1) : 0, with bne.un and the unsigned branches over uint.
        var notEqual = Define(facts, Declare(true, Int, UInt, UInt),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.BranchIfNotEqual, Target(4)),
            (CilOperation.Branch, Target(12)),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.BranchIfLessThanUnsigned, Target(10)),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.BranchIfGreaterThanUnsigned, Target(14)),
            (CilOperation.LoadInt32, Constant(-1)),
            (CilOperation.Return, null),
            (CilOperation.LoadInt32, Constant(0)),
            (CilOperation.Return, null),
            (CilOperation.LoadInt32, Constant(1)),
            (CilOperation.Return, null));
        Assert.True(Orders(facts, notEqual, 0, UInt));
    }

    // A select of constants chosen by comparisons, after a dup, pop, store and load of a local, and a nop.
    [Fact]
    public void SelectsLocalsAndStackShufflesFollowTheValues()
    {
        var facts = new MethodFacts();
        var compare = Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.Nop, null),
            (CilOperation.LoadInt32, Constant(-1)),
            (CilOperation.LoadInt32, Constant(1)),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.CompareLessThanSigned, null),
            (CilOperation.Select, null),
            (CilOperation.StoreLocal, Argument(0)),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.CompareEqual, null),
            (CilOperation.Duplicate, null),
            (CilOperation.Pop, null),
            (CilOperation.BranchIfTrue, Target(16)),
            (CilOperation.LoadLocal, Argument(0)),
            (CilOperation.Return, null),
            (CilOperation.LoadInt32, Constant(0)),
            (CilOperation.Return, null));
        Assert.True(Orders(facts, compare, 0, Int));
    }

    // short's CompareTo subtracts; int's subtraction overflows at the ends of its range.
    [Fact]
    public void BoundedValuesOrderByTheirDifference()
    {
        var facts = new MethodFacts();
        (CilOperation, CilOperand?)[] difference =
        [
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.Subtract, null),
            (CilOperation.Negate, null),
            (CilOperation.ConvertInt32, null),
            (CilOperation.BranchIfFalse, Target(8)),
            (CilOperation.LoadInt32, Constant(0)),
            (CilOperation.Pop, null),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.Subtract, null),
            (CilOperation.Return, null),
        ];
        Assert.True(Orders(facts, Define(facts, Declare(true, Int, Short, Short), difference), 0, Short));
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Int), difference), 0, Int));
    }

    // ((long)x).CompareTo((long)y) keeps the order; zero-extending a signed value does not.
    [Fact]
    public void WideningKeepsTheOrderOnlyWhereItExtendsAsTheValueDoes()
    {
        var facts = new MethodFacts();
        MethodInstanceModel Widened(CilOperation conversion, CliTypeIdentity element) => Define(facts, Declare(true, Int, element, element),
            (CilOperation.LoadArgument, Argument(0)),
            (conversion, null),
            (CilOperation.LoadArgument, Argument(1)),
            (conversion, null),
            (CilOperation.CompareGreaterThanSigned, null),
            (CilOperation.LoadArgument, Argument(0)),
            (conversion, null),
            (CilOperation.LoadArgument, Argument(1)),
            (conversion, null),
            (CilOperation.CompareLessThanSigned, null),
            (CilOperation.Subtract, null),
            (CilOperation.Return, null));
        Assert.True(Orders(facts, Widened(CilOperation.ConvertInt64, Int), 0, Int));
        Assert.True(Orders(facts, Widened(CilOperation.ConvertInt64Unsigned, UInt), 0, UInt));
        Assert.False(Orders(facts, Widened(CilOperation.ConvertInt64Unsigned, Int), 0, Int));
    }

    // Int32.CompareTo reads its value through this: the comparison passes the address of its first value.
    [Fact]
    public void CallsAreFollowedWithTheAddressOfAValue()
    {
        var facts = new MethodFacts();
        var field = new FieldInstanceModel(new(new(Assembly, 0x04000001), TypeKey, "m_value", CliValueKind.I4, false), Int, Int);
        var compareTo = Define(facts, Declare(false, Int, Int),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadField, new CilOperand.FieldInstance(field)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.BranchIfGreaterThanOrEqualSigned, Target(5)),
            (CilOperation.LoadInt32, Constant(-1)),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadObject, new CilOperand.TypeIdentity(Int)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.BranchIfLessThanOrEqualSigned, Target(10)),
            (CilOperation.LoadInt32, Constant(1)),
            (CilOperation.Return, null),
            (CilOperation.LoadInt32, Constant(0)),
            (CilOperation.Return, null));
        // The -1 arm returns from offset 5 onward only when x >= y; for x < y it falls into the next test with -1 below.
        facts.Bodies[compareTo.Definition.Key] = facts.Bodies[compareTo.Definition.Key] with
        {
            Instructions =
            [
                Instruction(0, CilOperation.LoadArgument, Argument(0)),
                Instruction(1, CilOperation.LoadField, new CilOperand.FieldInstance(field)),
                Instruction(2, CilOperation.LoadArgument, Argument(1)),
                Instruction(3, CilOperation.BranchIfGreaterThanOrEqualSigned, Target(6)),
                Instruction(4, CilOperation.LoadInt32, Constant(-1)),
                Instruction(5, CilOperation.Return),
                Instruction(6, CilOperation.LoadArgument, Argument(0)),
                Instruction(7, CilOperation.LoadObject, new CilOperand.TypeIdentity(Int)),
                Instruction(8, CilOperation.LoadArgument, Argument(1)),
                Instruction(9, CilOperation.BranchIfLessThanOrEqualSigned, Target(12)),
                Instruction(10, CilOperation.LoadInt32, Constant(1)),
                Instruction(11, CilOperation.Return),
                Instruction(12, CilOperation.LoadInt32, Constant(0)),
                Instruction(13, CilOperation.Return),
            ],
        };
        var lambda = Define(facts, Declare(false, Int, Int, Int),
            (CilOperation.LoadArgumentAddress, Argument(1)),
            (CilOperation.LoadArgument, Argument(2)),
            (CilOperation.Call, Call(compareTo)),
            (CilOperation.Return, null));
        Assert.True(Orders(facts, lambda, 1, Int));

        // A comparer's this passed on unread, as Comparer<T>.Default.Compare's receiver becomes ldnull.
        var receiver = Define(facts, Declare(false, Int, Object, Int, Int),
            (CilOperation.LoadArgument, Argument(2)),
            (CilOperation.LoadArgument, Argument(3)),
            (CilOperation.CompareGreaterThanSigned, null),
            (CilOperation.LoadArgument, Argument(2)),
            (CilOperation.LoadArgument, Argument(3)),
            (CilOperation.CompareLessThanSigned, null),
            (CilOperation.Subtract, null),
            (CilOperation.Return, null));
        var viaNull = Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadNull, null),
            (CilOperation.LoadNull, null),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.Call, Call(receiver)),
            (CilOperation.Return, null));
        Assert.True(Orders(facts, viaNull, 0, Int));
    }

    // A void call that returns nothing leaves the comparison's stack as it was.
    [Fact]
    public void AVoidCallReturnsNothing()
    {
        var facts = new MethodFacts();
        var nothing = Define(facts, Declare(true, Void), (CilOperation.Return, null));
        var compare = Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.Call, Call(nothing)),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.CompareGreaterThanSigned, null),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.CompareLessThanSigned, null),
            (CilOperation.Subtract, null),
            (CilOperation.Return, null));
        Assert.True(Orders(facts, compare, 0, Int));

        var leftover = Define(facts, Declare(true, Void), (CilOperation.LoadInt32, Constant(1)), (CilOperation.Return, null));
        var leaves = Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.Call, Call(leftover)),
            (CilOperation.LoadInt32, Constant(0)),
            (CilOperation.Return, null));
        Assert.False(Orders(facts, leaves, 0, Int));
    }

    // Results that disagree with the order in some case.
    [Theory]
    [InlineData(-1, 0, 1, true)]
    [InlineData(-5, 0, 9, true)]
    [InlineData(-1, 1, 1, false)]
    [InlineData(-1, 0, 0, false)]
    [InlineData(0, 0, 1, false)]
    [InlineData(1, 0, -1, false)]
    public void TheResultMustHaveTheCasesSign(int less, int equal, int greater, bool orders)
    {
        var facts = new MethodFacts();
        var compare = Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.BranchIfLessThanSigned, Target(7)),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.BranchIfGreaterThanSigned, Target(9)),
            (CilOperation.Branch, Target(11)),
            (CilOperation.LoadInt32, Constant(less)),
            (CilOperation.Return, null),
            (CilOperation.LoadInt32, Constant(greater)),
            (CilOperation.Return, null),
            (CilOperation.LoadInt32, Constant(equal)),
            (CilOperation.Return, null));
        Assert.Equal(orders, Orders(facts, compare, 0, Int));
    }

    // What the reading declines: a test against a constant, a loop, memory, a virtual call, the comparer's own state,
    // an unknown instruction, too many steps, recursion, and stacks a ret or call cannot take.
    [Fact]
    public void ValueDependentOrEffectfulComparisonsDecline()
    {
        var facts = new MethodFacts();
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadInt32, Constant(5)),
            (CilOperation.BranchIfLessThanSigned, Target(0)),
            (CilOperation.LoadInt32, Constant(0)),
            (CilOperation.Return, null)), 0, Int));
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.Branch, Target(0))), 0, Int));
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.BranchIfTrue, Target(0)),
            (CilOperation.LoadInt32, Constant(0)),
            (CilOperation.Return, null)), 0, Int));
        Assert.False(Orders(facts, Define(facts, Declare(false, Int, Int, Int),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadField, new CilOperand.FieldInstance(new(new(new(Assembly, 0x04000002), TypeKey, "sign", CliValueKind.I4, false), Owner, Int))),
            (CilOperation.Return, null)), 1, Int));
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.Divide, null),
            (CilOperation.Return, null)), 0, Int));
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadArgumentAddress, Argument(0)),
            (CilOperation.LoadObject, new CilOperand.TypeIdentity(Short)),
            (CilOperation.Return, null)), 0, Int));
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadArgument, Argument(5)),
            (CilOperation.Return, null)), 0, Int));
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadLocal, Argument(0)),
            (CilOperation.Return, null)), 0, Int));
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadInt32, Constant(0)),
            (CilOperation.LoadInt32, Constant(0)),
            (CilOperation.Return, null)), 0, Int));
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadInt32, Constant(0)),
            (CilOperation.LoadInt32, Constant(0)),
            (CilOperation.Select, null),
            (CilOperation.Return, null)), 0, Int));
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadInt32, Constant(0)),
            (CilOperation.CompareEqual, null),
            (CilOperation.Return, null)), 0, Int));
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.Pop, null),
            (CilOperation.Return, null)), 0, Int));
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.Duplicate, null),
            (CilOperation.Return, null)), 0, Int));
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.StoreLocal, Argument(0)),
            (CilOperation.Return, null)), 0, Int));
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.Negate, null),
            (CilOperation.Return, null)), 0, Int));
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.ConvertNativeInt, null),
            (CilOperation.Return, null)), 0, Int));
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.Add, null),
            (CilOperation.Return, null)), 0, Int));
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.BranchIfEqual, Target(0)),
            (CilOperation.Return, null)), 0, Int));
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.CompareLessThanSigned, null),
            (CilOperation.Return, null)), 0, Int));
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadInt64, new CilOperand.ConstantI8(1)),
            (CilOperation.Return, null)), 0, Int));
    }

    // A branch the case cannot decide: a constant against the value, a truth test of the value with a constant below
    // it, or a leave.
    [Theory]
    [InlineData(CilOperation.BranchIfNotEqual)]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned)]
    [InlineData(CilOperation.BranchIfTrue)]
    [InlineData(CilOperation.Leave)]
    public void ABranchTheCaseCannotDecideDeclines(CilOperation branch)
    {
        var facts = new MethodFacts();
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadInt32, Constant(5)),
            (CilOperation.LoadArgument, Argument(0)),
            (branch, Target(4)),
            (CilOperation.LoadInt32, Constant(0)),
            (CilOperation.Return, null)), 0, Int));
    }

    [Theory]
    [InlineData(CilOperation.CompareGreaterThanUnsigned)]
    [InlineData(CilOperation.CompareLessThanUnsigned)]
    public void AComparisonTheCaseCannotDecideDeclines(CilOperation comparison)
    {
        var facts = new MethodFacts();
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (comparison, null),
            (CilOperation.Return, null)), 0, Int));
    }

    [Fact]
    public void CallsDeclineWhereTheyCannotBeFollowed()
    {
        var facts = new MethodFacts();
        var self = Declare(true, Int, Int, Int);
        Define(facts, self,
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.Call, Call(self)),
            (CilOperation.Return, null));
        Assert.False(Orders(facts, self, 0, Int));

        var virtualCall = Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.CallVirtual, Call(Declare(true, Int, Int, Int))),
            (CilOperation.Return, null));
        Assert.False(Orders(facts, virtualCall, 0, Int));

        var unread = Declare(true, Int, Int, Int);
        var missing = Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.Call, Call(unread with { Definition = unread.Definition with { RelativeVirtualAddress = 0 } })),
            (CilOperation.Return, null));
        Assert.False(Orders(facts, missing, 0, Int));

        var shortStack = Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.Call, Call(self)),
            (CilOperation.Return, null));
        Assert.False(Orders(facts, shortStack, 0, Int));

        var empty = Declare(true, Int, Int, Int);
        facts.Bodies[empty.Definition.Key] = new(empty.Definition, 8, [], []);
        Assert.False(Orders(facts, empty, 0, Int));

        var guarded = Declare(true, Int, Int, Int);
        facts.Bodies[guarded.Definition.Key] = new(guarded.Definition, 8, [],
            [Instruction(0, CilOperation.LoadInt32, Constant(0)), Instruction(1, CilOperation.Return)])
        {
            ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null)],
        };
        Assert.False(Orders(facts, guarded, 0, Int));

        // A body that only throws for a member NetWasm lacks is no body to read.
        var throwing = Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadInt32, Constant(0)),
            (CilOperation.Return, null));
        facts.Bodies[throwing.Definition.Key] = facts.Bodies[throwing.Definition.Key] with
        {
            MissingMember = new(MissingMemberKind.Method, "Fixture.Gone", "Fixture.Compare", 0, "missing"),
        };
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.Call, Call(throwing)),
            (CilOperation.Return, null)), 0, Int));

        var unresolved = Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.Call, new CilOperand.None()),
            (CilOperation.Return, null));
        Assert.False(Orders(facts, unresolved, 0, Int));
    }

    [Fact]
    public void IntrinsicsImportsAndOpenGenericCalleesDecline()
    {
        var facts = new MethodFacts();
        var callee = Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadInt32, Constant(0)),
            (CilOperation.Return, null));
        MethodInstanceModel Calling(MethodInstanceModel target) => Define(facts, Declare(true, Int, Int, Int),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.Call, Call(target)),
            (CilOperation.Return, null));
        facts.Intrinsics[callee.Definition.Key] = RuntimeIntrinsic.IsKnownConstant;
        Assert.False(Orders(facts, Calling(callee), 0, Int));
        facts.Intrinsics.Clear();
        Assert.False(Orders(facts, Calling(callee with { Definition = callee.Definition with { JSImport = new("compare", "fixture") } }), 0, Int));
        Assert.False(Orders(facts, Calling(callee with { Definition = callee.Definition with { WitImport = new("fixture", "compare") } }), 0, Int));
        Assert.False(Orders(facts, Calling(callee with
        {
            Definition = callee.Definition with { NativeImport = new("fixture", "compare", 0, false, false, null) },
        }), 0, Int));
        Assert.False(Orders(facts, Calling(callee with { Definition = callee.Definition with { IsRuntimeAsync = true } }), 0, Int));
        Assert.False(Orders(facts, Calling(callee with { DeclaringType = CliTypeIdentity.GenericParameter(false, 0) }), 0, Int));
        Assert.False(Orders(facts, Calling(callee with { MethodArguments = [CliTypeIdentity.GenericParameter(true, 0)] }), 0, Int));
    }

    private static readonly CliTypeIdentity Byte = CliTypeIdentity.Primitive("u1", CliValueKind.I4);
    private static readonly CliTypeIdentity Color = CliTypeIdentity.Named(Assembly, "Fixture", "Color", true);

    // Fixture.Color as an enum over the underlying type.
    private static MethodFacts EnumFacts(CliTypeIdentity underlying) => new()
    {
        Definition = new(TypeKey, "Fixture", "Color", true, [], []) { IsEnum = true, EnumUnderlyingType = underlying },
    };

    // Enum.CompareTo(object), the intrinsic an enum's constrained CompareTo reaches.
    private MethodInstanceModel EnumCompareTo(MethodFacts facts)
    {
        var method = Declare(false, Int, Object);
        facts.Intrinsics[method.Definition.Key] = RuntimeIntrinsic.EnumCompareTo;
        return method;
    }

    // x.CompareTo(y) on an enum: ldarga x; ldarg y; box; constrained.; call Enum.CompareTo; then `then`, ret.
    private MethodInstanceModel EnumCompare(MethodFacts facts, int receiver = 0, int argument = 1,
        CilOperation receiverLoad = CilOperation.LoadArgumentAddress, CliTypeIdentity? prefix = null,
        MethodInstanceModel? target = null, params (CilOperation Operation, CilOperand? Operand)[] then) =>
        Define(facts, Declare(true, Int, Color, Color),
        [
            (receiverLoad, Argument(receiver)),
            .. receiverLoad == CilOperation.LoadArgument ? [(CilOperation.Box, new CilOperand.TypeIdentity(Color))] :
                Array.Empty<(CilOperation, CilOperand?)>(),
            (CilOperation.LoadArgument, Argument(argument)),
            (CilOperation.Box, new CilOperand.TypeIdentity(Color)),
            .. prefix is null ? Array.Empty<(CilOperation, CilOperand?)>() :
                [(CilOperation.Constrained, new CilOperand.TypeIdentity(prefix))],
            (CilOperation.Call, Call(target ?? EnumCompareTo(facts))),
            .. then,
            (CilOperation.Return, null),
        ]);

    // An enum orders as its underlying type, and its CompareTo answers as that type's does.
    [Theory]
    [InlineData("u1")]
    [InlineData("i4")]
    [InlineData("u4")]
    [InlineData("i8")]
    public void AnEnumsCompareToOrdersIt(string underlying)
    {
        var facts = EnumFacts(CliTypeIdentity.Primitive(underlying, underlying == "i8" ? CliValueKind.I8 : CliValueKind.I4));
        Assert.True(Orders(facts, EnumCompare(facts, prefix: Color), 0, Color));
        Assert.False(Orders(facts, EnumCompare(facts, receiver: 1, argument: 0, prefix: Color), 0, Color));
    }

    // A byte enum's CompareTo returns the difference, which is no -1 a test could read; an int enum's returns -1.
    [Theory]
    [InlineData("u1", false)]
    [InlineData("i4", true)]
    public void AnEnumsCompareToResultIsItsUnderlyingTypes(string underlying, bool orders)
    {
        var facts = EnumFacts(CliTypeIdentity.Primitive(underlying, CliValueKind.I4));
        // CompareTo(...) == -1 ? -1 : CompareTo(...) > 0 ? 1 : 0, with the result kept in a local.
        var compare = EnumCompare(facts, prefix: Color, then:
        [
            (CilOperation.StoreLocal, Argument(0)),
            (CilOperation.LoadLocal, Argument(0)),
            (CilOperation.LoadInt32, Constant(-1)),
            (CilOperation.BranchIfNotEqual, Target(11)),
            (CilOperation.LoadInt32, Constant(-1)),
            (CilOperation.Return, null),
            (CilOperation.LoadLocal, Argument(0)),
            (CilOperation.LoadInt32, Constant(0)),
            (CilOperation.CompareGreaterThanSigned, null),
        ]);
        Assert.Equal(orders, Orders(facts, compare, 0, Color));
    }

    // The call must be the intrinsic, after a prefix of the element type, on one value's address and the other's box.
    [Fact]
    public void OtherEnumComparisonShapesDecline()
    {
        var facts = EnumFacts(Byte);
        var other = Define(facts, Declare(false, Int, Object), (CilOperation.LoadInt32, Constant(0)), (CilOperation.Return, null));
        Assert.False(Orders(facts, EnumCompare(facts), 0, Color));
        Assert.False(Orders(facts, EnumCompare(facts, prefix: Int), 0, Color));
        Assert.False(Orders(facts, EnumCompare(facts, prefix: Color, target: other), 0, Color));
        Assert.False(Orders(facts, EnumCompare(facts, receiverLoad: CilOperation.LoadArgument, prefix: Color), 0, Color));
        Assert.False(Orders(facts, EnumCompare(facts, argument: 0, prefix: Color), 0, Color));
        Assert.False(Orders(facts, EnumCompare(facts, prefix: Color), 0, Int));
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Color, Color),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.Box, new CilOperand.TypeIdentity(Int)),
            (CilOperation.Return, null)), 0, Color));
        var boolean = EnumFacts(Bool);
        Assert.False(Orders(boolean, EnumCompare(boolean, prefix: Color), 0, Color));
        Assert.False(Orders(facts, EnumCompare(facts, prefix: Color), 0, CliTypeIdentity.SzArray(Color)));
    }

    // ((int)x).CompareTo((int)y): x through a local's address into int's CompareTo, which orders an int enum. Over a
    // uint enum it compares signed values that are unsigned, so it does not order them; nor does a store to the local
    // after its address is taken.
    [Theory]
    [InlineData("i4", false, true)]
    [InlineData("u4", false, false)]
    [InlineData("i4", true, false)]
    public void AValueThroughALocalsAddressIsRead(string underlying, bool storeAfter, bool orders)
    {
        var facts = EnumFacts(CliTypeIdentity.Primitive(underlying, CliValueKind.I4));
        // int.CompareTo(int): this through ldobj, early returns.
        var intCompareTo = Define(facts, Declare(false, Int, Int),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadObject, new CilOperand.TypeIdentity(Int)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.BranchIfGreaterThanOrEqualSigned, Target(6)),
            (CilOperation.LoadInt32, Constant(-1)),
            (CilOperation.Return, null),
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.LoadObject, new CilOperand.TypeIdentity(Int)),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.BranchIfLessThanOrEqualSigned, Target(12)),
            (CilOperation.LoadInt32, Constant(1)),
            (CilOperation.Return, null),
            (CilOperation.LoadInt32, Constant(0)),
            (CilOperation.Return, null));
        var compare = Define(facts, Declare(true, Int, Color, Color),
        [
            (CilOperation.LoadArgument, Argument(0)),
            (CilOperation.StoreLocal, Argument(0)),
            (CilOperation.LoadLocalAddress, Argument(0)),
            .. storeAfter
                ? [(CilOperation.LoadArgument, Argument(1)), (CilOperation.StoreLocal, Argument(0))]
                : Array.Empty<(CilOperation, CilOperand?)>(),
            (CilOperation.LoadArgument, Argument(1)),
            (CilOperation.Call, Call(intCompareTo)),
            (CilOperation.Return, null),
        ]);
        Assert.Equal(orders, Orders(facts, compare, 0, Color));
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Color, Color),
            (CilOperation.LoadLocalAddress, Argument(0)),
            (CilOperation.Return, null)), 0, Color));
    }

    // An enum's value read through its address as the enum type: ldarga x; ldobj Color.
    [Fact]
    public void AnEnumReadThroughItsAddressIsItsValue()
    {
        var facts = EnumFacts(Byte);
        var compare = Define(facts, Declare(true, Int, Color, Color),
            (CilOperation.LoadArgumentAddress, Argument(0)),
            (CilOperation.LoadObject, new CilOperand.TypeIdentity(Color)),
            (CilOperation.LoadArgumentAddress, Argument(1)),
            (CilOperation.LoadObject, new CilOperand.TypeIdentity(Color)),
            (CilOperation.Subtract, null),
            (CilOperation.Return, null));
        Assert.True(Orders(facts, compare, 0, Color));
    }

    // More steps than any comparison takes.
    [Fact]
    public void ALongReadingDeclines()
    {
        var facts = new MethodFacts();
        var steps = Enumerable.Repeat<(CilOperation, CilOperand?)>((CilOperation.Nop, null), 5000)
            .Append((CilOperation.LoadInt32, Constant(0)))
            .Append((CilOperation.Return, null))
            .ToArray();
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Int), steps), 0, Int));
    }

    // The values must be the element type, as two parameters at `first`, and the result an int32.
    [Fact]
    public void TheSignatureMustTakeTwoElementsAndReturnAnInt()
    {
        var facts = new MethodFacts();
        var compare = EarlyReturns(facts, Int, CilOperation.BranchIfGreaterThanOrEqualSigned, CilOperation.BranchIfLessThanOrEqualSigned);
        Assert.False(Orders(facts, compare, 1, Int));
        Assert.False(Orders(facts, compare, -1, Int));
        Assert.False(Orders(facts, compare, 0, UInt));
        Assert.False(Orders(facts, compare, 0, Bool));
        Assert.False(Orders(facts, Define(facts, Declare(true, Long, Int, Int), (CilOperation.LoadInt64, new CilOperand.ConstantI8(0)),
            (CilOperation.Return, null)), 0, Int));
        Assert.False(Orders(facts, Define(facts, Declare(true, Int, Int, Long), (CilOperation.LoadInt32, Constant(0)),
            (CilOperation.Return, null)), 0, Int));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var facts = new MethodFacts();
        var classifier = new DefaultOrderClassifier(facts, facts, facts, facts, new MethodSpecializer([]));
        Assert.Throws<ArgumentNullException>(() => classifier.OrdersAsDefault(null!, 0, Int));
        Assert.Throws<ArgumentNullException>(() => classifier.OrdersAsDefault(Declare(true, Int, Int, Int), 0, null!));
    }

    [Fact]
    public void TheUnreadClassifierAnswersFalse()
    {
        var facts = new MethodFacts();
        var compare = EarlyReturns(facts, Int, CilOperation.BranchIfGreaterThanOrEqualSigned, CilOperation.BranchIfLessThanOrEqualSigned);
        var classifier = new UnreadDefaultOrderClassifier();
        Assert.False(classifier.OrdersAsDefault(compare, 0, Int));
        Assert.Throws<ArgumentNullException>(() => classifier.OrdersAsDefault(null!, 0, Int));
        Assert.Throws<ArgumentNullException>(() => classifier.OrdersAsDefault(compare, 0, null!));
    }
}
