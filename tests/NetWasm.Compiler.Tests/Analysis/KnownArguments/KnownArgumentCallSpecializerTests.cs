// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

public sealed class KnownArgumentCallSpecializerTests
{
    private static readonly KnownValue SquareObject = new KnownExactObject(Square);
    private static readonly MethodInstanceModel Tester = Method("Tester", 10, 1, returns: false);
    private static readonly MethodInstanceModel Pair = Method("Pair", 40, 2, returns: false);
    private static readonly MethodInstanceModel SquareConstructor = Method(".ctor", 30, 0, isStatic: false, declaringType: Square, returns: false);
    private static readonly MethodInstanceModel Plain = Method("Plain", 43, 0, isStatic: false, declaringType: Square, returns: false);

    [Fact]
    public void ACallPassingKnownValuesCallsACopyWithThemFixed()
    {
        var body = Body(Method("Caller", 41, 0, returns: false),
            Row(CilOperation.LoadNull, 0), Calls(CilOperation.Call, Tester, 1),
            Calls(CilOperation.NewObject, SquareConstructor, 0), Calls(CilOperation.Call, Tester, 1),
            Row(CilOperation.LoadNull, 0), Calls(CilOperation.NewObject, SquareConstructor, 1), Calls(CilOperation.Call, Pair, 2),
            // A callvirt of a method that is not virtual calls it directly, with the object as its this.
            Calls(CilOperation.NewObject, SquareConstructor, 0), Calls(CilOperation.CallVirtual, Plain, 1),
            Row(CilOperation.Return, 0));

        var rewritten = Specializer().Rewrite(body);

        Assert.Equal(Copy(Tester, new KnownArgument(0, KnownNull.Instance)).CanonicalName, Callee(rewritten, 1));
        Assert.Equal(Copy(Tester, new KnownArgument(0, SquareObject)).CanonicalName, Callee(rewritten, 3));
        Assert.Equal(Copy(Pair, new KnownArgument(0, KnownNull.Instance), new KnownArgument(1, SquareObject)).CanonicalName,
            Callee(rewritten, 6));
        Assert.Equal(Copy(Plain, new KnownArgument(0, SquareObject)).CanonicalName, Callee(rewritten, 8));
        Assert.Equal(CilOperation.CallVirtual, rewritten.Instructions[8].Operation);
        foreach (var index in (int[])[0, 2, 4, 5, 7, 9])
        {
            Assert.Same(body.Instructions[index], rewritten.Instructions[index]);
        }
    }

    // A constant the callee's parameter admits and decides on calls a copy with it fixed, one outside the type's values does
    // not, and a body with no constant, or with no call to a method with a parameter that holds constants, is not read.
    [Fact]
    public void ACallPassingAConstantItsCalleeDecidesOnCallsACopy()
    {
        var tests = Method("Tests", 60, 1, returns: false, parameterType: Mode);
        var objects = Method("Objects", 62, 1, returns: false);
        var caller = Method("Caller", 41, 1, returns: false);
        var analyzer = new CountingAnalyzer(Analyzer());
        var specializer = new KnownArgumentCallSpecializer(analyzer, Resolver.Instance, new AsWritten(), new Constants(), new NoTypes(), new NoTests(),
            new FixedArgumentValueSelector(Values(), Classifier(new Bodies(
                Body(tests, Argument(0, 0), Constant(2, 1), Row(CilOperation.CompareEqual, 2), Row(CilOperation.Pop, 1),
                    Row(CilOperation.Return, 0)))), new NoTests(), new NoTests()), new NoTests());
        var body = Body(caller,
            Constant(2, 0), Calls(CilOperation.Call, tests, 1),
            Constant(7, 0), Calls(CilOperation.Call, tests, 1),
            Row(CilOperation.Return, 0));
        var noConstant = Body(caller, Argument(0, 0), Calls(CilOperation.Call, tests, 1), Row(CilOperation.Return, 0));
        var noParameter = Body(caller, Constant(2, 0), Calls(CilOperation.Call, objects, 1), Row(CilOperation.Return, 0));

        var rewritten = specializer.Rewrite(body);

        Assert.Equal(Copy(tests, new KnownArgument(0, new KnownInt32(2))).CanonicalName, Callee(rewritten, 1));
        Assert.Same(body.Instructions[3], rewritten.Instructions[3]);
        Assert.Equal(1, analyzer.Count);
        Assert.Same(noConstant, specializer.Rewrite(noConstant));
        Assert.Same(noParameter, specializer.Rewrite(noParameter));
        Assert.Equal(1, analyzer.Count);
    }

