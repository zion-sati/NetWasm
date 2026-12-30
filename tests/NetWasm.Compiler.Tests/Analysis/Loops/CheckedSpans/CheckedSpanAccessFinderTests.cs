// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.LocalValues;
using NetWasm.Compiler.Analysis.Loops.CheckedSpans;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning;
using static NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning.ByRefFixtures;
using static NetWasm.Compiler.Tests.Analysis.Loops.CheckedSpans.CheckedSpanKit;
using static NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals.FieldLocalsKit;

namespace NetWasm.Compiler.Tests.Analysis.Loops.CheckedSpans;

public sealed class CheckedSpanAccessFinderTests
{
    public static TheoryData<string> Shown() => [.. Found.Keys];

    [Theory]
    [MemberData(nameof(Shown))]
    public void AnElementAtThePlaceACheckComparedIsFound(string shape)
    {
        var body = Loop(Found[shape]);

        var access = Assert.Single(Assert.Single(Find(body)).Value);

        Assert.Equal((Span, Room, Integer), (access.Span, access.Length, access.Element));
        Assert.Equal(CilOperation.Call, body.Instructions[access.Index].Operation);
    }

    public static TheoryData<string> NotShown() => [.. Missed.Keys];

    [Theory]
    [MemberData(nameof(NotShown))]
    public void AnElementThatNoCheckHoldsWithinASpanTheLoopLeavesAloneIsNotFound(string shape) => Assert.Empty(Find(Loop(Missed[shape])));

    [Fact]
    public void EachLoopHasItsOwnAndEachAccessOfOneIsFound()
    {
        var body = Method(static code => Named(Named(code, "first", static code => Checked(Checked(code))), "second", static code => code
            .Get(Span).Set(OtherSpan).Get(Place).Get(Room).Branch(CilOperation.BranchIfGreaterThanOrEqualUnsigned, "second.rare").Element(OtherSpan)).Return());

        var found = Find(body);

        Assert.Equal([2, 1], LoopsOf(body).Select(loop => found[loop.Head].Length));

        static CilBuilder Named(CilBuilder code, string name, Func<CilBuilder, CilBuilder> write) => write(code
            .Branch(CilOperation.Branch, $"{name}.test").Label($"{name}.start"))
            .Label(name == "first" ? "rare" : $"{name}.rare").Label($"{name}.test").Argument(1)
            .Branch(CilOperation.BranchIfTrue, $"{name}.start");
    }

