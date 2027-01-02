// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

public sealed class ArgumentTypeTestFinderTests
{
    private static readonly MethodInstanceModel First = Method("First", 10, 1, returns: false);
    private static readonly MethodInstanceModel Second = Method("Second", 11, 1, returns: false);
    private static readonly MethodInstanceModel Third = Method("Third", 12, 1, returns: false);

    // First tests for IShape and Circle, IShape twice, and casts to Square, which no answer spares a call; null is no type.
    [Fact]
    public void TheTypesTestedAreFoundOnceInOrder()
    {
        var finder = TypeTestFinder(new Bodies(Body(First,
            Argument(0, 0), Tests(Shape, 1), Row(CilOperation.Pop, 1), Argument(0, 0), Tests(Circle, 1), Row(CilOperation.Pop, 1),
            Argument(0, 0), Tests(Shape, 1), Row(CilOperation.Pop, 1),
            Argument(0, 0), Row(CilOperation.CastClass, 1, new CilOperand.TypeIdentity(Square)), Row(CilOperation.Pop, 1),
            Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(14)), Row(CilOperation.Return, 0))));

        Assert.Equal([Circle, Shape], finder.Find(First, 0));
    }

    // First passes its argument to Second, which tests it, and to a method that gets no copy.
    [Fact]
    public void TheCalleesTheValueReachesCount()
    {
        var bodies = new Bodies(
            Body(First, Argument(0, 0), Tests(Shape, 1), Row(CilOperation.Pop, 1), Argument(0, 0), Calls(CilOperation.Call, Second, 1),
                Argument(0, 0), Calls(CilOperation.Call, Method("Intrinsic", IntrinsicToken, 1, returns: false), 1), Row(CilOperation.Return, 0)),
            Tested(Second, Circle));
        var finder = TypeTestFinder(bodies);

        Assert.Equal([Circle, Shape], finder.Find(First, 0));
        Assert.Equal([Circle], finder.Find(Second, 0));
        Assert.Equal([Circle, Shape], finder.Find(First, 0));
        Assert.Equal(2, bodies.Reads);
    }

    // First and Second pass the value to each other, and Second to Third, which passes it to itself; whichever is asked
    // first, the two in the cycle reach all three tests and Third its own.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void CalleesInACycleReachTheSameTests(int asked)
    {
        var finder = TypeTestFinder(new Bodies(
            Forwards(First, Square, Second), Forwards(Second, Circle, First, Third), Forwards(Third, Shape, Third)));
        MethodInstanceModel[] callees = [First, Second, Third];

        finder.Find(callees[asked], 0);

        Assert.Equal([Circle, Shape, Square], finder.Find(First, 0));
        Assert.Equal([Circle, Shape, Square], finder.Find(Second, 0));
        Assert.Equal([Shape], finder.Find(Third, 0));
    }

    // First tests for Shape, compares its class with Circle and passes the value to Second, which compares it with Square.
    [Fact]
    public void OnlyTheKindsAskedForCount()
    {
        var bodies = new Bodies(
            Body(First, [.. Compares(Circle), Argument(0, 0), Tests(Shape, 1), Row(CilOperation.Pop, 1),
                Argument(0, 0), Calls(CilOperation.Call, Second, 1), Row(CilOperation.Return, 0)]),
            Body(Second, [.. Compares(Square), Row(CilOperation.Return, 0)]));

        Assert.Equal([Circle, Square], Finds(KnownArgumentUseKind.TypeComparison));
        Assert.Equal([Shape], Finds(KnownArgumentUseKind.TypeTest));
        Assert.Equal([Circle, Shape, Square], Finds(KnownArgumentUseKind.TypeTest, KnownArgumentUseKind.TypeComparison));
        Assert.Empty(Finds());

        IEnumerable<CliTypeIdentity> Finds(params KnownArgumentUseKind[] kinds) =>
            new ArgumentTypeTestFinder(CalleeUses(bodies), Copies(), kinds).Find(First, 0);
    }

    // First calls a virtual method of Square on its argument and passes it to Second, which calls one of IShape.
    [Fact]
    public void ACallOnTheArgumentCountsAsTheTypeOfItsMethod()
    {
        var finder = new ArgumentTypeTestFinder(CalleeUses(new Bodies(Calling(First, Square, Argument(0, 0), Calls(CilOperation.Call, Second, 1)), Calling(Second, Shape))),
            Copies(), KnownArgumentUseKind.Receiver);

        Assert.Equal([Shape, Square], finder.Find(First, 0));
        Assert.Equal([Shape], finder.Find(Second, 0));

        static CilMethodBody Calling(MethodInstanceModel method, CliTypeIdentity type, params (CilOperation, CilOperand?, int)[] more) => Body(method,
            [Argument(0, 0), Calls(CilOperation.CallVirtual, Method("Area", 20, 0, isStatic: false, declaringType: type, returns: false,
                facts: static definition => definition with { IsVirtual = true }), 1),
                .. more, Row(CilOperation.Return, 0)]);
    }

    [Fact]
    public void ACalleeWithNoCopyGivesNone()
    {
        var bodies = new Bodies(Tested(Method("Intrinsic", IntrinsicToken, 1, returns: false), Shape));

        Assert.Empty(TypeTestFinder(bodies).Find(Method("Intrinsic", IntrinsicToken, 1, returns: false), 0));
        Assert.Equal(0, bodies.Reads);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new ArgumentTypeTestFinder(null!, Copies()));
        Assert.Throws<ArgumentNullException>(() => new ArgumentTypeTestFinder(CalleeUses(new Bodies()), null!));
        Assert.Throws<ArgumentNullException>(() => new ArgumentTypeTestFinder(CalleeUses(new Bodies()), Copies(), null!));
        Assert.Throws<ArgumentNullException>(() => TypeTestFinder(new Bodies()).Find(null!, 0));
    }

    private static CilMethodBody Tested(MethodInstanceModel method, CliTypeIdentity type) =>
        Body(method, Argument(0, 0), Tests(type, 1), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));

    private static CilMethodBody Forwards(MethodInstanceModel method, CliTypeIdentity type, params MethodInstanceModel[] callees) =>
        Body(method, [Argument(0, 0), Tests(type, 1), Row(CilOperation.Pop, 1),
            .. callees.SelectMany(static callee => new[] { Argument(0, 0), Calls(CilOperation.Call, callee, 1) }), Row(CilOperation.Return, 0)]);
}
