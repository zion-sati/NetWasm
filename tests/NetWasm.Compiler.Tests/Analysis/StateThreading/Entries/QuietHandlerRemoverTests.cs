// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.StateThreading.Entries;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading.Entries;

using static Fusion.ShownBodies;
using static SequenceMachines;

public sealed class QuietHandlerRemoverTests
{
    private static readonly QuietHandlerRemover Remover = new(new QuietHandlerFinder(Quiet));

    private static CilMethodBody Body(IntegerCode code, params (string Try, string Handler, string End, CilExceptionRegionKind Kind)[] regions) =>
        code.Body([CliValueKind.I4, CliValueKind.I4, CliValueKind.I4], code => [.. regions.Select(region => Region(region.Kind, code, region.Try, region.Handler, region.End))]);

    // Two handlers pass a number on, which nothing else reads.
    [Theory]
    [InlineData(CilExceptionRegionKind.Finally)]
    [InlineData(CilExceptionRegionKind.Fault)]
    public void AHandlerThatOnlyMovesItsOwnLocalsIsEmptied(CilExceptionRegionKind kind)
    {
        var body = Body(new IntegerCode().Op(CilOperation.Nop).Label("a").Ld(3).Store(0).Go(CilOperation.Leave, "between")
            .Label("a handler").Load(0).Go(CilOperation.BranchIfTrue, "a end").Load(0).Store(1).Label("a end").Op(CilOperation.EndFinally)
            .Label("between").Op(CilOperation.Nop).Label("b").Go(CilOperation.Leave, "end")
            .Label("b handler").Load(1).Store(0).Op(CilOperation.EndFinally).Label("end").Arg(0).Op(CilOperation.Return),
            ("a", "a handler", "between", kind), ("b", "b handler", "end", kind));

        var emptied = Remover.Rewrite(body);

        IntegerCode.Validate(emptied);
        Assert.Equal("Nop LoadInt32 StoreLocal:0 Leave->9 Nop Nop Nop Nop EndFinally Nop Leave->14 Nop Nop EndFinally LoadArgument:0 Return", Show(emptied));
        Assert.Equal(body.ExceptionRegions, emptied.ExceptionRegions);
    }

    // The first is read by the method, and only through it the second.
    [Fact]
    public void AHandlerStaysWithTheOnesThatStoreForIt()
    {
        var body = Body(new IntegerCode().Op(CilOperation.Nop).Label("a").Go(CilOperation.Leave, "between")
            .Label("a handler").Load(1).Store(0).Op(CilOperation.EndFinally)
            .Label("between").Op(CilOperation.Nop).Label("b").Go(CilOperation.Leave, "end")
            .Label("b handler").Ld(4).Store(1).Op(CilOperation.EndFinally).Label("end").Load(0).Op(CilOperation.Return),
            ("a", "a handler", "between", CilExceptionRegionKind.Finally), ("b", "b handler", "end", CilExceptionRegionKind.Finally));

        Assert.Same(body, Remover.Rewrite(body));
    }

    // The handler of a region inside one that is emptied goes with its code, and so does the region.
    [Fact]
    public void ARegionInAnEmptiedHandlerGoes()
    {
        var body = Body(new IntegerCode().Op(CilOperation.Nop).Label("outer").Go(CilOperation.Leave, "end")
            .Label("outer handler").Op(CilOperation.Nop).Label("inner").Go(CilOperation.Leave, "after")
            .Label("inner handler").Ld(1).Store(0).Op(CilOperation.EndFinally).Label("after").Load(0).Store(1).Op(CilOperation.EndFinally)
            .Label("end").Arg(0).Op(CilOperation.Return),
            ("inner", "inner handler", "after", CilExceptionRegionKind.Finally), ("outer", "outer handler", "end", CilExceptionRegionKind.Fault));

        var emptied = Remover.Rewrite(body);

        IntegerCode.Validate(emptied);
        Assert.Equal("Nop Leave->10 Nop Nop Nop Nop Nop Nop Nop EndFinally LoadArgument:0 Return", Show(emptied));
        Assert.Equal([body.ExceptionRegions[1]], emptied.ExceptionRegions.AsEnumerable());
    }

    // A handler that is the method's last code.
    [Fact]
    public void AHandlerAtTheEndIsEmptied()
    {
        var code = new IntegerCode().Op(CilOperation.Nop).Label("try").Go(CilOperation.Leave, "end").Label("end").Arg(0).Op(CilOperation.Return)
            .Label("handler").Ld(1).Store(0).Op(CilOperation.EndFinally);
        var body = code.Body([CliValueKind.I4], code => [new(CilExceptionRegionKind.Finally, code["try"], 1, code["handler"], 3, null, null)]);

        Assert.EndsWith("Return Nop Nop EndFinally", Show(Remover.Rewrite(body)));
    }

    public static TheoryData<string> Kept => ["throws", "runs for ever", "stores an argument", "read after", "address taken", "catch", "none"];

    [Theory]
    [MemberData(nameof(Kept))]
    public void AnyOtherHandlerStays(string why)
    {
        var code = new IntegerCode().Op(CilOperation.Nop).Label("try").Go(CilOperation.Leave, "end").Label("handler");
        _ = why switch
        {
            "throws" => code.Ld(1).Arg(0).Op(CilOperation.Divide).Store(0),
            "runs for ever" => code.Label("again").Arg(0).Go(CilOperation.BranchIfTrue, "again"),
            "stores an argument" => code.Ld(1).Op(CilOperation.StoreArgument, 0),
            "catch" => code.Store(0),
            _ => code.Ld(1).Store(0),
        };
        code = why == "catch" ? code.Go(CilOperation.Leave, "end") : code.Op(CilOperation.EndFinally);
        code.Label("end");
        if (why == "read after") code.Load(0).Op(CilOperation.Pop);
        if (why == "address taken") code.Op(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop);
        code.Arg(0).Op(CilOperation.Return);
        var kind = why == "catch" ? CilExceptionRegionKind.Catch : CilExceptionRegionKind.Finally;
        var body = why == "none" ? Body(code) : Body(code, ("try", "handler", "end", kind));

        Assert.Same(body, Remover.Rewrite(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new QuietHandlerRemover(null!));
        Assert.Throws<ArgumentNullException>(() => Remover.Rewrite(null!));
        Assert.Throws<ArgumentNullException>(() => new QuietHandlerFinder(null!));
        Assert.Throws<ArgumentNullException>(() => new QuietHandlerFinder(Quiet).Find(null!));
    }
}
