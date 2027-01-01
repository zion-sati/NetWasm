// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.KnownArguments.KnownArgumentTestKit;

namespace NetWasm.Compiler.Tests.Analysis.TypeFacts;

using static CilOperation;

// Bodies of three arguments and three locals of references. A rewritten one has its new locals from 3 on, and the rows name the
// instructions of the result that read one.
public sealed class PassedTypeTestRewriterTests
{
    private static readonly MethodInstanceModel Owner = Method("Owner", 1, 3);

    [Theory]
    [InlineData(UnboxAny)]
    [InlineData(CastClass)]
    [InlineData(IsInstance)]
    public void ACastWhereTheTestPassedReadsItsResult(CilOperation cast)
    {
        var body = Rewrite(Argument(0, 0), Asks(IsInstance, Square), Branch(BranchIfFalse, 6), Argument(0, 0), Asks(cast, Square), Row(Return, 1),
            Row(LoadNull, 0), Row(Return, 1));

        Assert.Equal([LoadArgument, IsInstance, StoreLocal, LoadLocal, BranchIfFalse, LoadLocal, Return, LoadNull, Return], body.Instructions.Select(static row => row.Operation));
        Assert.Equal([2, 3, 5], Reads(body));
        Assert.Equal(new CilOperand.BranchTarget(7), body.Instructions[4].Operand);
        Assert.Equal(Square, body.LocalSignatureTypes[3]);
        Assert.Equal(CliValueKind.ManagedReference, body.Locals[3]);
    }

    // The branch goes there where the test passed, and the tests of a local are those of an argument.
    [Fact]
    public void ALocalIsReadWhereTheBranchIsTaken() => Assert.Equal([2, 3, 7], Reads(Rewrite(
        Loads(1), Asks(IsInstance, Square), Branch(BranchIfTrue, 5), Row(LoadNull, 0), Row(Return, 1), Loads(1), Asks(UnboxAny, Square), Row(Return, 1))));

    [Fact]
    public void AVariableMayBeStoredAheadOfTheTest() => Assert.Equal([4, 5, 7], Reads(Rewrite(
        Argument(0, 0), Stores(1), Loads(1), Asks(IsInstance, Square), Branch(BranchIfFalse, 8), Loads(1), Asks(UnboxAny, Square), Row(Return, 1),
        Row(LoadNull, 0), Row(Return, 1))));

    // One in a loop below it, one after a second test of the same, which is one more cast, and one of another variable's own.
    [Fact]
    public void EachCastBelowReadsTheFirstTest()
    {
        var body = Rewrite(
            Argument(0, 0), Asks(IsInstance, Square), Branch(BranchIfFalse, 17),
            Argument(0, 0), Asks(IsInstance, Square), Branch(BranchIfFalse, 17),
            Argument(0, 0), Asks(CastClass, Square), Row(Pop, 1),
            Argument(1, 0), Asks(IsInstance, Square), Branch(BranchIfFalse, 6),
            Argument(1, 0), Asks(CastClass, Square), Row(Pop, 1), Argument(0, 0), Branch(BranchIfTrue, 6),
            Row(LoadNull, 0), Row(Return, 1));

        Assert.Equal([3, 3, 3, 3, 4, 4, 4], Locals(body));
        Assert.Equal(5, body.Locals.Length);
    }

    public static TheoryData<string> Kept =>
    [
        "OneTest", "AnotherType", "AnotherVariable", "ALocalAndAnArgument", "AValueType", "WhereItFailed", "AfterThePathsMeet", "StoredThere", "StoredInTheSameBlock", "StoredInALoop",
        "AnArgumentStoredThere", "ItsAddressIsTaken", "NoBranchFollows", "ACastIsNoTest", "BothWaysLeadThere", "EnteredAtTheTest", "EnteredAtTheBranch", "TheCastIsEntered", "TheFirstInstruction", "NoVariable",
    ];