    // A delegate made from ldftn, passed to a callee that invokes it: the copy fixes the delegate's type and method. One
    // whose method the Invoke cannot call directly gains nothing from the copy.
    [Fact]
    public void ACallPassingANewDelegateCallsACopyOverItsMethod()
    {
        var target = Method("Target", 50, 2);
        var other = Method("Other", 51, 2);
        var invokes = Method("Invokes", 52, 1, returns: false);
        var body = Body(Method("Caller", 41, 0, returns: false),
            Row(CilOperation.LoadNull, 0), Calls(CilOperation.LoadFunction, target, 1), Calls(CilOperation.NewObject, DelegateConstructor, 2),
            Calls(CilOperation.Call, invokes, 1),
            Row(CilOperation.LoadNull, 0), Calls(CilOperation.LoadFunction, other, 1), Calls(CilOperation.NewObject, DelegateConstructor, 2),
            Calls(CilOperation.Call, invokes, 1),
            Row(CilOperation.Return, 0));
        var specializer = new KnownArgumentCallSpecializer(Analyzer(), Resolver.Instance, new AsWritten(), new Constants(), new NoTypes(), new NoTests(),
            new FixedArgumentValueSelector(Values(), Classifier(new Bodies(Body(invokes,
                Argument(0, 0), Row(CilOperation.LoadNull, 1), Row(CilOperation.LoadNull, 2), Calls(CilOperation.CallVirtual, Invoke, 3),
                Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0))), delegateCalls: new DelegateCalls((target, null))), new NoTests(), new NoTests()), new NoTests());

        var rewritten = specializer.Rewrite(body);