    // Another loop may write what one leaves alone.
    [Fact]
    public void OnlyWhatTheLoopItselfWritesCounts()
    {
        var body = Method(static code => code.Branch(CilOperation.Branch, "before.test").Label("before.start").Get(OtherSpan).Set(Span)
            .Label("before.test").Argument(1).Branch(CilOperation.BranchIfTrue, "before.start")
            .Branch(CilOperation.Branch, "test").Label("start").Check().Element().Label("rare")
            .Label("test").Argument(1).Branch(CilOperation.BranchIfTrue, "start").Return());

        Assert.Equal(LoopsOf(body)[1].Head, Assert.Single(Find(body)).Key);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var body = Loop();
        var values = new HeldValueRunner(new StoredLocalValueReader(new PlainSumSignReader()));
        var methods = new LocalMethodReader(new AddressTakenVariableFinder());
        var loads = new LocalLoadReader(new LocalValueFlow(Graphs, values, new HeldValueJoiner()), values);

        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!, LayoutOf(body), []));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(body, null!, []));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(body, LayoutOf(body), null!));
        Assert.Throws<ArgumentNullException>(() => { _ = new CheckedSpanAccessFinder(null!, methods, loads); });
        Assert.Throws<ArgumentNullException>(() => { _ = new CheckedSpanAccessFinder(new ByRefFixtures.Intrinsics(), null!, loads); });
        Assert.Throws<ArgumentNullException>(() => { _ = new CheckedSpanAccessFinder(new ByRefFixtures.Intrinsics(), methods, null!); });
    }

    private static IReadOnlyDictionary<int, System.Collections.Immutable.ImmutableArray<CheckedSpanAccess>> Find(CilMethodBody body) =>
        Finder().Find(body, LayoutOf(body), LoopsOf(body));

    private static readonly Dictionary<string, Func<CilBuilder, CilBuilder>> Found = new()
    {
        ["straight from the locals"] = Checked,
        ["with nops between"] = static code => code.Get(Place).Op(CilOperation.Nop).Get(Room).Op(CilOperation.Nop)
            .Branch(CilOperation.BranchIfGreaterThanOrEqualUnsigned, "rare").Op(CilOperation.Nop)
            .Get(Span).Op(CilOperation.Nop).Get(Place).Op(CilOperation.Nop).Op(CilOperation.ConvertNativeUInt).Op(CilOperation.Nop).Call(AddNative).Drop(),
        ["through the loop's copies"] = static code => code.Get(Span).Set(SpanCopy).Get(Room).Set(RoomCopy).Get(Place).Set(PlaceCopy)
            .Check(PlaceCopy, RoomCopy).Element(SpanCopy, PlaceCopy),
        ["compared through a copy and added without one"] = static code => code.Get(Place).Set(PlaceCopy).Check(PlaceCopy).Element(),
        ["with another branch out between"] = static code => code.Check().Argument(1).Branch(CilOperation.BranchIfTrue, "rare").Element(),
        ["behind another check"] = static code => code.Check(Counter).Check().Element(),
        ["behind a branch that lands on the check"] = static code => code.Argument(1).Branch(CilOperation.BranchIfTrue, "check").Op(CilOperation.Nop)
            .Label("check").Check().Element(),
    };

    private static readonly Dictionary<string, Func<CilBuilder, CilBuilder>> Missed = new()
    {
        ["no check"] = static code => code.Element(),
        ["a check behind it"] = static code => code.Element().Check(),
        ["a check of another place"] = static code => code.Check(Counter).Element(),
        ["another check since"] = static code => code.Check().Check(Counter).Element(),
        ["a signed comparison"] = static code => code.Get(Place).Get(Room).Branch(CilOperation.BranchIfGreaterThanOrEqualSigned, "rare").Element(),
        ["a comparison with a constant"] = static code => code.Get(Place).Int(8).Branch(CilOperation.BranchIfGreaterThanOrEqualUnsigned, "rare").Element(),
        ["a comparison of a constant"] = static code => code.Int(8).Get(Room).Branch(CilOperation.BranchIfGreaterThanOrEqualUnsigned, "rare").Element(),
        ["a branch that lands behind the check"] = static code => code.Argument(1).Branch(CilOperation.BranchIfTrue, "element")
            .Check().Label("element").Element(),
        ["a branch that lands between what the check compares"] = static code => code.Argument(1).Argument(1).Branch(CilOperation.BranchIfTrue, "length")
            .Drop().Get(Place).Label("length").Get(Room).Branch(CilOperation.BranchIfGreaterThanOrEqualUnsigned, "rare").Element(),
        ["a place that moved since"] = static code => code.Check().Get(Place).Int(1).Op(CilOperation.Add).Set(Place).Element(),
        ["a copy that is another place by then"] = static code => code.Get(Place).Set(PlaceCopy).Check(PlaceCopy).Get(Counter).Set(PlaceCopy)
            .Element(Span, PlaceCopy),
        ["a span the loop writes"] = static code => Checked(code).Get(OtherSpan).Set(Span),
        ["a copy of a span the loop writes"] = static code => code.Get(Span).Set(SpanCopy).Check().Element(SpanCopy).Get(OtherSpan).Set(Span),
        ["a length the loop writes"] = static code => Checked(code).Int(1).Set(Room),
        ["a copy of a length the loop writes"] = static code => code.Get(Room).Set(RoomCopy).Check(Place, RoomCopy).Element().Int(1).Set(Room),
        ["a copy further on in the span"] = static code => code.Get(Span).Int(1).Call(Add).Set(SpanCopy).Check().Element(SpanCopy),
        ["a copy of less than the length"] = static code => code.Get(Room).Int(1).Op(CilOperation.Subtract).Set(RoomCopy).Check(Place, RoomCopy).Element(),
        ["a place whose address is taken"] = static code => Checked(code).Of(Place).Drop(),
        ["a length whose address is taken"] = static code => Checked(code).Of(Room).Drop(),
        ["a span whose address is taken"] = static code => Checked(code).Of(Span).Drop(),
        ["a place that is no int"] = static code => code.Check(Whole).Element(Span, Whole),
        ["a native int that holds the place"] = static code => code.Get(Place).Set(Whole).Check().Element(Span, Whole),
        ["a length that is no int"] = static code => code.Check(Place, Whole).Element(),
        ["a place widened with its sign"] = static code => code.Check().Get(Span).Get(Place).Op(CilOperation.ConvertNativeInt).Call(AddNative).Drop(),
        ["a place that is not widened"] = static code => code.Check().Get(Span).Get(Place).Call(Add).Drop(),
        ["a place in an argument's span"] = static code => code.Check().Argument(0).Get(Place).Op(CilOperation.ConvertNativeUInt).Call(AddNative).Drop(),
        ["a place that holds a constant by then"] = static code => code.Check().Int(8).Set(PlaceCopy).Element(Span, PlaceCopy),
        ["a constant place"] = static code => code.Check().Get(Span).Int(1).Op(CilOperation.ConvertNativeUInt).Call(AddNative).Drop(),
        ["a comparison of what lay on the stack ahead of the loop"] = static code => code
            .Branch(CilOperation.BranchIfGreaterThanOrEqualUnsigned, "rare").Element(),
        ["a comparison with what lay on the stack ahead of the loop"] = static code => code.Get(Room)
            .Branch(CilOperation.BranchIfGreaterThanOrEqualUnsigned, "rare").Element(),
        ["another call"] = static code => code.Check().Get(Span).Get(Place).Op(CilOperation.ConvertNativeUInt).Call(Other).Drop(),
    };
}