    [Theory]
    [MemberData(nameof(Kept))]
    public void AnyOtherBodyStays(string shape)
    {
        (CilOperation, CilOperand?, int)[] test = [Loads(0), Asks(IsInstance, Square)];
        (CilOperation, CilOperand?, int)[] cast = [Loads(0), Asks(CastClass, Square), Row(Return, 1)];
        (CilOperation, CilOperand?, int)[] none = [Row(LoadNull, 0), Row(Return, 1)];
        (CilOperation, CilOperand?, int)[] rows = shape switch
        {
            "OneTest" => [.. test, Branch(BranchIfFalse, 5), .. none, .. none],
            "AnotherType" => [.. test, Branch(BranchIfFalse, 6), Loads(0), Asks(CastClass, Circle), Row(Return, 1), .. none],
            "AnotherVariable" => [.. test, Branch(BranchIfFalse, 6), Loads(1), Asks(CastClass, Square), Row(Return, 1), .. none],
            "ALocalAndAnArgument" => [.. test, Branch(BranchIfFalse, 6), Argument(0, 0), Asks(CastClass, Square), Row(Return, 1), .. none],
            "NoVariable" => [Row(LoadNull, 0), Asks(IsInstance, Square), Branch(BranchIfFalse, 6), Row(LoadNull, 0), Asks(CastClass, Square), Row(Return, 1), .. none],
            "AValueType" => [Loads(0), Asks(IsInstance, Point), Branch(BranchIfFalse, 6), Loads(0), Asks(IsInstance, Point), Row(Return, 1), .. none],
            "WhereItFailed" => [.. test, Branch(BranchIfTrue, 6), .. cast, .. none],
            "AfterThePathsMeet" => [.. test, Branch(BranchIfFalse, 5), Row(Nop, 0), Row(Nop, 0), .. cast],
            "StoredThere" => [.. test, Branch(BranchIfFalse, 9), Argument(0, 0), Stores(0), Branch(CilOperation.Branch, 6), .. cast, .. none],
            "StoredInTheSameBlock" => [.. test, Branch(BranchIfFalse, 8), Argument(0, 0), Stores(0), .. cast, .. none],
            "StoredInALoop" => [.. test, Branch(BranchIfFalse, 11), Loads(0), Asks(CastClass, Square), Row(Pop, 1), Argument(0, 0), Stores(0), Argument(1, 0), Branch(BranchIfTrue, 3), .. none, .. none],
            "AnArgumentStoredThere" => [Argument(0, 0), Asks(IsInstance, Square), Branch(BranchIfFalse, 8), Loads(1), Row(StoreArgument, 1, new CilOperand.Index(0)),
                Argument(0, 0), Asks(CastClass, Square), Row(Return, 1), .. none],
            "ItsAddressIsTaken" => [Row(LoadLocalAddress, 0, new CilOperand.Index(0)), Row(Pop, 1), .. test, Branch(BranchIfFalse, 8), .. cast, .. none],
            "NoBranchFollows" => [.. test, Row(Pop, 1), .. cast],
            "ACastIsNoTest" => [Loads(0), Asks(CastClass, Square), Branch(BranchIfFalse, 6), .. cast, .. none],
            "BothWaysLeadThere" => [.. test, Branch(BranchIfTrue, 3), .. cast],
            "EnteredAtTheTest" => [Argument(0, 0), Argument(1, 1), Branch(BranchIfTrue, 5), Row(Pop, 1), Loads(0), Asks(IsInstance, Square), Branch(BranchIfFalse, 10), .. cast, .. none],
            "EnteredAtTheBranch" => [Argument(0, 0), Argument(1, 1), Branch(BranchIfTrue, 6), Row(Pop, 1), .. test, Branch(BranchIfFalse, 10), .. cast, .. none],
            "TheCastIsEntered" => [.. test, Branch(BranchIfFalse, 11), Argument(0, 0), Argument(1, 1), Branch(BranchIfTrue, 8), Row(Pop, 1), .. cast, Row(Nop, 0), .. none],
            _ => [Asks(IsInstance, Square), Row(Pop, 1), .. test, Row(Return, 1)],
        };
        var body = Bodied(rows);

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    // The edge of the leave skips the finally, so no block the test's branch leads to stores the variable.
    [Theory]
    [InlineData(CilExceptionRegionKind.Finally, false)]
    [InlineData(CilExceptionRegionKind.Fault, true)]
    public void AVariableAFinallyStoresIsTestedAgain(CilExceptionRegionKind kind, bool reads)
    {
        // if (local is Square) { try { } finally or fault { local = argument; } return (Square)local; } return null;
        var body = Bodied([Loads(0), Asks(IsInstance, Square), Branch(BranchIfFalse, 10), Row(Leave, 0, new CilOperand.BranchTarget(7)),
            Argument(0, 0), Stores(0), Row(EndFinally, 0), Loads(0), Asks(CastClass, Square), Row(Return, 1), Row(LoadNull, 0), Row(Return, 1)]) with
        {
            ExceptionRegions = [new CilExceptionRegion(kind, 3, 1, 4, 3, null, null)],
        };

        Assert.Equal(reads, body != Rewriter().Rewrite(body));
    }

    [Fact]
    public void ItsServicesAndBodyAreRequired()
    {
        var (graphs, entries, addresses, stores, dominance, tests) = (Graphs(), new NonFallthroughEntryFinder(), new AddressTakenVariableFinder(),
            new FinallyStoredVariableFinder(new SlotAccessReader()), new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()), new TypeTestReader());

        Assert.Throws<ArgumentNullException>(() => new PassedTypeTestRewriter(null!, entries, addresses, stores, dominance, tests));
        Assert.Throws<ArgumentNullException>(() => new PassedTypeTestRewriter(graphs, null!, addresses, stores, dominance, tests));
        Assert.Throws<ArgumentNullException>(() => new PassedTypeTestRewriter(graphs, entries, null!, stores, dominance, tests));
        Assert.Throws<ArgumentNullException>(() => new PassedTypeTestRewriter(graphs, entries, addresses, null!, dominance, tests));
        Assert.Throws<ArgumentNullException>(() => new PassedTypeTestRewriter(graphs, entries, addresses, stores, null!, tests));
        Assert.Throws<ArgumentNullException>(() => new PassedTypeTestRewriter(graphs, entries, addresses, stores, dominance, null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }

    private static PassedTypeTestRewriter Rewriter() => new(Graphs(), new NonFallthroughEntryFinder(), new AddressTakenVariableFinder(),
        new FinallyStoredVariableFinder(new SlotAccessReader()), new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()), new TypeTestReader());

    private static CilMethodBody Rewrite(params (CilOperation, CilOperand?, int)[] rows) => Rewriter().Rewrite(Bodied(rows));

    private static CilMethodBody Bodied((CilOperation, CilOperand?, int)[] rows) => Body(Owner, rows) with
    {
        Locals = [.. Enumerable.Repeat(CliValueKind.ManagedReference, 3)],
        LocalSignatureTypes = [.. Enumerable.Repeat(NetWasm.Compiler.Tests.Analysis.KnownArguments.KnownArgumentTestKit.Object, 3)],
    };

    private static IEnumerable<int> Reads(CilMethodBody body) => body.Instructions.Where(IsNew).Select(static row => row.Offset);

    // The new locals written or read, in order, but for each test's own store and load.
    private static IEnumerable<int> Locals(CilMethodBody body) => body.Instructions.Where(IsNew).Select(static row => ((CilOperand.Index)row.Operand).Value);

    private static bool IsNew(CilInstruction row) => row is { Operation: StoreLocal or LoadLocal, Operand: CilOperand.Index { Value: >= 3 } };

    private static (CilOperation, CilOperand?, int) Asks(CilOperation operation, CliTypeIdentity type) => Row(operation, 1, new CilOperand.TypeIdentity(type));

    private static (CilOperation, CilOperand?, int) Loads(int local) => Row(LoadLocal, 0, new CilOperand.Index(local));

    private static (CilOperation, CilOperand?, int) Stores(int local) => Row(StoreLocal, 1, new CilOperand.Index(local));

    private static (CilOperation, CilOperand?, int) Branch(CilOperation operation, int target) => Row(operation, operation == CilOperation.Branch ? 0 : 1, new CilOperand.BranchTarget(target));
}
