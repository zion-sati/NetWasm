// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.StateThreading.Entries;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading.Entries;

using static SequenceMachines;

// A protected block taken apart where it is entered, with nothing threaded.
public sealed class RegionSplitTests
{
    private static CilMethodBody Split(CilMethodBody body, int growth = 64)
    {
        var split = Assert.Single(Planner(growth).Plan(Graphs.Build(body)));
        var written = Writer().Write(split);
        IntegerCode.Validate(written);
        return written;
    }

    // Its first part makes the sequence, one goes on with it and needs no handler, and one reads the next element. The last
    // protected part keeps the region's own handler, and the other has a copy.
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void EveryWayThroughTheBlockDoesTheSame(bool consumerFinally, bool countsEveryFault)
    {
        var body = Count(consumerFinally: consumerFinally, countsEveryFault: countsEveryFault);

        var written = Split(body);

        AssertSame(body, written);
        Assert.Equal(consumerFinally ? 3 : 2, written.ExceptionRegions.Length);
        Assert.Equal(2, written.ExceptionRegions.Count(static region => region.Kind == CilExceptionRegionKind.Fault));
    }

    [Fact]
    public void ThePartsAreWhatTheEntryLeadsToAndWhatTheyShare()
    {
        var graph = Graphs.Build(Count());

        var split = Assert.Single(Planner().Plan(graph));

        // The tests with the block that only sets the state, the block that ends, the one that makes the sequence, and the loop.
        Assert.Equal([false, false, true, true], split.Parts.Select(static part => part.IsProtected));
        Assert.Equal(3, split.Parts[0].Blocks.Length);
        Assert.All(split.Parts, part => Assert.Contains(part.Entry, part.Blocks));
        Assert.All(split.PartOf, block => Assert.Contains(block.Key, split.Parts[block.Value].Blocks));
        Assert.Same(graph.MethodBody.ExceptionRegions[0], split.Region);
    }

    // The handler's copies may take as much room as the state's paths may.
    [Theory]
    [InlineData(8, true)]
    [InlineData(7, false)]
    public void ACopyOfTheHandlerNeedsRoom(int growth, bool splits) =>
        Assert.Equal(splits, Planner(growth).Plan(Graphs.Build(Count())).Any());

    private static IntegerCode Start() => new IntegerCode().Op(CilOperation.Nop).Label("try").Arg(0).Go(CilOperation.BranchIfFalse, "zero");

    private static IntegerCode Throws(IntegerCode code, int argument) => code.Ld(1).Arg(argument).Op(CilOperation.Divide).Op(CilOperation.Pop);

    private static CilMethodBody Body(IntegerCode code, params (CilExceptionRegionKind Kind, string Try, string Handler, string End)[] regions) =>
        code.Body([.. Enumerable.Repeat(CliValueKind.I4, 3)], code => [.. regions.Select(region => Region(region.Kind, code, region.Try, region.Handler, region.End))]) with
        {
            InitializesLocals = true,
        };

    private static void AssertSameForSmallArguments(CilMethodBody body, CilMethodBody written)
    {
        for (var a = -1; a < 3; a++)
        {
            for (var b = -1; b < 3; b++)
            {
                for (var c = -1; c < 3; c++) Assert.Equal(IntegerCode.Run(body, a, b, c), IntegerCode.Run(written, a, b, c));
            }
        }
    }

    // A finally inside one part and one inside the handler, with a finally around it all that ends with the method's code.
    [Fact]
    public void TheRegionsInsideAndAroundGoWithTheirCode()
    {
        var code = Start().Label("one");
        Throws(code.Add(Log, 1).Label("inner"), 1).Go(CilOperation.Leave, "inner after")
            .Label("inner finally").Add(Log, 10).Op(CilOperation.EndFinally).Label("inner after");
        Throws(code, 2).Go(CilOperation.Leave, "end").Label("zero").Add(Log, 100);
        Throws(code, 1).Go(CilOperation.Leave, "end")
            .Label("fault").Add(Log, 1000).Label("handler inner").Op(CilOperation.Nop).Go(CilOperation.Leave, "handler after")
            .Label("handler finally").Add(Log, 3000).Op(CilOperation.EndFinally).Label("handler after").Op(CilOperation.EndFinally)
            .Label("end").Go(CilOperation.Leave, "last").Label("last").Load(Log).Op(CilOperation.Return)
            .Label("outer finally").Add(Log, 20_000).Op(CilOperation.EndFinally);
        var body = Body(code, (CilExceptionRegionKind.Finally, "inner", "inner finally", "inner after"),
            (CilExceptionRegionKind.Finally, "handler inner", "handler finally", "handler after"), (CilExceptionRegionKind.Fault, "try", "fault", "end"));
        // Its handler comes after the code it lets run on.
        var outer = new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, code["last"], code["outer finally"], code.Count - code["outer finally"], null, null);
        body = body with { ExceptionRegions = body.ExceptionRegions.Add(outer) };
        IntegerCode.Validate(body);

