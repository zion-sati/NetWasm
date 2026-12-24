// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

public sealed class KnownArgumentValueReaderTests
{
    private static readonly CliTypeIdentity Holder = CliTypeIdentity.Named(Assembly, "Fixture", "Holder`1", false);

    [Fact]
    public void NullConstantsAndAllocationsOfAClassAreKnown()
    {
        var closed = CliTypeIdentity.GenericInstantiation(Holder, [Square]);
        var body = Body(Method("Owner", 1, 2),
            Row(CilOperation.LoadNull, 0),
            Calls(CilOperation.NewObject, Constructor(30, Square), 0),
            Calls(CilOperation.NewObject, Constructor(31, closed), 0),
            // A struct, an open instantiation and a rectangular array are no objects of one known class.
            Calls(CilOperation.NewObject, Constructor(32, Point), 0),
            Calls(CilOperation.NewObject, Constructor(33, CliTypeIdentity.GenericInstantiation(Holder,
                [CliTypeIdentity.GenericParameter(false, 0)])), 0),
            Calls(CilOperation.NewObject, Constructor(34, CliTypeIdentity.Array(Square, 2)), 0),
            Row(CilOperation.NewObject, 0),
            Row(CilOperation.LoadInt32, 0, new CilOperand.ConstantI4(1)),
            Argument(0, 0),
            Row(CilOperation.Return, 0));

        Assert.Same(KnownNull.Instance, Read(body, 0));
        Assert.Equal(new KnownExactObject(Square), Read(body, 1));
        Assert.Equal(new KnownExactObject(closed), Read(body, 2));
        Assert.All(Enumerable.Range(3, 4), index => Assert.Null(Read(body, index)));
        Assert.Equal(new KnownInt32(1), Read(body, 7));
        Assert.Null(Read(body, 8));
    }

    // A delegate's method is known where ldftn loads the function its constructor takes; any other function, or ldftn
    // passed to a constructor of a class that is no delegate, leaves just the object's class known.
    [Fact]
    public void ANewDelegateIsItsTypeOverTheMethodLdftnLoads()
    {
        var target = Method("Target", 50, 2);
        var body = Body(Method("Owner", 1, 1),
            Row(CilOperation.LoadNull, 0), Calls(CilOperation.LoadFunction, target, 1), Calls(CilOperation.NewObject, DelegateConstructor, 2),
            Row(CilOperation.LoadNull, 1), Argument(0, 2), Calls(CilOperation.NewObject, DelegateConstructor, 3),
            Row(CilOperation.LoadNull, 2), Calls(CilOperation.LoadFunction, target, 3),
            Calls(CilOperation.NewObject, Method(".ctor", 35, 2, isStatic: false, declaringType: Square, returns: false), 4),
            Row(CilOperation.Return, 3));

        Assert.Equal(new KnownDelegateObject(Comparison, target), Read(body, 2));
        Assert.Equal(new KnownExactObject(Comparison), Read(body, 5));
        Assert.Equal(new KnownExactObject(Square), Read(body, 8));
    }

    // A default comparer's getter is an object of exactly the class the selector chooses; an instance method of that name,
    // a getter the selector chooses nothing for, and any other call are not known.
    [Fact]
    public void ADefaultComparersGetterIsAnObjectOfTheChosenClass()
    {
        var body = Body(Method("Owner", 1, 0, returns: false),
            Calls(CilOperation.Call, DefaultGetter, 0),
            Row(CilOperation.LoadNull, 1),
            Calls(CilOperation.Call, DefaultGetter with { Definition = DefaultGetter.Definition with { IsStatic = false } }, 2),
            Calls(CilOperation.Call, Method("get_Default", 81, 0), 2),
            Calls(CilOperation.Call, Method("Create", 82, 0), 3),
            Row(CilOperation.Pop, 4), Row(CilOperation.Pop, 3), Row(CilOperation.Pop, 2), Row(CilOperation.Pop, 1),
            Row(CilOperation.Return, 0));

        Assert.Equal(new KnownExactObject(Square), Read(body, 0));
        Assert.All([2, 3, 4], index => Assert.Null(Read(body, index)));
    }

