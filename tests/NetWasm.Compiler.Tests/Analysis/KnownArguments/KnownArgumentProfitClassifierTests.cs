// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

public sealed class KnownArgumentProfitClassifierTests
{
    private static readonly KnownValue SquareObject = new KnownExactObject(Square);
    private static readonly KnownValue CircleObject = new KnownExactObject(Circle);
    private static readonly MethodInstanceModel Tester = Method("Tester", 10, 1, returns: false);
    private static readonly MethodInstanceModel Area = Method("Area", 3, 0, isStatic: false, declaringType: Shape,
        facts: static definition => definition with { IsVirtual = true });
    private static readonly MethodInstanceModel SquareArea = Method("Area", 11, 0, isStatic: false, declaringType: Square);
    private static readonly MethodInstanceModel Perimeter = Method("Perimeter", 13, 0, isStatic: false, declaringType: Shape,
        facts: static definition => definition with { IsVirtual = true });
    private static readonly MethodInstanceModel SquarePerimeter = Method("Perimeter", 14, 0, isStatic: false, declaringType: Square,
        facts: static definition => definition with { RelativeVirtualAddress = 0 });

    // A cast the object always passes is not worth a copy of its own.
    [Fact]
    public void ATypeTestTheObjectsClassDecidesProfits()
    {
        Assert.True(Profits(CilOperation.IsInstance, Shape, SquareObject));
        Assert.True(Profits(CilOperation.IsInstance, Circle, SquareObject));
        Assert.False(Profits(CilOperation.IsInstance, Point, SquareObject));
        Assert.False(Profits(CilOperation.IsInstance, Shape, KnownNull.Instance));
        Assert.False(Profits(CilOperation.CastClass, Shape, SquareObject));

        static bool Profits(CilOperation operation, CliTypeIdentity type, KnownValue value) => Classifier(new Bodies(Body(Tester,
            Argument(0, 0), Row(operation, 1, new CilOperand.TypeIdentity(type)), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0))))
            .Profits(Tester, 0, value);
    }

    // Null has no class to compare: reading it throws.
    [Fact]
    public void AComparisonOfTheObjectsClassProfits()
    {
        var bodies = new Bodies(Body(Tester, [.. Compares(Circle), Row(CilOperation.Return, 0)]));

        Assert.True(Classifier(bodies).Profits(Tester, 0, SquareObject));
        Assert.False(Classifier(bodies).Profits(Tester, 0, KnownNull.Instance));
    }

    [Fact]
    public void ANullTestProfitsFromEitherValue()
    {
        var bodies = new Bodies(NullTest(Tester));
        var classifier = Classifier(bodies);

        Assert.True(classifier.Profits(Tester, 0, KnownNull.Instance));
        Assert.True(classifier.Profits(Tester, 0, SquareObject));
        Assert.False(classifier.Profits(Tester, 1, KnownNull.Instance));
        // The body is read once, whatever is asked of it.
        Assert.Equal(1, bodies.Reads);
    }

    [Fact]
    public void AVirtualCallProfitsWhenTheObjectsClassImplementsItWithABody()
    {
        var calls = Method("Calls", 12, 1, returns: false);
        var measures = Method("Measures", 15, 1, returns: false);
        var classifier = Classifier(new Bodies(Receiver(calls, Area), Receiver(measures, Perimeter)),
            new Dispatch((Area, SquareArea), (Perimeter, SquarePerimeter)));

        Assert.True(classifier.Profits(calls, 0, SquareObject));
        Assert.False(classifier.Profits(calls, 0, CircleObject));
        Assert.False(classifier.Profits(calls, 0, KnownNull.Instance));
        Assert.False(classifier.Profits(measures, 0, SquareObject));
    }

    // A delegate's Invoke profits when it can call the delegate's method directly; Compare has no Invoke to call on its own.
    [Fact]
    public void ADelegatesInvokeProfitsWhenItCallsTheMethodDirectly()
    {
        var target = Method("Target", 50, 2);
        var invokes = Method("Invokes", 52, 1, returns: false);
        var classifier = Classifier(new Bodies(Body(invokes,
                Argument(0, 0), Row(CilOperation.LoadNull, 1), Row(CilOperation.LoadNull, 2), Calls(CilOperation.CallVirtual, Invoke, 3),
                Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0))),
            delegateCalls: new DelegateCalls((target, null)));

        Assert.True(classifier.Profits(invokes, 0, new KnownDelegateObject(Comparison, target)));
        Assert.False(classifier.Profits(invokes, 0, new KnownDelegateObject(Comparison, Method("Other", 51, 2))));
        Assert.False(classifier.Profits(invokes, 0, new KnownExactObject(Comparison)));
    }

    [Fact]
    public void AValuePassedOnProfitsWhereItsCalleeDoes()
    {
        var inert = Method("Inert", 17, 1, returns: false, facts: static definition => definition with { LoopTwinOf = new EntityKey(Assembly, 0x06000099) });
        var forwards = Method("Forwards", 16, 1, returns: false);
        var holds = Method("Holds", 18, 1, returns: false);
        var classifier = Classifier(new Bodies(NullTest(Tester), NullTest(inert), Forward(forwards, Tester), Forward(holds, inert)));

        Assert.True(classifier.Profits(forwards, 0, KnownNull.Instance));
        // A callee that has no copies takes nothing from the value, whatever it does with it.
        Assert.False(classifier.Profits(holds, 0, KnownNull.Instance));
        Assert.False(classifier.Profits(inert, 0, KnownNull.Instance));
    }

    // Ping calls through the value (Circle has no Area of its own here) and passes it to Pong, which passes it back.
    [Fact]
    public void ACycleThatProfitsNowhereIsAnsweredOnce()
    {
        var ping = Method("Ping", 19, 1, returns: false);
        var pong = Method("Pong", 20, 1, returns: false);
        var dispatch = new Dispatch((Area, SquareArea));
        var classifier = Classifier(new Bodies(
            Body(ping, Argument(0, 0), Calls(CilOperation.CallVirtual, Area, 1), Row(CilOperation.Pop, 1),
                Argument(0, 0), Calls(CilOperation.Call, pong, 1), Row(CilOperation.Return, 0)),
            Forward(pong, ping)), dispatch);

        Assert.False(classifier.Profits(ping, 0, CircleObject));
        Assert.Equal(1, dispatch.Resolves);
        // Pong's answer came out of Ping's search, which met no callee still being classified.
        Assert.False(classifier.Profits(pong, 0, CircleObject));
        Assert.Equal(1, dispatch.Resolves);
    }

    // Root passes the value to Lead, which passes it back, then tests it: Lead's answer while Root was being classified
    // assumed Root does not profit, so it is not kept.
    [Fact]
    public void ACycleThatProfitsAnswersEachOfItsCalleesTrue()
    {
        var root = Method("Root", 21, 1, returns: false);
        var lead = Method("Lead", 22, 1, returns: false);
        var classifier = Classifier(new Bodies(
            Body(root, Argument(0, 0), Calls(CilOperation.Call, lead, 1),
                Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(4)), Row(CilOperation.Return, 0)),
            Forward(lead, root)));

        Assert.True(classifier.Profits(root, 0, KnownNull.Instance));
        Assert.True(classifier.Profits(lead, 0, KnownNull.Instance));
    }

    // A test of the value on entry profits though the body stores to the argument after it (`p ??= X`); one of the
    // value the body stored first does not, nor one of an argument whose address the body takes, nor a body that cannot
    // be read.
    [Fact]
    public void OnlyAUseOfTheValueOnEntryProfits()
    {
        var writes = Method("Writes", 24, 1, returns: false);
        var defaults = Method("Defaults", 26, 1, returns: false);
        var addresses = Method("Addresses", 27, 1, returns: false);
        var classifier = Classifier(new Bodies(
            Body(addresses,
                Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(2)),
                Row(CilOperation.LoadArgumentAddress, 0, new CilOperand.Index(0)), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0)),
            Body(writes,
                Row(CilOperation.LoadNull, 0), Row(CilOperation.StoreArgument, 1, new CilOperand.Index(0)),
                Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(4)), Row(CilOperation.Return, 0)),
            Body(defaults,
                Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(4)),
                Row(CilOperation.LoadNull, 0), Row(CilOperation.StoreArgument, 1, new CilOperand.Index(0)), Row(CilOperation.Return, 0))));

        Assert.False(classifier.Profits(writes, 0, KnownNull.Instance));
        Assert.True(classifier.Profits(defaults, 0, KnownNull.Instance));
        Assert.False(classifier.Profits(addresses, 0, KnownNull.Instance));
        Assert.False(classifier.Profits(Method("Missing", 23, 1), 0, KnownNull.Instance));
    }

    // A callee the copy classifier declines does not profit, nor one that leaves only by throwing.
    [Fact]
    public void ACalleeWithNoCopyOrNoReturnDoesNotProfit()
    {
        var throws = Method("Throws", 25, 1, returns: false);
        var classifier = Classifier(new Bodies(NullTest(Tester), Body(throws,
            Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(4)), Row(CilOperation.LoadNull, 0),
            Row(CilOperation.Throw, 1), Row(CilOperation.LoadNull, 0), Row(CilOperation.Throw, 1))));

        Assert.True(classifier.Profits(Tester, 0, KnownNull.Instance));
        Assert.False(classifier.Profits(Copy(Tester, new KnownArgument(0, KnownNull.Instance)), 0, KnownNull.Instance));
        Assert.False(classifier.Profits(throws, 0, KnownNull.Instance));
        // The same test with a return profits.
        var returns = Method("Returns", 26, 1, returns: false);
        Assert.True(Classifier(new Bodies(Body(returns,
            Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(4)), Row(CilOperation.LoadNull, 0),
            Row(CilOperation.Throw, 1), Row(CilOperation.Return, 0)))).Profits(returns, 0, KnownNull.Instance));
    }

    // A constant profits where its parameter's type admits it and a use decides on it (a test with a constant, or brtrue),
    // here or in a callee it passes it on to whose parameter's type holds constants. An instance method's this holds none.
    [Fact]
    public void AConstantProfitsWhereItsTypeAdmitsItAndAUseDecidesOnIt()
    {
        var tests = Method("Tests", 60, 1, parameterType: Mode);
        var branches = Method("Branches", 61, 1, parameterType: Bool);
        var objects = Method("Objects", 62, 1);
        var passes = Method("Passes", 63, 1, parameterType: Mode);
        var passesToObjects = Method("PassesToObjects", 64, 1, parameterType: Mode);
        var ignores = Method("Ignores", 65, 1, parameterType: Mode);
        var instance = Method("Instance", 66, 1, isStatic: false, parameterType: Mode);
        var passesToThis = Method("PassesToThis", 67, 1, parameterType: Mode);
        var classifier = Classifier(new Bodies(
            // Hand-written IL passing the constant as an instance method's this, which holds no constant, though the
            // method tests it.
            Body(passesToThis, Argument(0, 0), Constant(1, 1), Calls(CilOperation.Call, instance, 2), Row(CilOperation.Return, 0)),
            ConstantTest(tests), NullTest(branches), ConstantTest(objects), Forward(passes, tests), Forward(passesToObjects, objects),
            Body(ignores, Argument(0, 0), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0)),
            Body(instance,
                Argument(0, 0), Constant(2, 1), Row(CilOperation.CompareEqual, 2), Row(CilOperation.Pop, 1),
                Argument(1, 0), Constant(2, 1), Row(CilOperation.CompareEqual, 2), Row(CilOperation.Pop, 1),
                Row(CilOperation.Return, 0))));

        Assert.True(classifier.Profits(tests, 0, new KnownInt32(2)));
        Assert.True(classifier.Profits(branches, 0, new KnownInt32(1)));
        Assert.True(classifier.Profits(passes, 0, new KnownInt32(3)));
        Assert.True(classifier.Profits(instance, 1, new KnownInt32(3)));
        Assert.False(classifier.Profits(tests, 0, new KnownInt32(4)));
        Assert.False(classifier.Profits(branches, 0, new KnownInt32(2)));
        Assert.False(classifier.Profits(objects, 0, new KnownInt32(2)));
        Assert.False(classifier.Profits(passesToObjects, 0, new KnownInt32(2)));
        Assert.False(classifier.Profits(ignores, 0, new KnownInt32(2)));
        Assert.False(classifier.Profits(instance, 0, new KnownInt32(0)));
        Assert.False(classifier.Profits(passesToThis, 0, new KnownInt32(2)));
        // An object has no use a test with a constant decides.
        Assert.False(classifier.Profits(objects, 0, KnownNull.Instance));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        var bodies = new Bodies();
        var uses = CalleeUses(bodies);
        var dispatch = new Dispatch();
        var copies = Copies();
        var delegates = new DelegateCalls();
        var typeTests = new TypeTests();
        var constants = new Constants();

        Assert.Throws<ArgumentNullException>(() => new KnownArgumentProfitClassifier(null!, dispatch, copies, delegates, constants, typeTests));
        Assert.Throws<ArgumentNullException>(() => new KnownArgumentProfitClassifier(uses, null!, copies, delegates, constants, typeTests));
        Assert.Throws<ArgumentNullException>(() => new KnownArgumentProfitClassifier(uses, dispatch, null!, delegates, constants, typeTests));
        Assert.Throws<ArgumentNullException>(() => new KnownArgumentProfitClassifier(uses, dispatch, copies, null!, constants, typeTests));
        Assert.Throws<ArgumentNullException>(() => new KnownArgumentProfitClassifier(uses, dispatch, copies, delegates, null!, typeTests));
        Assert.Throws<ArgumentNullException>(() => new KnownArgumentProfitClassifier(uses, dispatch, copies, delegates, constants, null!));
        var classifier = Classifier(bodies);
        Assert.Throws<ArgumentNullException>(() => classifier.Profits(null!, 0, KnownNull.Instance));
        Assert.Throws<ArgumentNullException>(() => classifier.Profits(Tester, 0, null!));
    }

    private static CilMethodBody ConstantTest(MethodInstanceModel method) => Body(method,
        Argument(0, 0), Constant(2, 1), Row(CilOperation.CompareEqual, 2), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));

    private static CilMethodBody NullTest(MethodInstanceModel method) => Body(method,
        Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(2)), Row(CilOperation.Return, 0));

    private static CilMethodBody Receiver(MethodInstanceModel method, MethodInstanceModel declaration) => Body(method,
        Argument(0, 0), Calls(CilOperation.CallVirtual, declaration, 1), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));

    private static CilMethodBody Forward(MethodInstanceModel method, MethodInstanceModel callee) => Body(method,
        Argument(0, 0), Calls(CilOperation.Call, callee, 1), Row(CilOperation.Return, 0));
}