        var written = Split(body);

        AssertSameForSmallArguments(body, written);
        Assert.Equal(6, written.ExceptionRegions.Length);
    }

    // A catch with a filter in the handler is copied with it. The runner knows no filters, so only the regions are compared.
    [Fact]
    public void AFilterInTheHandlerIsCopiedToo()
    {
        var code = Throws(Start(), 1).Go(CilOperation.Leave, "end").Label("zero");
        Throws(code, 2).Go(CilOperation.Leave, "end").Label("fault").Op(CilOperation.Nop).Label("tried").Go(CilOperation.Leave, "handled")
            .Label("filter").Op(CilOperation.Pop).Ld(1).Op(CilOperation.EndFilter).Label("filtered").Op(CilOperation.Pop).Go(CilOperation.Leave, "handled")
            .Label("handled").Op(CilOperation.EndFinally).Label("end").Ld(0).Op(CilOperation.Return);
        var body = Body(code, (CilExceptionRegionKind.Filter, "tried", "filtered", "handled"), (CilExceptionRegionKind.Fault, "try", "fault", "end"));
        body = body with { ExceptionRegions = [body.ExceptionRegions[0] with { TryLength = 1, FilterOffset = code["filter"] }, body.ExceptionRegions[1]] };
        IntegerCode.Validate(body);

        var filters = Split(body).ExceptionRegions.Where(static region => region.Kind == CilExceptionRegionKind.Filter).ToArray();

        Assert.Equal(2, filters.Length);
        Assert.All(filters, static region => Assert.Equal(region.TryOffset + region.TryLength, region.FilterOffset));
    }

    // With nothing left that can throw, the handler goes with what is in it, and the leaves are branches.
    [Fact]
    public void ABlockThatCannotThrowIsProtectedNoMore()
    {
        var body = Body(Start().Add(Log, 1).Go(CilOperation.Leave, "end").Label("zero").Add(Log, 2).Go(CilOperation.Leave, "end")
            .Label("fault").Op(CilOperation.Nop).Label("in handler").Go(CilOperation.Leave, "handled")
            .Label("handler finally").Op(CilOperation.EndFinally).Label("handled").Op(CilOperation.EndFinally)
            .Label("end").Load(Log).Op(CilOperation.Return),
            (CilExceptionRegionKind.Finally, "in handler", "handler finally", "handled"), (CilExceptionRegionKind.Fault, "try", "fault", "end"));
        IntegerCode.Validate(body);

        var written = Split(body);

        AssertSameForSmallArguments(body, written);
        Assert.Empty(written.ExceptionRegions);
        Assert.DoesNotContain(written.Instructions, static instruction => instruction.Operation == CilOperation.Leave);
    }

    // The block is left past a finally around it from a part with no handler: that leave stays one.
    [Fact]
    public void ALeaveOfTheRegionAroundStaysALeave()
    {
        var code = Start().Add(Log, 1).Go(CilOperation.Leave, "end").Label("zero");
        Throws(code, 1).Go(CilOperation.Leave, "after").Label("fault").Add(Log, 50).Op(CilOperation.EndFinally)
            .Label("after").Go(CilOperation.Leave, "end").Label("finally").Add(Log, 300).Op(CilOperation.EndFinally)
            .Label("end").Load(Log).Op(CilOperation.Return);
        var body = Body(code, (CilExceptionRegionKind.Fault, "try", "fault", "after"));
        body = body with { ExceptionRegions = [body.ExceptionRegions[0], new(CilExceptionRegionKind.Finally, 0, code["finally"], code["finally"], code["end"] - code["finally"], null, null)] };

        AssertSameForSmallArguments(body, Split(body));
    }

    // In a catch handler that ends the method: one way without a handler leaves the catch, the other stays in it.
    [Fact]
    public void ABlockInsideAHandlerIsSplitInIt()
    {
        var code = new IntegerCode().Op(CilOperation.Nop).Label("outer").Ld(1).Ld(0).Op(CilOperation.Divide).Op(CilOperation.Pop).Go(CilOperation.Leave, "last")
            .Label("last").Load(Log).Op(CilOperation.Return)
            .Label("catch").Op(CilOperation.Pop).Label("try").Arg(0).Go(CilOperation.BranchIfFalse, "zero");
        Throws(code, 1).Go(CilOperation.Leave, "after").Label("zero").Add(Log, 1).Go(CilOperation.Branch, "asks")
            .Label("asks").Arg(1).Go(CilOperation.BranchIfTrue, "stays")
            .Go(CilOperation.Leave, "last").Label("stays").Go(CilOperation.Leave, "after")
            .Label("fault").Add(Log, 50).Op(CilOperation.EndFinally).Label("after").Add(Log, 300).Go(CilOperation.Leave, "last");
        var body = Body(code, (CilExceptionRegionKind.Fault, "try", "fault", "after"));
        body = body with
        {
            ExceptionRegions = body.ExceptionRegions.Add(new(CilExceptionRegionKind.Catch, code["outer"], code["last"] - code["outer"],
                code["catch"], code.Count - code["catch"], new EntityKey(new AssemblyIdentity("fixture"), 0x02000001), null)),
        };
        IntegerCode.Validate(body);

        var written = Split(body);

        AssertSameForSmallArguments(body, written);
        Assert.Equal(301, IntegerCode.Run(written, 0, 1, 0));
        Assert.Equal(1, IntegerCode.Run(written, 0, 0, 0));
    }

    // The part that goes on by itself into another one, and a test that leaves the part, each get a way out of it.
    [Fact]
    public void APartIsLeftFromATestAndAtItsEnd()
    {
        var code = Throws(Start(), 1).Arg(2).Go(CilOperation.BranchIfTrue, "shared").Add(Log, 1).Go(CilOperation.Branch, "shared").Label("zero");
        Throws(code, 2).Add(Log, 5).Label("shared");
        Throws(code, 1).Add(Log, 7).Go(CilOperation.Leave, "end").Label("fault").Add(Log, 50).Op(CilOperation.EndFinally).Label("end").Load(Log).Op(CilOperation.Return);
        var body = Body(code, (CilExceptionRegionKind.Fault, "try", "fault", "end"));
        IntegerCode.Validate(body);

        var written = Split(body);

        AssertSameForSmallArguments(body, written);
        Assert.Equal(3, written.ExceptionRegions.Length);
    }

    public static TheoryData<string> Whole => ["starts with another", "one way on", "no test", "keeps a value", "enters a region", "dead code", "finally"];

    [Theory]
    [MemberData(nameof(Whole))]
    public void AnyOtherBlockStaysWhole(string why)
    {
        var code = new IntegerCode().Op(CilOperation.Nop).Label("try");
        switch (why)
        {
            case "one way on":
                Throws(code.Arg(0).Go(CilOperation.BranchIfFalse, "zero").Op(CilOperation.Nop).Label("zero"), 1);
                break;
            case "no test":
                Throws(code, 1).Arg(0).Go(CilOperation.BranchIfFalse, "zero").Add(Log, 1).Label("zero").Op(CilOperation.Nop);
                break;
            // Both ways take a number along.
            case "keeps a value":
                Throws(code.Ld(3).Arg(0).Go(CilOperation.BranchIfFalse, "zero"), 1).Store(Log).Go(CilOperation.Leave, "end").Label("zero").Store(Log);
                Throws(code, 2);
                break;
            // The way on without a jump runs into another protected block.
            case "enters a region":
                Throws(code.Arg(0).Go(CilOperation.BranchIfFalse, "zero").Label("inner"), 1).Go(CilOperation.Leave, "zero")
                    .Label("inner finally").Op(CilOperation.EndFinally).Label("zero");
                Throws(code, 2);
                break;
            case "dead code":
                Throws(code.Arg(0).Go(CilOperation.BranchIfFalse, "zero"), 1).Go(CilOperation.Leave, "end").Op(CilOperation.Nop).Go(CilOperation.Leave, "end").Label("zero");
                Throws(code, 2);
                break;
            default:
                Throws(code.Arg(0).Go(CilOperation.BranchIfFalse, "zero"), 1).Go(CilOperation.Leave, "end").Label("zero");
                Throws(code, 2);
                break;
        }
        code.Go(CilOperation.Leave, "end").Label("fault").Add(Log, 1).Op(CilOperation.EndFinally).Label("end").Load(Log).Op(CilOperation.Return);
        var kind = why == "finally" ? CilExceptionRegionKind.Finally : CilExceptionRegionKind.Fault;
        var body = why == "enters a region"
            ? Body(code, (CilExceptionRegionKind.Finally, "inner", "inner finally", "zero"), (kind, "try", "fault", "end"))
            : Body(code, (kind, "try", "fault", "end"));
        IntegerCode.Validate(body);
        if (why == "starts with another") body = body with { ExceptionRegions = body.ExceptionRegions.Add(body.ExceptionRegions[0] with { Kind = CilExceptionRegionKind.Finally }) };

        Assert.Empty(Planner().Plan(Graphs.Build(body)));
    }

    // The innermost region is offered first.
    [Fact]
    public void AnInnerRegionComesFirst()
    {
        var code = Start();
        Throws(code, 1).Op(CilOperation.Nop).Label("inner").Arg(1).Go(CilOperation.BranchIfFalse, "inner zero");
        Throws(code, 1).Go(CilOperation.Leave, "zero").Label("inner zero");
        Throws(code, 2).Go(CilOperation.Leave, "zero").Label("inner fault").Op(CilOperation.EndFinally).Label("zero");
        Throws(code, 2).Go(CilOperation.Leave, "end").Label("fault").Op(CilOperation.EndFinally).Label("end").Ld(0).Op(CilOperation.Return);
        var body = Body(code, (CilExceptionRegionKind.Fault, "try", "fault", "end"), (CilExceptionRegionKind.Fault, "inner", "inner fault", "zero"));
        IntegerCode.Validate(body);

        Assert.Equal([body.ExceptionRegions[1], body.ExceptionRegions[0]], Planner().Plan(Graphs.Build(body)).Select(static split => split.Region));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var graph = Graphs.Build(Count());
        var split = Planner().Plan(graph).First();
        var region = graph.MethodBody.ExceptionRegions[0];
        var targets = new SplitTargetReader();
        var tests = new EntryTestFinder(Quiet);
        var writer = new RegionPartWriter(targets);
        var kept = new KeptBlockWriter(targets);
        Assert.Throws<ArgumentNullException>(() => new EntryTestFinder(null!));
        Assert.Throws<ArgumentNullException>(() => tests.Find(null!, region));
        Assert.Throws<ArgumentNullException>(() => tests.Find(graph, null!));
        Assert.Throws<ArgumentNullException>(() => new RegionPartFinder(null!, Quiet));
        Assert.Throws<ArgumentNullException>(() => new RegionPartFinder(new ExceptionalDominanceAnalyzer(new DominatorTreeBuilder()), null!));
        Assert.Throws<ArgumentNullException>(() => Parts().Find(null!, new HashSet<int>()));
        Assert.Throws<ArgumentNullException>(() => Parts().Find(graph, null!));
        Assert.Throws<ArgumentNullException>(() => new RegionEntrySplitPlanner(null!, Parts(), Stacks(), 1));
        Assert.Throws<ArgumentNullException>(() => new RegionEntrySplitPlanner(tests, null!, Stacks(), 1));
        Assert.Throws<ArgumentNullException>(() => new RegionEntrySplitPlanner(tests, Parts(), null!, 1));
        Assert.Throws<ArgumentNullException>(() => Planner().Plan(null!).Any());
        Assert.Throws<ArgumentNullException>(() => targets.Read(null!, 0));
        Assert.Throws<ArgumentNullException>(() => new RegionPartWriter(null!));
        Assert.Throws<ArgumentNullException>(() => writer.Write(null!, split, 0));
        Assert.Throws<ArgumentNullException>(() => writer.Write(new LabeledCode(), null!, 0));
        Assert.Throws<ArgumentNullException>(() => new KeptBlockWriter(null!));
        Assert.Throws<ArgumentNullException>(() => kept.Write(null!, split, graph.Entry, null));
        Assert.Throws<ArgumentNullException>(() => kept.Write(new LabeledCode(), null!, graph.Entry, null));
        Assert.Throws<ArgumentNullException>(() => kept.Write(new LabeledCode(), split, null!, null));
        Assert.Throws<ArgumentNullException>(() => new SplitRegionReader().Read(null!, split));
        Assert.Throws<ArgumentNullException>(() => new SplitRegionReader().Read(new LabeledCode(), null!));
        Assert.Throws<ArgumentNullException>(() => new RegionSplitWriter(null!, kept, new SplitRegionReader(), new CodeLabelResolver()));
        Assert.Throws<ArgumentNullException>(() => new RegionSplitWriter(writer, null!, new SplitRegionReader(), new CodeLabelResolver()));
        Assert.Throws<ArgumentNullException>(() => new RegionSplitWriter(writer, kept, null!, new CodeLabelResolver()));
        Assert.Throws<ArgumentNullException>(() => new RegionSplitWriter(writer, kept, new SplitRegionReader(), null!));
        Assert.Throws<ArgumentNullException>(() => new CodeLabelResolver().Resolve(null!));
        Assert.Throws<ArgumentNullException>(() => Writer().Write(null!));
    }
}