    // Either copy a dup pushes is its input's value, through any number of dups; a dup of values that meet where paths join
    // has none.
    [Fact]
    public void ADupCopiesItsInputsValue()
    {
        var target = Method("Target", 50, 2);
        var body = Body(Method("Owner", 1, 1),
            Calls(CilOperation.NewObject, Constructor(30, Square), 0), Row(CilOperation.Duplicate, 1), Row(CilOperation.Duplicate, 2),
            Row(CilOperation.Pop, 3), Row(CilOperation.Pop, 2),
            Row(CilOperation.LoadNull, 1), Row(CilOperation.Duplicate, 2), Row(CilOperation.Pop, 3), Row(CilOperation.Pop, 2),
            Row(CilOperation.LoadNull, 1), Calls(CilOperation.LoadFunction, target, 2), Calls(CilOperation.NewObject, DelegateConstructor, 3),
            Row(CilOperation.Duplicate, 2), Row(CilOperation.Pop, 3), Row(CilOperation.Pop, 2),
            Argument(0, 1), Row(CilOperation.BranchIfTrue, 2, new CilOperand.BranchTarget(19)),
            Row(CilOperation.LoadNull, 1), Row(CilOperation.Branch, 2, new CilOperand.BranchTarget(20)),
            Calls(CilOperation.NewObject, Constructor(30, Square), 1), Row(CilOperation.Duplicate, 2),
            Row(CilOperation.Pop, 3), Row(CilOperation.Pop, 2), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));

