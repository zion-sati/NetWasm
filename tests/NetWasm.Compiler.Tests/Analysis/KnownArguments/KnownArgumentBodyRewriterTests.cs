// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

public sealed class KnownArgumentBodyRewriterTests
{
    private static readonly MethodInstanceModel Owner = Method("Owner", 1, 2, returns: false);
    private static readonly KnownValue SquareObject = new KnownExactObject(Square);
    private static readonly MethodInstanceModel SquareConstructor =
        Method(".ctor", 30, 0, isStatic: false, declaringType: Square, returns: false);
    private static readonly MethodInstanceModel Tester = Method("Tester", 10, 1, returns: false);
    private static readonly MethodInstanceModel Area = Method("Area", 3, 0, isStatic: false, declaringType: Shape,
        facts: static definition => definition with { IsVirtual = true });
    private static readonly MethodInstanceModel SquareArea = Method("Area", 11, 0, isStatic: false, declaringType: Square);
    private static readonly MethodInstanceModel Perimeter = Method("Perimeter", 13, 0, isStatic: false, declaringType: Shape,
        facts: static definition => definition with { IsVirtual = true });
    private static readonly MethodInstanceModel SquarePerimeter = Method("Perimeter", 14, 0, isStatic: false, declaringType: Square,
        facts: static definition => definition with { RelativeVirtualAddress = 0 });

    // Each test of argument 0: brtrue, ceq, cgt.un, beq, bne.un with the null first, then a virtual call on it and a call
    // passing it on.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACopyAnswersEachTestOfItsValue(bool isNull)
    {
        var body = Tests(Copy(Owner, new KnownArgument(0, isNull ? KnownNull.Instance : new KnownExactObject(Square))));
        int Is(bool answer) => answer ? 1 : 0;

        var rewritten = Rewriter().Rewrite(body);

        AssertConstant(rewritten, 0, Is(!isNull));
        AssertNops(rewritten, 2, 3);
        AssertConstant(rewritten, 4, Is(isNull));
        AssertNops(rewritten, 6, 7);
        AssertConstant(rewritten, 8, Is(!isNull));
        AssertNops(rewritten, 10);
        AssertConstant(rewritten, 11, Is(isNull));
        Assert.Equal((CilOperation.BranchIfTrue, body.Instructions[12].Operand), (rewritten.Instructions[12].Operation, rewritten.Instructions[12].Operand));
        AssertNops(rewritten, 13);
        AssertConstant(rewritten, 14, Is(!isNull));
        Assert.Equal(CilOperation.BranchIfTrue, rewritten.Instructions[15].Operation);
        // A null receiver keeps its virtual call, which throws as it did; an object's class takes it directly.
        Assert.Equal(isNull ? body.Instructions[17] : body.Instructions[17] with
        {
            Operation = CilOperation.Call,
            Operand = new CilOperand.MethodInstance(SquareArea),
        }, rewritten.Instructions[17]);
        Assert.Same(body.Instructions[20], rewritten.Instructions[20]);
        Assert.Equal(body.Instructions.Select(static instruction => instruction.Offset), rewritten.Instructions.Select(static instruction => instruction.Offset));
    }

    // A test the object's class passes goes, one it fails is null, and a cast it fails stays to throw.
    [Theory]
    [InlineData(CilOperation.IsInstance, true, CilOperation.LoadArgument, CilOperation.Nop)]
    [InlineData(CilOperation.CastClass, true, CilOperation.LoadArgument, CilOperation.Nop)]
    [InlineData(CilOperation.UnboxAny, true, CilOperation.LoadArgument, CilOperation.Nop)]
    [InlineData(CilOperation.IsInstance, false, CilOperation.LoadNull, CilOperation.Nop)]
    [InlineData(CilOperation.CastClass, false, CilOperation.LoadArgument, CilOperation.CastClass)]
    public void ATypeTestIsAnsweredByTheObjectsClass(CilOperation operation, bool passes, CilOperation load, CilOperation test)
    {
        var body = TypeTest(new KnownExactObject(Square), operation, passes ? Shape : Circle);

        Assert.Equal([load, test], Rewriter().Rewrite(body).Instructions.Take(2).Select(static instruction => instruction.Operation));
    }

