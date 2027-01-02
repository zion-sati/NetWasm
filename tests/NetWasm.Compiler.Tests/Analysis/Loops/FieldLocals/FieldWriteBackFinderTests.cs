// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals;

using static FieldLocalsKit;

public sealed class FieldWriteBackFinderTests
{
    public static TheoryData<string> Shapes() => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Shapes))]
    public void FindsWhereTheFieldIsNeededInMemory(string shape)
    {
        var (write, expected) = Cases[shape];
        var (method, loop) = Last(Body(code => write(code).Int(0).Return()));

        Assert.Equal(expected, Find(method, loop));
    }

    // A handler may read the struct after a throw, wherever the field was stored.
    [Fact]
    public void AMethodWithAHandlerWritesEveryStore()
    {
        var (method, loop) = Last(Body(static code => code.Loop(2, Bump).Op(CilOperation.Nop).Branch(CilOperation.Leave, "end").Drop()
            .Branch(CilOperation.Leave, "end").Label("end").Int(0).Return(), new CilExceptionRegion(CilExceptionRegionKind.Catch, 16, 2, 18, 2, Caught, null)));

        Assert.Equal("every store", Find(method, loop));
    }

    [Fact]
    public void AnObjectGetsEveryStoreAsItComes()
    {
        var (method, loop) = LastOfObjects(ObjectBody(static code => code.New(Make).Set(6)
            .Loop(2, static inner => inner.Get(6).Get(6).Read(Stock).Int(1).Op(CilOperation.Add).Write(Stock)).Int(0).Return()));

        Assert.Equal("every store", Find(method, loop));
    }

    // A struct's field would wait for the loop's end here.
    [Fact]
    public void AnObjectGetsTheStoresOfAnArmAsTheyCome()
    {
        var (method, loop) = LastOfObjects(ObjectBody(static code => code.New(Make).Set(6).Loop(2, static inner => inner
            .Maybe(static arm => arm.Get(6).Get(6).Read(Stock).Int(1).Op(CilOperation.Add).Write(Stock))).Int(0).Return()));

        Assert.Equal("every store", Find(method, loop));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var (method, loop) = Last(Body(static code => code.Loop(2, Bump).Int(0).Return()));
        var field = Field(method, loop);

        Assert.Throws<ArgumentNullException>(() => new FieldWriteBackFinder(null!));
        Assert.Throws<ArgumentNullException>(() => new FieldWriteBackFinder(Paths).Find(null!, loop, field, [], []));
        Assert.Throws<ArgumentNullException>(() => new FieldWriteBackFinder(Paths).Find(method, loop, null!, [], []));
        Assert.Throws<ArgumentNullException>(() => new FieldWriteBackFinder(Paths).Find(method, loop, field, [], null!));
    }

    private static string Find(LoopFieldMethod method, RoslynLoop loop)
    {
        var skippable = new SkippableLoopInstructionFinder(new LoopExitFinder()).Find(method.Layout, method.Handlers, loop);
        var held = Held(method, loop);
        return new FieldWriteBackFinder(Paths).Find(method, loop, held[0], held, skippable) is { } places
            ? places.IsEmpty ? "the end" : $"the end and {string.Join(' ', places)}"
            : "every store";
    }

    private static LoopField Field(LoopFieldMethod method, RoslynLoop loop) => Held(method, loop)[0];

    private static ImmutableArray<LoopField> Held(LoopFieldMethod method, RoslynLoop loop) =>
        new LoopFieldFinder(Paths, new AccessedFieldReader(Fields), new RareLoopInstructionFinder(new SkippableLoopInstructionFinder(new LoopExitFinder())),
            new CaughtInstructionFinder(), new EveryStore()).Find(method, loop);

    // count++, in instructions 3 to 8 where it starts the loop.
    private static CilBuilder Bump(CilBuilder code) => code.Of(0).Of(0).Read(Count).Int(1).Op(CilOperation.Add).Write(Count);

    private static readonly Dictionary<string, (Func<CilBuilder, CilBuilder> Write, string Expected)> Cases = new()
    {
        ["nothing else uses it"] = (static code => code.Loop(2, Bump), "the end"),
        ["a call on an arm"] = (static code => code.Loop(2, static inner => Bump(inner).Maybe(static arm => arm.Of(0).Call(Harmless))),
            "the end and 12"),
        ["the struct read on an arm"] = (static code => code.Loop(2, static inner => Bump(inner).Maybe(static arm => arm.Get(0).Drop())),
            "the end and 11"),
        ["a volatile read on an arm"] = (static code => code.Loop(2, static inner => Bump(inner)
            .Maybe(static arm => arm.Of(0).Op(CilOperation.Volatile).Read(Count).Drop())), "the end and 12"),
        ["another field read on every iteration"] = (static code => code.Loop(2, static inner => Bump(inner).Of(0).Read(Wide).Drop()), "the end"),
        ["another local read on every iteration"] = (static code => code.Loop(2, static inner => Bump(inner).Get(1).Drop()), "the end"),
        ["the struct read on every iteration"] = (static code => code.Loop(2, static inner => Bump(inner).Get(0).Drop()), "every store"),
        ["another local's field read on every iteration"] = (static code => code.Loop(2, static inner => Bump(inner).Of(1).Read(Wide).Drop()),
            "the end"),
        ["fields apart held as well"] = (static code => code.Loop(2, static inner => inner.Of(0).Read(Count).Drop().Of(0).Read(Wide).Drop()
            .Of(1).Read(Count).Drop().Maybe(static arm => arm.Of(0).Int(1).Write(Count))), "the end"),
        // The other field takes its value from memory again right after the store.
        ["a field over the same bytes held as well"] = (static code => code.Loop(2, static inner => inner.Of(4).Read(Low).Drop()
            .Maybe(static arm => arm.Of(4).Int(1).Write(Low)).Maybe(static arm => arm.Of(4).Read(High).Drop())), "every store"),
        ["a branch back ahead of the loop"] = (static code => code.Label("top").Loop(2, static inner => Bump(inner).Argument(0)
            .Branch(CilOperation.BranchIfTrue, "top")), "every store"),
        ["never stored"] = (static code => code.Loop(2, static inner => inner.Of(0).Read(Count).Drop()), "every store"),
        ["a reference"] = (static code => code.Loop(2, static inner => inner.Of(0).Read(Item).Drop().Of(0).Op(CilOperation.LoadNull).Write(Item)),
            "every store"),
        ["a branch out of the loop"] = (static code => code.Loop(2, static inner => Bump(inner).Argument(0)
            .Branch(CilOperation.BranchIfTrue, "out")).Label("out"), "every store"),
    };

    private sealed class EveryStore : IFieldWriteBackFinder
    {
        public ImmutableArray<int>? Find(LoopFieldMethod method, RoslynLoop loop, LoopField field, ImmutableArray<LoopField> held, bool[] skippable) => null;
    }
}