        Assert.Equal(new KnownExactObject(Square), Read(body, 1));
        Assert.Equal(new KnownExactObject(Square), Read(body, 2));
        Assert.Same(KnownNull.Instance, Read(body, 6));
        Assert.Equal(new KnownDelegateObject(Comparison, target), Read(body, 12));
        Assert.Null(Read(body, 20));
    }

    [Fact]
    public void ACopysArgumentIsTheValueItFixes()
    {
        var owner = Method("Owner", 1, 2);
        var copy = Body(Copy(owner, new KnownArgument(1, KnownNull.Instance)), Argument(0, 0), Argument(1, 1), Row(CilOperation.Return, 2));
        var plain = Body(owner, Argument(1, 0), Row(CilOperation.Return, 1));

        Assert.Null(Read(copy, 0));
        Assert.Same(KnownNull.Instance, Read(copy, 1));
        Assert.Null(Read(plain, 0));
        var noInstance = plain with { MethodInstance = null };
        Written(noInstance, 0, 1);
        Assert.Null(Read(noInstance, 0));
        // A copy's set read without its arguments followed knows none of them.
        Assert.Null(Values().Read(Analyzer().Analyze(copy, []), 1));
    }

    // A load reads what the stores that reach it store: an argument overwritten with another the copy knows reads that
    // one's value.
    [Fact]
    public void ALoadAfterAStoreReadsTheStoredValue()
    {
        var copy = Copy(Method("Owner", 1, 2), new KnownArgument(0, new KnownExactObject(Square)), new KnownArgument(1, KnownNull.Instance));
        var body = Body(copy, Argument(0, 0), Row(CilOperation.StoreArgument, 1, new CilOperand.Index(1)), Argument(1, 0),
            Row(CilOperation.Return, 1));

        Assert.Equal(new KnownExactObject(Square), Read(body, 2));
    }

    // A store of a value two paths push, and one no path reaches (no stack for it), store no known value; and a method
    // that is no copy has no known value on entry, though its argument be followed.
    [Fact]
    public void AStoreOfAJoinOrOfUnreachedCodeAndTheEntryValueOfNoCopyAreNotKnown()
    {
        var copy = Copy(Method("Owner", 1, 2), new KnownArgument(0, KnownNull.Instance));
        var joined = Body(copy,
            Argument(1, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(4)),
            Row(CilOperation.LoadNull, 0), Row(CilOperation.Branch, 1, new CilOperand.BranchTarget(5)),
            Calls(CilOperation.NewObject, Constructor(30, Square), 0),
            Row(CilOperation.StoreArgument, 1, new CilOperand.Index(0)),
            Argument(0, 0), Row(CilOperation.Return, 1));
        var unreached = Body(copy,
            Row(CilOperation.Branch, 0, new CilOperand.BranchTarget(3)),
            Row(CilOperation.LoadNull, 0), Row(CilOperation.StoreArgument, 1, new CilOperand.Index(0)),
            Argument(0, 0), Row(CilOperation.Return, 1));
        var plain = Body(Method("Owner", 1, 2), Argument(0, 0), Row(CilOperation.Return, 1));
        var noInstance = plain with { MethodInstance = null };
        Written(noInstance, 0, 1);
        var unreachedAnalyzer = new KnownValueBodyAnalyzer(Graphs(), new Validator { Unreached = { 1, 2 } }, Origins(),
            new ReachingStores(StoredSlots.Arguments), StoredSlots.Arguments);

        Assert.Null(Read(joined, 6));
        Assert.Null(Values().Read(unreachedAnalyzer.Analyze(unreached, [0]), 3));
        Assert.Null(Values().Read(Analyzer().Analyze(plain, [0]), 0));
        Assert.Null(Values().Read(Analyzer().Analyze(noInstance, [0]), 0));
    }

    // A local holds what its stores store when they all store one value, passed from local to local or not.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ALocalHoldsTheOneValueItsStoresStore(bool same)
    {
        var body = Body(Method("Owner", 1, 1),
            Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(5)),
            Calls(CilOperation.NewObject, Constructor(30, Square), 0), Row(CilOperation.StoreLocal, 1, new CilOperand.Index(0)),
            Row(CilOperation.Branch, 0, new CilOperand.BranchTarget(7)),
            Calls(CilOperation.NewObject, Constructor(31, same ? Square : Circle), 0), Row(CilOperation.StoreLocal, 1, new CilOperand.Index(0)),
            Row(CilOperation.LoadLocal, 0, new CilOperand.Index(0)), Row(CilOperation.StoreLocal, 1, new CilOperand.Index(1)),
            Row(CilOperation.LoadLocal, 0, new CilOperand.Index(1)), Row(CilOperation.Return, 1));
        var locals = new KnownValueBodyAnalyzer(Graphs(), new Validator(), Origins(), new ReachingStores(StoredSlots.Locals), StoredSlots.Locals);

        Assert.Equal(same ? new KnownExactObject(Square) : null, Values().Read(locals.Analyze(body, [0, 1]), 9));
    }

    // A store whose value comes back to it through a loop, `p = p` or two arguments swapped, meets itself being read and
    // has no value, so the loads it reaches read none; the reading ends.
    [Fact]
    public void AStoreWhoseValueComesBackToItThroughALoopIsNotKnown()
    {
        var square = new KnownExactObject(Square);
        var same = Body(Copy(Method("Owner", 1, 2), new KnownArgument(0, square), new KnownArgument(1, KnownNull.Instance)),
            Argument(1, 0), Row(CilOperation.BranchIfFalse, 1, new CilOperand.BranchTarget(5)),
            Argument(0, 0), Row(CilOperation.StoreArgument, 1, new CilOperand.Index(0)),
            Row(CilOperation.Branch, 0, new CilOperand.BranchTarget(0)),
            Argument(0, 0), Row(CilOperation.Return, 1));
        var swapped = Body(Copy(Method("Owner", 2, 3), new KnownArgument(0, square), new KnownArgument(1, square),
                new KnownArgument(2, KnownNull.Instance)),
            Argument(2, 0), Row(CilOperation.BranchIfFalse, 1, new CilOperand.BranchTarget(7)),
            Argument(0, 0), Row(CilOperation.StoreArgument, 1, new CilOperand.Index(1)),
            Argument(1, 0), Row(CilOperation.StoreArgument, 1, new CilOperand.Index(0)),
            Row(CilOperation.Branch, 0, new CilOperand.BranchTarget(0)),
            Argument(0, 0), Row(CilOperation.Return, 1));

        Assert.Null(Read(same, 5));
        Assert.Null(Read(swapped, 7));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {

        Assert.Throws<ArgumentNullException>(() => new KnownArgumentValueReader(null!, new DelegateMethods(), new Comparers()));
        Assert.Throws<ArgumentNullException>(() => new KnownArgumentValueReader(Resolver.Instance, null!, new Comparers()));
        Assert.Throws<ArgumentNullException>(() => new KnownArgumentValueReader(Resolver.Instance, new DelegateMethods(), null!));
        Assert.Throws<ArgumentNullException>(() => Values().Read(null!, 0));
    }

    private static KnownValue? Read(CilMethodBody body, int producer) => Values().Read(Analyzed(body), producer);

    private static MethodInstanceModel Constructor(int token, CliTypeIdentity type) =>
        Method(".ctor", token, 0, isStatic: false, declaringType: type, returns: false);
}