        Assert.Equal(Copy(invokes, new KnownArgument(0, new KnownDelegateObject(Comparison, target))).CanonicalName, Callee(rewritten, 3));
        Assert.Same(body.Instructions[7], rewritten.Instructions[7]);
    }

    // The callee calls the lambda and takes two other arguments, of which the first has a class it calls methods of.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACopyOverALambdaKnowsTheClassesOfTheOtherArgumentsItCalls(bool lambda)
    {
        var target = Method("Target", 50, 2);
        var invokes = Method("Invokes", 52, 3, returns: false);
        var body = Body(Method("Caller", 41, 2, returns: false),
            Argument(0, 0), Argument(1, 1),
            Row(CilOperation.LoadNull, 2), Calls(CilOperation.LoadFunction, target, 3), Calls(CilOperation.NewObject, DelegateConstructor, 4),
            Calls(CilOperation.Call, invokes, 3), Row(CilOperation.Return, 0));
        var specializer = new KnownArgumentCallSpecializer(Analyzer(), Resolver.Instance, new AsWritten(), new Constants(), new NoTypes(), new NoTests(),
            new Chosen(new Dictionary<int, KnownValue>
            {
                [0] = Answers((Shape, true)),
                [2] = lambda ? new KnownDelegateObject(Comparison, target) : KnownNull.Instance,
            }), new Called(0, 2));

        var known = Assert.IsType<CilOperand.MethodInstance>(specializer.Rewrite(body).Instructions[5].Operand).Value.KnownArguments!.Arguments;

        // The class takes the place of the answers its tests have, and never the lambda's.
        Assert.Equal(lambda
            ? [new(0, new KnownObjectOrNull(Square)), new(2, new KnownDelegateObject(Comparison, target))]
            : [new(0, Answers((Shape, true))), new KnownArgument(2, KnownNull.Instance)], known);
    }

    // The value each argument is fixed to.
    private sealed class Chosen(Dictionary<int, KnownValue> values) : IFixedArgumentValueSelector
    {
        public KnownValue? Select(KnownValueBody body, Lazy<TypeFactBody> types, PassedArgument passed) =>
            values.GetValueOrDefault(passed.Argument);
    }

    // The arguments that hold a Square whose methods the callee calls.
    private sealed class Called(params int[] arguments) : IExactArgumentTypeSelector
    {
        public CliTypeIdentity? Select(Lazy<TypeFactBody> body, int call, MethodInstanceModel callee, int argument) =>
            arguments.Contains(argument) ? Square : null;
    }

    // A body whose only value to pass is a default comparer is read; one whose only call result is another method's, or a
    // call the resolver cannot name, is not. A body with no method instance passes its values all the same.
    [Fact]
    public void ACallPassingADefaultComparerCallsACopyOverItsClass()
    {
        var caller = Method("Caller", 41, 0, returns: false);
        var body = Body(caller, Calls(CilOperation.Call, DefaultGetter, 0), Calls(CilOperation.Call, Tester, 1), Row(CilOperation.Return, 0));
        var other = Body(caller, Calls(CilOperation.Call, Method("Create", 82, 0), 0), Calls(CilOperation.Call, Tester, 1),
            Row(CilOperation.Return, 0));

        Assert.Equal(Copy(Tester, new KnownArgument(0, SquareObject)).CanonicalName, Callee(Specializer().Rewrite(body), 1));
        Assert.Same(other, Specializer().Rewrite(other));
        var unresolved = Body(caller, Row(CilOperation.Call, 0), Calls(CilOperation.Call, Tester, 1), Row(CilOperation.Return, 0));
        Assert.Same(unresolved, Specializer().Rewrite(unresolved));
        var passesNull = Body(caller, Row(CilOperation.LoadNull, 0), Calls(CilOperation.Call, Tester, 1), Row(CilOperation.Return, 0));
        var noInstance = passesNull with { MethodInstance = null };
        Written(noInstance, 0, 1, 0);
        Assert.Equal(Copy(Tester, new KnownArgument(0, KnownNull.Instance)).CanonicalName, Callee(Specializer().Rewrite(noInstance), 1));
    }

    [Fact]
    public void ACopyPassesItsValuesOn()
    {
        var forwards = Method("Forwards", 16, 1, returns: false);
        var body = Body(Copy(forwards, new KnownArgument(0, KnownNull.Instance)),
            Argument(0, 0), Calls(CilOperation.Call, Tester, 1), Row(CilOperation.Return, 0));

        Assert.Equal(Copy(Tester, new KnownArgument(0, KnownNull.Instance)).CanonicalName, Callee(Specializer().Rewrite(body), 1));
    }

    // Argument 1 is a Square and argument 2 a Circle by their declared types; Asks tests its argument for IShape, which
    // every Square passes and no Circle does. A copy's own answers go on to the callees it calls, and a callee that tests
    // nothing is called as it was.
    [Fact]
    public void ACallPassingAValueWhoseDeclaredTypeAnswersATestCallsACopyWithTheAnswer()
    {
        var asks = Method("Asks", 61, 1, returns: false);
        var ignores = Method("Ignores", 44, 1, returns: false);
        var bodies = new Bodies(
            Body(asks, Argument(0, 0), Tests(Shape, 1), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0)),
            Body(ignores, Row(CilOperation.Return, 0)));
        var tests = TypeTestFinder(bodies);
        var caller = Method("Caller", 41, 3, returns: false);
        var body = Body(caller,
            Argument(1, 0), Calls(CilOperation.Call, asks, 1),
            Argument(2, 0), Calls(CilOperation.Call, asks, 1),
            Argument(0, 0), Calls(CilOperation.Call, asks, 1),
            Argument(1, 0), Calls(CilOperation.Call, ignores, 1),
            Row(CilOperation.Return, 0));
        var types = new Declared((1, Square), (3, Circle), (7, Square));
        var specializer = new KnownArgumentCallSpecializer(Analyzer(), Resolver.Instance, new AsWritten(), new Constants(), types, tests,
            new FixedArgumentValueSelector(Values(), Classifier(bodies), new NoTests(), new KnownTypeAnswerReader(tests, types, new DeclaredTests())), new NoTests());

        var rewritten = specializer.Rewrite(body);

        Assert.Equal(Copy(asks, new KnownArgument(0, Answers((Shape, true)))).CanonicalName, Callee(rewritten, 1));
        Assert.Equal(Copy(asks, new KnownArgument(0, Answers((Shape, false)))).CanonicalName, Callee(rewritten, 3));
        Assert.Same(body.Instructions[5], rewritten.Instructions[5]);
        Assert.Same(body.Instructions[7], rewritten.Instructions[7]);
        var copy = Body(Copy(caller, new KnownArgument(0, Answers((Shape, false)))),
            Argument(0, 0), Calls(CilOperation.Call, asks, 1), Row(CilOperation.Return, 0));
        Assert.Equal(Copy(asks, new KnownArgument(0, Answers((Shape, false)))).CanonicalName, Callee(specializer.Rewrite(copy), 1));
    }

    // The declared type of the value each call passes, by the call's index.
    private sealed class Declared(params (int Call, CliTypeIdentity Type)[] passed) : ITypeFactBodyAnalyzer, IReferenceTypeFactReader
    {
        public TypeFactBody Analyze(CilMethodBody body)
        {
            var (validated, origins) = KnownArgumentTestKit.Analyze(body);
            return new(body, validated, origins, System.Collections.Immutable.ImmutableDictionary<int,
                System.Collections.Immutable.ImmutableArray<CliTypeIdentity?>>.Empty, new Dictionary<int, int>(),
                new Dictionary<int, CliTypeIdentity>());
        }

        public TypeFact? Read(TypeFactBody body, int consumer) => Read(body, consumer, 0);

        public TypeFact? Read(TypeFactBody body, int consumer, int depth) =>
            passed.FirstOrDefault(value => value.Call == consumer) is { Type: { } type } ? new(type, IsExact: false) : null;
    }

    // Every Square passes a test for IShape, and no Circle.
    private sealed class DeclaredTests : ITypeTestDecider
    {
        public TypeTestAnswer Decide(TypeFact fact, CliTypeIdentity target) =>
            target != Shape ? TypeTestAnswer.Unknown : fact.Type == Square ? TypeTestAnswer.Always : TypeTestAnswer.Never;
    }

    [Fact]
    public void CallsThatGainNothingAreLeftAsTheyAre()
    {
        var check = Method("Check", 42, 0, isStatic: false, declaringType: Shape, returns: false,
            facts: static definition => definition with { IsVirtual = true });
        var inert = Method("Inert", 17, 1, returns: false, facts: static definition => definition with { LoopTwinOf = new EntityKey(Assembly, 0x06000099) });
        var ignores = Method("Ignores", 44, 1, returns: false);
        var body = Body(Method("Caller", 41, 1, returns: false),
            // An argument of a method that is no copy, a virtual call, a callee with no copies, one that ignores the value.
            Argument(0, 0), Calls(CilOperation.Call, Tester, 1),
            Row(CilOperation.LoadNull, 0), Calls(CilOperation.CallVirtual, check, 1),
            Row(CilOperation.LoadNull, 0), Calls(CilOperation.Call, inert, 1),
            Row(CilOperation.LoadNull, 0), Calls(CilOperation.Call, ignores, 1),
            // Two nulls that meet: no one instruction pushed the value.
            Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(12)),
            Row(CilOperation.LoadNull, 0), Row(CilOperation.Branch, 1, new CilOperand.BranchTarget(13)),
            Row(CilOperation.LoadNull, 0),
            Calls(CilOperation.Call, Tester, 1),
            Row(CilOperation.Return, 0),
            // No path reaches this call.
            Row(CilOperation.LoadNull, 0), Calls(CilOperation.Call, Tester, 1), Row(CilOperation.Return, 0));
        var bodies = new Bodies(NullTest(Tester), NullTest(inert), Body(ignores, Row(CilOperation.Return, 0)));
        var validator = new Validator { Unreached = { 15, 16, 17 } };
        var specializer = new KnownArgumentCallSpecializer(
            new KnownValueBodyAnalyzer(Graphs(), validator, Origins(), new ReachingStores(StoredSlots.Arguments), StoredSlots.Arguments), Resolver.Instance,
            new AsWritten(), new Constants(), new NoTypes(), new NoTests(),
            new FixedArgumentValueSelector(Values(), Classifier(bodies), new NoTests(), new NoTests()), new NoTests());

        Assert.Same(body, specializer.Rewrite(body));
    }

    [Fact]
    public void ABodyWithNoCallOrNoValueToPassIsLeftAsItIs()
    {
        var owner = Method("Owner", 1, 1, returns: false);
        var noCall = Body(owner, Row(CilOperation.LoadNull, 0), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));
        var noValue = Body(owner, Argument(0, 0), Calls(CilOperation.Call, Tester, 1), Row(CilOperation.Return, 0));

        var noInstance = noValue with { MethodInstance = null };

        Assert.Same(noCall, Specializer().Rewrite(noCall));
        Assert.Same(noValue, Specializer().Rewrite(noValue));
        Assert.Same(noInstance, Specializer().Rewrite(noInstance));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        var analyzer = Analyzer();
        var values = Values();
        var profits = Classifier(new Bodies());
        var creations = new AsWritten();
        var constants = new Constants();
        var types = new NoTypes();
        var tests = new NoTests();
        var selector = new FixedArgumentValueSelector(values, profits, new NoTests(), tests);

        Assert.Throws<ArgumentNullException>(() => new KnownArgumentCallSpecializer(null!, Resolver.Instance, creations, constants, types, tests, selector, tests));
        Assert.Throws<ArgumentNullException>(() => new KnownArgumentCallSpecializer(analyzer, null!, creations, constants, types, tests, selector, tests));
        Assert.Throws<ArgumentNullException>(() => new KnownArgumentCallSpecializer(analyzer, Resolver.Instance, null!, constants, types, tests, selector, tests));
        Assert.Throws<ArgumentNullException>(() => new KnownArgumentCallSpecializer(analyzer, Resolver.Instance, creations, null!, types, tests, selector, tests));
        Assert.Throws<ArgumentNullException>(() => new KnownArgumentCallSpecializer(analyzer, Resolver.Instance, creations, constants, null!, tests, selector, tests));
        Assert.Throws<ArgumentNullException>(() => new KnownArgumentCallSpecializer(analyzer, Resolver.Instance, creations, constants, types, null!, selector, tests));
        Assert.Throws<ArgumentNullException>(() => new KnownArgumentCallSpecializer(analyzer, Resolver.Instance, creations, constants, types, tests, null!, tests));
        Assert.Throws<ArgumentNullException>(() => new KnownArgumentCallSpecializer(analyzer, Resolver.Instance, creations, constants, types, tests, selector, null!));
        Assert.Throws<ArgumentNullException>(() => Specializer().Rewrite(null!));
    }

    private static KnownArgumentCallSpecializer Specializer() => new(Analyzer(), Resolver.Instance, new AsWritten(), new Constants(), new NoTypes(), new NoTests(),
            new FixedArgumentValueSelector(Values(), Classifier(new Bodies(
            NullTest(Tester),
            NullTest(Plain),
            Body(Pair, Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(2)),
                Argument(1, 0), Row(CilOperation.BranchIfFalse, 1, new CilOperand.BranchTarget(4)), Row(CilOperation.Return, 0)))), new NoTests(), new NoTests()), new NoTests());

    private static CilMethodBody NullTest(MethodInstanceModel method) => Body(method,
        Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(2)), Row(CilOperation.Return, 0));

    private static string Callee(CilMethodBody body, int index) =>
        Assert.IsType<CilOperand.MethodInstance>(body.Instructions[index].Operand).Value.CanonicalName;
}