    [Theory]
    [InlineData(CilOperation.IsInstance)]
    [InlineData(CilOperation.CastClass)]
    public void NullPassesATypeTestAsNull(CilOperation operation) => Assert.Equal(
        [CilOperation.LoadNull, CilOperation.Nop],
        Rewriter().Rewrite(TypeTest(KnownNull.Instance, operation, Circle)).Instructions.Take(2).Select(static instruction => instruction.Operation));

    [Fact]
    public void ATypeTestNothingDecidesStays()
    {
        var undecided = TypeTest(new KnownExactObject(Square), CilOperation.IsInstance, Point);

        Assert.Same(undecided, Rewriter().Rewrite(undecided));
    }

    // Known answers decide the tests they name, as the class would, and no other test of the value: it may be null.
    [Theory]
    [InlineData(CilOperation.IsInstance, true, CilOperation.LoadArgument, CilOperation.Nop)]
    [InlineData(CilOperation.IsInstance, false, CilOperation.LoadNull, CilOperation.Nop)]
    [InlineData(CilOperation.CastClass, true, CilOperation.LoadArgument, CilOperation.Nop)]
    [InlineData(CilOperation.CastClass, false, CilOperation.LoadArgument, CilOperation.CastClass)]
    public void AKnownAnswerDecidesItsTypeTest(CilOperation operation, bool passes, CilOperation load, CilOperation test) => Assert.Equal(
        [load, test], Rewriter().Rewrite(TypeTest(Answers((Shape, passes)), operation, Shape)).Instructions.Take(2)
            .Select(static instruction => instruction.Operation));

    [Fact]
    public void KnownAnswersDecideNothingElse()
    {
        var other = TypeTest(Answers((Shape, true)), CilOperation.IsInstance, Circle);
        var nullTest = Body(Copy(Owner, new KnownArgument(0, Answers((Shape, true)))),
            Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(2)), Row(CilOperation.Return, 0));

