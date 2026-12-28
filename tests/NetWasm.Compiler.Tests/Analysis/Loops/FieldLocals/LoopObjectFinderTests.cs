// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals;

using static FieldLocalsKit;

public sealed class LoopObjectFinderTests
{
    public static TheoryData<string> Shapes() => [.. Cases.Keys];

    // The loops are numbered in the order of their jumps.
    [Theory]
    [MemberData(nameof(Shapes))]
    public void FindsTheObjectsNoOneElseHasAndTheLoopsTheyAreMadeAheadOf(string shape)
    {
        var (write, expected) = Cases[shape];
        var body = ObjectBody(code => write(code).Int(0).Return());
        var (layout, loops) = Loops(body);

        var objects = Objects.Find(body, layout, loops);

        Assert.All(objects, static item => Assert.Equal(Basket, item.Type));
        Assert.Equal(expected, string.Join(", ", objects.Select(item => $"{item.Local}: {string.Join(' ', item.Loops.Select(loop => loops.ToList().IndexOf(loop)))}")));
    }

    // The handler comes from anywhere in the block, also from ahead of the store.
    [Fact]
    public void AnObjectMadeInAProtectedBlockMayBeMissingInItsHandler()
    {
        var body = ObjectBody(static code => ReadIn(code.New(Make).Set(6), 2).Branch(CilOperation.Leave, "end")
            .Drop().Loop(3, static inner => inner.Get(6).Read(Stock).Drop()).Branch(CilOperation.Leave, "end").Label("end").Int(0).Return());
        var handler = body.Instructions.First(static instruction => instruction.Operation == CilOperation.Leave).Offset + 1;
        var end = body.Instructions.Last(static instruction => instruction.Operation == CilOperation.Leave).Offset + 1;
        body = body with { ExceptionRegions = [new(CilExceptionRegionKind.Catch, 0, handler, handler, end - handler, Caught, null)] };
        var (layout, loops) = Loops(body);

        Assert.Equal([loops[0]], Assert.Single(Objects.Find(body, layout, loops)).Loops);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var (calls, callees, dominance) = (new Calls(), Keepers(Callees), new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()));
        var body = Body(static code => code.Int(0).Return());
        var (layout, _) = Loops(body);

        Assert.Throws<ArgumentNullException>(() => new LoopObjectFinder(null!, callees, Graphs, dominance));
        Assert.Throws<ArgumentNullException>(() => new LoopObjectFinder(calls, null!, Graphs, dominance));
        Assert.Throws<ArgumentNullException>(() => new LoopObjectFinder(calls, callees, null!, dominance));
        Assert.Throws<ArgumentNullException>(() => new LoopObjectFinder(calls, callees, Graphs, null!));
        Assert.Throws<ArgumentNullException>(() => Objects.Find(null!, layout, []));
        Assert.Throws<ArgumentNullException>(() => Objects.Find(body, null!, []));
        Assert.Throws<ArgumentNullException>(() => Objects.Find(body, layout, null!));
    }

    private static (MethodBranchLayout Layout, IReadOnlyList<RoslynLoop> Loops) Loops(CilMethodBody body)
    {
        var layout = new MethodBranchLayoutReader(new NonFallthroughEntryFinder()).Read(body);
        return (layout, [.. new RoslynLoopFinder().Find(layout).OrderBy(static loop => loop.Jump)]);
    }

    private static CilBuilder ReadIn(CilBuilder code, int counter = 2) => code.Loop(counter, static inner => inner.Get(6).Read(Stock).Drop());

    private static readonly Dictionary<string, (Func<CilBuilder, CilBuilder> Write, string Expected)> Cases = new()
    {
        ["made ahead of the loop"] = (static code => ReadIn(code.New(Make).Set(6)), "6: 0"),
        ["no-ops between"] = (static code => ReadIn(code.New(Make).Op(CilOperation.Nop).Op(CilOperation.Nop).Set(6)), "6: 0"),
        ["two objects"] = (static code => code.New(Make).Set(6).New(Make).Set(7)
            .Loop(2, static inner => inner.Get(6).Read(Stock).Drop().Get(7).Read(Stock).Drop()), "6: 0, 7: 0"),
        ["a constructor that stores the object away"] = (static code => ReadIn(code.New(Register).Set(6)), ""),
        ["another instruction between"] = (static code => ReadIn(code.New(Make).Op(CilOperation.Duplicate).Drop().Set(6)), ""),
        ["an object from another local, after a call"] = (static code => ReadIn(code.Get(7).Op(CilOperation.Duplicate).Call(Fill).Set(6)), ""),
        ["another way to the store"] = (static code => ReadIn(code.Op(CilOperation.LoadNull).Argument(0).Branch(CilOperation.BranchIfTrue, "store")
            .Drop().New(Make).Label("store").Set(6)), ""),
        ["another way to a no-op between"] = (static code => ReadIn(code.Op(CilOperation.LoadNull).Argument(0)
            .Branch(CilOperation.BranchIfTrue, "store").Drop().New(Make).Label("store").Op(CilOperation.Nop).Set(6)), ""),
        ["nothing ahead of the store"] = (static code => ReadIn(code.Op(CilOperation.Nop).Set(6)), ""),
        ["a constructor nobody knows"] = (static code => ReadIn(code.Op(CilOperation.NewObject).Set(6)), ""),
        ["stored twice"] = (static code => ReadIn(code.New(Make).Set(6)).New(Make).Set(6), ""),
        ["the local's address taken"] = (static code => ReadIn(code.New(Make).Set(6)).Of(6).Drop(), ""),
        ["a loop nothing reaches"] = (static code => ReadIn(code.New(Make).Set(6).Branch(CilOperation.Branch, "end")).Label("end"), "6: "),
        ["made on an arm"] = (static code => ReadIn(code.Maybe(static arm => arm.New(Make).Set(6))), "6: "),
        ["made in a loop around"] = (static code => code.Loop(3, static outer => ReadIn(outer.New(Make).Set(6))), "6: 1"),
        ["read by a loop ahead of it and one after"] = (static code => ReadIn(ReadIn(code).New(Make).Set(6), 3), "6: 1"),
        ["read outside the loop"] = (static code => code.New(Make).Set(6).Get(6).Read(Stock).Drop().Loop(2, static inner => inner.Op(CilOperation.Nop)), ""),
        ["only passed in the loop"] = (static code => code.New(Make).Set(6).Loop(2, static inner => inner.Get(6).Call(Fill)), ""),
        ["a field of a struct's copy"] = (static code => code.New(Make).Set(6).Loop(2, static inner => inner.Get(0).Read(Count).Drop()), ""),
    };
}