        Assert.Same(other, Rewriter().Rewrite(other));
        Assert.Same(nullTest, Rewriter().Rewrite(nullTest));
    }

    // The body stores a constant to the argument before it tests it, and a constant is no object whose class decides.
    [Fact]
    public void ATypeTestOfAStoredConstantStays()
    {
        var body = Body(Copy(Owner, new KnownArgument(0, new KnownExactObject(Square))),
            Constant(1, 0), Row(CilOperation.StoreArgument, 1, new CilOperand.Index(0)),
            Argument(0, 0), Row(CilOperation.IsInstance, 1, new CilOperand.TypeIdentity(Circle)), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    private static CilMethodBody TypeTest(KnownValue value, CilOperation operation, CliTypeIdentity type) =>
        Body(Copy(Owner, new KnownArgument(0, value)),
            Argument(0, 0), Row(operation, 1, new CilOperand.TypeIdentity(type)), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));

    [Fact]
    public void AVirtualCallTheClassCannotTakeDirectlyStays()
    {
        var circle = Body(Copy(Owner, new KnownArgument(0, new KnownExactObject(Circle))),
            Argument(0, 0), Calls(CilOperation.CallVirtual, Area, 1), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));
        var bodiless = Body(Copy(Owner, new KnownArgument(0, new KnownExactObject(Square))),
            Argument(0, 0), Calls(CilOperation.CallVirtual, Perimeter, 1), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));

        Assert.Same(circle, Rewriter().Rewrite(circle));
        Assert.Same(bodiless, Rewriter().Rewrite(bodiless));
    }

    // A value type's instance method takes the boxed target unboxed, a reference into the box, as its this.
    [Fact]
    public void AValueTypesMethodTakesTheTargetUnboxed()
    {
        var target = Method("Instance", 52, 2, isStatic: false, declaringType: Point);
        var field = new EntityKey(Assembly, 0x04000007);
        var body = Invokes(Copy(Owner, new KnownArgument(0, new KnownDelegateObject(Comparison, target))));

        var rewritten = Rewriter(new DelegateCalls((target, field))).Rewrite(body);

        (CilOperation, CilOperand, int)[] expected =
            [
                (CilOperation.LoadArgument, body.Instructions[0].Operand, 0),
                (CilOperation.LoadField, new CilOperand.Entity(field), 0),
                (CilOperation.Unbox, new CilOperand.TypeIdentity(Point), 0),
                (CilOperation.LoadArgument, body.Instructions[1].Operand, 1),
                (CilOperation.LoadNull, body.Instructions[2].Operand, 2),
                (CilOperation.Call, new CilOperand.MethodInstance(target), 3),
                (CilOperation.Pop, body.Instructions[4].Operand, 4),
                (CilOperation.Return, body.Instructions[5].Operand, 5),
            ];
        Assert.Equal(expected, rewritten.Instructions.Select(static instruction =>
            (instruction.Operation, instruction.Operand, instruction.SourceOffset)));
        Assert.Equal(Enumerable.Range(0, 8), rewritten.Instructions.Select(static instruction => instruction.Offset));
    }

    [Fact]
    public void ACopyPassesNullForATargetItsDelegatesMethodNeverReads()
    {
        var target = Method("Target", 50, 2);
        var body = Invokes(Copy(Owner, new KnownArgument(0, new KnownDelegateObject(Comparison, target))));

        var rewritten = Rewriter(new DelegateCalls((target, new EntityKey(Assembly, 0x04000007))) { ReadTargets = false }).Rewrite(body);

        Assert.Equal(body.Instructions[0] with { Operation = CilOperation.LoadNull, Operand = new CilOperand.None() }, rewritten.Instructions[0]);
        Assert.Equal(body.Instructions[3] with { Operation = CilOperation.Call, Operand = new CilOperand.MethodInstance(target) },
            rewritten.Instructions[3]);
        Assert.Equal(body.Instructions.Length, rewritten.Instructions.Length);
    }

    // The copy fixes argument 0 to a delegate: its Invoke calls the delegate's method, after loading the delegate's target
    // from it when the method takes it, and without the delegate when it does not.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACopyCallsItsDelegatesMethodDirectly(bool takesTarget)
    {
        var target = Method("Target", 50, 2);
        var field = new EntityKey(Assembly, 0x04000007);
        var body = Invokes(Copy(Owner, new KnownArgument(0, new KnownDelegateObject(Comparison, target))));

        var rewritten = Rewriter(new DelegateCalls((target, takesTarget ? field : null))).Rewrite(body);

        var call = body.Instructions[3] with { Operation = CilOperation.Call, Operand = new CilOperand.MethodInstance(target) };
        if (takesTarget)
        {
            (CilOperation, CilOperand, int)[] expected =
                [
                    (CilOperation.LoadArgument, body.Instructions[0].Operand, 0),
                    (CilOperation.LoadField, new CilOperand.Entity(field), 0),
                    (CilOperation.LoadArgument, body.Instructions[1].Operand, 1),
                    (CilOperation.LoadNull, body.Instructions[2].Operand, 2),
                    (CilOperation.Call, call.Operand, 3),
                    (CilOperation.Pop, body.Instructions[4].Operand, 4),
                    (CilOperation.Return, body.Instructions[5].Operand, 5),
                ];
            Assert.Equal(expected, rewritten.Instructions.Select(static instruction =>
                (instruction.Operation, instruction.Operand, instruction.SourceOffset)));
            Assert.Equal(Enumerable.Range(0, 7), rewritten.Instructions.Select(static instruction => instruction.Offset));
        }
        else
        {
            AssertNops(rewritten, 0);
            Assert.Equal(call, rewritten.Instructions[3]);
            Assert.Equal(body.Instructions.Skip(1).Take(2), rewritten.Instructions.Skip(1).Take(2));
        }
    }

    // A delegate whose method the call cannot take directly, or an object of a known class, keeps the Invoke.
    [Fact]
    public void AnInvokeTheDelegatesMethodCannotTakeStays()
    {
        var declined = Invokes(Copy(Owner, new KnownArgument(0, new KnownDelegateObject(Comparison, Method("Other", 51, 2)))));
        var exact = Invokes(Copy(Owner, new KnownArgument(0, new KnownExactObject(Comparison))));

        Assert.Same(declined, Rewriter(new DelegateCalls((Method("Target", 50, 2), null))).Rewrite(declined));
        Assert.Same(exact, Rewriter(new DelegateCalls((Method("Target", 50, 2), null))).Rewrite(exact));
    }

    // A method that is no copy is left as it is, and so is a load that reads a value the body stored and no one knows, and
    // an argument whose address the body takes.
    [Fact]
    public void AMethodThatIsNoCopyOrStoresAnUnknownValueIsLeftAsItIs()
    {
        var method = Tests(Owner);
        var stores = Body(Copy(Owner, new KnownArgument(0, KnownNull.Instance)),
            Calls(CilOperation.Call, Method("Create", 82, 0), 0), Row(CilOperation.StoreArgument, 1, new CilOperand.Index(0)),
            Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(4)), Row(CilOperation.Return, 0));

        var addressed = Body(Copy(Owner, new KnownArgument(0, KnownNull.Instance)),
            Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(2)),
            Row(CilOperation.LoadArgumentAddress, 0, new CilOperand.Index(0)), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));
        var noInstance = method with { MethodInstance = null };

        Assert.Same(method, Rewriter().Rewrite(method));
        Assert.Same(noInstance, Rewriter().Rewrite(noInstance));
        Assert.Same(stores, Rewriter().Rewrite(stores));
        Assert.Same(addressed, Rewriter().Rewrite(addressed));
    }

    // A load after a store reads what the store stores, not the copy's value on entry: a copy that knows a Square
    // answers the test of the null it stored first.
    [Fact]
    public void ALoadAfterAStoreTakesTheStoresValue()
    {
        var body = Body(Copy(Owner, new KnownArgument(0, SquareObject)),
            Row(CilOperation.LoadNull, 0), Row(CilOperation.StoreArgument, 1, new CilOperand.Index(0)),
            Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(4)), Row(CilOperation.Return, 0));

        AssertConstant(Rewriter().Rewrite(body), 2, 0);
    }

    // `p ??= X`: the test reads the value on entry alone and is answered; the load after the join reads it and X, so it
    // is known only where the two are one value (a Square on entry, a new Square stored).
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void ATestBeforeAStoreIsAnsweredAndTheLoadAfterTheJoinOnlyWhereBothValuesAreOne(bool entrySquare, bool direct)
    {
        var body = Body(Copy(Owner, new KnownArgument(0, entrySquare ? SquareObject : KnownNull.Instance)),
            Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(4)),
            Calls(CilOperation.NewObject, SquareConstructor, 0), Row(CilOperation.StoreArgument, 1, new CilOperand.Index(0)),
            Argument(0, 0), Calls(CilOperation.CallVirtual, Area, 1), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));

        var rewritten = Rewriter().Rewrite(body);

        AssertConstant(rewritten, 0, entrySquare ? 1 : 0);
        Assert.Equal(direct ? CilOperation.Call : CilOperation.CallVirtual, rewritten.Instructions[5].Operation);
    }

    // The chain's two runs with the real fold between them: the first answers `p ??= X`'s test, the fold drops the store
    // the test skips (a Square on entry) or the path around it (null on entry), and the second run finds the load after it
    // reading one value, a Square either way, so Area is called directly.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheFoldBetweenTwoRunsLeavesTheLoadAfterTheJoinOneValue(bool entrySquare)
    {
        int[] heights = [0, 1, 0, 1, 0, 1, 1, 0];
        var body = Body(Copy(Owner, new KnownArgument(0, entrySquare ? SquareObject : KnownNull.Instance)),
            Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(4)),
            entrySquare ? Row(CilOperation.LoadNull, 0) : Calls(CilOperation.NewObject, SquareConstructor, 0),
            Row(CilOperation.StoreArgument, 1, new CilOperand.Index(0)),
            Argument(0, 0), Calls(CilOperation.CallVirtual, Area, 1), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));

        var first = Rewriter().Rewrite(body);
        Assert.Equal(CilOperation.CallVirtual, first.Instructions[5].Operation);
        Written(first, heights);
        var folded = ConstantBranchFoldingFactory.Create(Graphs()).Rewrite(first);
        // The fold writes a nop over the constant the branch read, so nothing is on the stack at the branch, and over the
        // store no path reaches and the value it took.
        Written(folded, entrySquare ? [0, 0, 0, 0, 0, 1, 1, 0] : [0, 0, 0, 1, 0, 1, 1, 0]);
        var second = Rewriter().Rewrite(folded);

        Assert.Equal(entrySquare, folded.Instructions[3].Operation == CilOperation.Nop);
        Assert.Equal((CilOperation.Call, SquareArea.CanonicalName),
            (second.Instructions[5].Operation, Assert.IsType<CilOperand.MethodInstance>(second.Instructions[5].Operand).Value.CanonicalName));
    }

    // A constant is no object: its brtrue is not answered as a null test (0 would read as not null), and a copy fixing
    // only constants is left to KnownConstantArgumentRewriter.
    // An argument that may be null keeps its null tests.
    [Fact]
    public void AnArgumentThatMayBeNullIsLeftToTheTypeRules()
    {
        var maybe = Tests(Copy(Owner, new KnownArgument(0, new KnownObjectOrNull(Square))));

        Assert.Same(maybe, Rewriter().Rewrite(maybe));
    }

    [Fact]
    public void AConstantIsLeftToTheConstantRewriter()
    {
        var both = Tests(Copy(Owner, new KnownArgument(0, new KnownInt32(0)), new KnownArgument(1, KnownNull.Instance)));
        var constant = Tests(Copy(Owner, new KnownArgument(0, new KnownInt32(0))));

        var rewritten = Rewriter().Rewrite(both);

        Assert.All(Enumerable.Range(0, both.Instructions.Length),
            index => Assert.Same(both.Instructions[index], rewritten.Instructions[index]));
        Assert.Same(constant, Rewriter().Rewrite(constant));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        var analyzer = Analyzer();
        var values = Values();
        var uses = new KnownArgumentUseFinder(Resolver.Instance, new BranchOperandCounter(), new LoweredSwitchTestReader(), new TypeTestReader());
        var dispatch = new Dispatch();
        var delegates = new DelegateCalls();
        var typeTests = new TypeTests();

        Assert.Throws<ArgumentNullException>(() => new KnownArgumentBodyRewriter(null!, values, uses, dispatch, delegates, typeTests));
        Assert.Throws<ArgumentNullException>(() => new KnownArgumentBodyRewriter(analyzer, null!, uses, dispatch, delegates, typeTests));
        Assert.Throws<ArgumentNullException>(() => new KnownArgumentBodyRewriter(analyzer, values, null!, dispatch, delegates, typeTests));
        Assert.Throws<ArgumentNullException>(() => new KnownArgumentBodyRewriter(analyzer, values, uses, null!, delegates, typeTests));
        Assert.Throws<ArgumentNullException>(() => new KnownArgumentBodyRewriter(analyzer, values, uses, dispatch, null!, typeTests));
        Assert.Throws<ArgumentNullException>(() => new KnownArgumentBodyRewriter(analyzer, values, uses, dispatch, delegates, null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }

    private static KnownArgumentBodyRewriter Rewriter(IKnownDelegateCallResolver? delegateCalls = null) => new(Analyzer(),
        Values(), new KnownArgumentUseFinder(Resolver.Instance, new BranchOperandCounter(), new LoweredSwitchTestReader(), new TypeTestReader()),
        new Dispatch((Area, SquareArea), (Perimeter, SquarePerimeter)), delegateCalls ?? new DelegateCalls(), new TypeTests());

    // Invokes the delegate in argument 0 with argument 1 and null, dropping what it returns.
    private static CilMethodBody Invokes(MethodInstanceModel method) => Body(method,
        Argument(0, 0), Argument(1, 1), Row(CilOperation.LoadNull, 2), Calls(CilOperation.CallVirtual, Invoke, 3),
        Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));

    private static CilMethodBody Tests(MethodInstanceModel method) => Body(method,
        Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(2)),
        Argument(0, 0), Row(CilOperation.LoadNull, 1), Row(CilOperation.CompareEqual, 2), Row(CilOperation.Pop, 1),
        Argument(0, 0), Row(CilOperation.LoadNull, 1), Row(CilOperation.CompareGreaterThanUnsigned, 2), Row(CilOperation.Pop, 1),
        Argument(0, 0), Row(CilOperation.LoadNull, 1), Row(CilOperation.BranchIfEqual, 2, new CilOperand.BranchTarget(13)),
        Row(CilOperation.LoadNull, 0), Argument(0, 1), Row(CilOperation.BranchIfNotEqual, 2, new CilOperand.BranchTarget(16)),
        Argument(0, 0), Calls(CilOperation.CallVirtual, Area, 1), Row(CilOperation.Pop, 1),
        Argument(0, 0), Calls(CilOperation.Call, Tester, 1),
        Row(CilOperation.Return, 0));

    private static void AssertConstant(CilMethodBody body, int index, int value) =>
        Assert.Equal((CilOperation.LoadInt32, (CilOperand)new CilOperand.ConstantI4(value)),
            (body.Instructions[index].Operation, body.Instructions[index].Operand));

    private static void AssertNops(CilMethodBody body, params int[] indices) =>
        Assert.All(indices, index => Assert.Equal(CilOperation.Nop, body.Instructions[index].Operation));
}
