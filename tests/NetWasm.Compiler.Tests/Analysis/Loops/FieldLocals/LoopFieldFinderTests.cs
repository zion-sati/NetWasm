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

public sealed class LoopFieldFinderTests
{
    public static TheoryData<string> Shapes() => [.. Cases.Keys];

    // The loop's jump is instruction 2, so its body starts at 3.
    [Theory]
    [MemberData(nameof(Shapes))]
    public void FindsTheFieldsALoopCanKeepInLocals(string shape)
    {
        var (write, expected) = Cases[shape];
        var (method, loop) = Last(Body(code => write(code).Int(0).Return()));

        var fields = Finder(new Answers(null)).Find(method, loop);

        Assert.Equal(expected, string.Join(", ", fields.Select(static field => $"{field.Variable}.{Render(field.Path)} reads {string.Join(' ', field.Reads)}" +
            (field.Stores.IsEmpty ? "" : $" stores {string.Join(' ', field.Stores)}") +
            (field.Reloads.IsEmpty ? "" : $" reloads {string.Join(' ', field.Reloads)}"))));
    }

    [Theory]
    [MemberData(nameof(ObjectShapes))]
    public void FindsTheFieldsOfAnObjectNoOneElseHas(string shape)
    {
        var (write, expected) = Objects[shape];
        var (method, loop) = LastOfObjects(ObjectBody(code => write(code).Int(0).Return()));

        var fields = Finder(new Answers(null)).Find(method, loop);

        Assert.Equal(expected, string.Join(", ", fields.Select(static field => $"{field.Variable}.{Render(field.Path)} " +
            $"{field.Reads.Length} {field.Stores.Length} {field.Reloads.Length}")));
    }

    public static TheoryData<string> ObjectShapes() => [.. Objects.Keys];

    [Fact]
    public void ALoopKeepsAFewFieldsOnly()
    {
        var (method, loop) = Last(Body(static code => code.Loop(2, static inner =>
        {
            foreach (var local in (int[])[0, 1])
            {
                inner.Of(local).Read(Count).Drop().Of(local).Read(Wide).Drop().Of(local).Read(Small).Drop().Of(local).Read(Item).Drop()
                    .Of(local).Inner(Segment).Read(Start).Drop();
            }
            return inner;
        }).Int(0).Return()));

        Assert.Equal(LoopFieldFinder.MaximumFields, Finder(new Answers(null)).Find(method, loop).Length);
    }

    [Fact]
    public void AFieldCarriesTheWriteBacksFoundForIt()
    {
        var (method, loop) = Last(Body(static code => code.Loop(2, static inner => inner.Of(0).Read(Count).Drop()).Int(0).Return()));

        Assert.Equal([7, 8], Finder(new Answers([7, 8])).Find(method, loop).Single().WriteBacks!.Value);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var caught = new CaughtInstructionFinder();
        var (accessed, rare, answers) = (new AccessedFieldReader(Fields), new RareLoopInstructionFinder(new SkippableLoopInstructionFinder(new LoopExitFinder())), new Answers(null));

        Assert.Throws<ArgumentNullException>(() => new LoopFieldFinder(null!, accessed, rare, caught, answers));
        Assert.Throws<ArgumentNullException>(() => new LoopFieldFinder(Paths, null!, rare, caught, answers));
        Assert.Throws<ArgumentNullException>(() => new LoopFieldFinder(Paths, accessed, null!, caught, answers));
        Assert.Throws<ArgumentNullException>(() => new LoopFieldFinder(Paths, accessed, rare, null!, answers));
        Assert.Throws<ArgumentNullException>(() => new LoopFieldFinder(Paths, accessed, rare, caught, null!));
        Assert.Throws<ArgumentNullException>(() => Finder(answers).Find(null!, default));
    }

    // The call on the arm, instruction 13, may change both fields.
    [Theory]
    [InlineData(13, 0)]
    [InlineData(12, 2)]
    public void AFieldAThrowMayChangeUnseenStaysInMemory(int thrower, int fields)
    {
        var (method, loop) = Last(Body(static code => code
            .Loop(2, static inner => MoveWide(ReadCount(inner)).Maybe(static arm => arm.Of(0).Call(Harmless))).Int(0).Return()));

        Assert.Equal(fields, Finder(new Answers(null), new Throws(thrower)).Find(method, loop).Length);
    }

    // An iteration of the outer loop can go by without the inner one, whose own iterations each make the call.
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 2)]
    public void AFieldThatEachIterationOfAnInnerLoopChangesStaysInMemory(bool onAnArm, int expected)
    {
        var (method, _) = Last(Body(code => code.Loop(3, outer => MoveWide(ReadCount(outer)).Loop(2, inner => onAnArm
            ? inner.Maybe(static arm => arm.Of(0).Call(Harmless))
            : inner.Of(0).Call(Harmless))).Int(0).Return()));

        Assert.Equal(expected, Finder(new Answers(null)).Find(method, method.Loops.MinBy(static loop => loop.Jump)).Length);
    }

    private static LoopFieldFinder Finder(IFieldWriteBackFinder writeBacks, ICaughtInstructionFinder? caught = null) =>
        new(Paths, new AccessedFieldReader(Fields), new RareLoopInstructionFinder(new SkippableLoopInstructionFinder(new LoopExitFinder())),
            caught ?? new CaughtInstructionFinder(), writeBacks);

    private static CilBuilder ReadCount(CilBuilder code) => code.Of(0).Read(Count).Drop();

    private static CilBuilder MoveWide(CilBuilder code, int local = 0) => code.Of(local).Of(local).Read(Wide).Write(Wide);

    private static readonly Dictionary<string, (Func<CilBuilder, CilBuilder> Write, string Expected)> Cases = new()
    {
        ["a field read"] = (static code => code.Loop(2, ReadCount), "0.count reads 4"),
        ["an inner field read"] = (static code => code.Loop(2, static inner => inner.Of(0).Inner(Segment).Read(Length).Drop()),
            "0.segment.length reads 5"),
        ["fields of two locals"] = (static code => code.Loop(2, static inner => ReadCount(inner).Of(1).Read(Count).Drop()),
            "0.count reads 4, 1.count reads 7"),
        ["a field stored on every iteration"] = (static code => code.Loop(2, static inner => ReadCount(ReadCount(inner).Of(0).Get(3).Write(Count))),
            "0.count reads 4 10 stores 8"),
        ["another field stored"] = (static code => code.Loop(2, static inner => ReadCount(inner).Of(0).Get(5).Write(Wide)), "0.count reads 4"),
        ["another local's field stored"] = (static code => code.Loop(2, static inner => ReadCount(inner).Of(1).Get(3).Write(Count)),
            "0.count reads 4"),
        ["another local's address stored"] = (static code => code.Loop(2, static inner => ReadCount(inner).Of(0).Of(1).Write(Reference)),
            "0.count reads 4"),
        ["a narrow field stored on an arm"] = (static code => code.Loop(2, static inner => MoveWide(inner.Of(0).Read(Small).Drop())
            .Maybe(static arm => arm.Of(0).Get(3).Write(Small))), "0.small reads 4 reloads 14, 0.wide reads 8 stores 9"),
        ["a narrow field stored on every iteration"] = (static code => code.Loop(2, static inner => inner.Of(0).Read(Small).Drop()
            .Of(0).Get(3).Write(Small)), ""),
        ["a value of another kind stored on an arm"] = (static code => code.Loop(2, static inner => MoveWide(inner.Of(0).Read(Native).Drop())
            .Maybe(static arm => arm.Of(0).Get(3).Write(Native))), "0.native reads 4 reloads 14, 0.wide reads 8 stores 9"),
        ["a volatile store on an arm"] = (static code => code.Loop(2, static inner => MoveWide(ReadCount(inner))
            .Maybe(static arm => arm.Of(0).Get(3).Op(CilOperation.Volatile).Write(Count))), "0.count reads 4 reloads 15, 0.wide reads 8 stores 9"),
        ["a call on an arm"] = (static code => code.Loop(2, static inner => MoveWide(ReadCount(inner)).Maybe(static arm => arm.Of(0).Call(Harmless))),
            "0.count reads 4 reloads 13, 0.wide reads 8 stores 9 reloads 13"),
        ["a call on an arm of a loop that only reads"] =
            (static code => code.Loop(2, static inner => ReadCount(inner).Maybe(static arm => arm.Of(0).Call(Harmless))), ""),
        ["a call on an arm of a loop that stores to another local"] = (static code => code.Loop(2, static inner => MoveWide(ReadCount(inner), 1)
            .Maybe(static arm => arm.Of(0).Call(Harmless))), "1.wide reads 8 stores 9"),
        ["a call on another local"] = (static code => code.Loop(2, static inner => ReadCount(inner).Of(1).Call(Harmless)), "0.count reads 4"),
        ["a call on another field"] = (static code => code.Loop(2, static inner => ReadCount(inner).Of(0).Inner(Segment).Call(Harmless)),
            "0.count reads 4"),
        ["a call on another field that is done with an address it stored"] = (static code => code.Loop(2, static inner =>
            MoveWide(ReadCount(inner)).Maybe(static arm => arm.Of(0).Inner(Segment).Call(Grower))), "0.count reads 4 reloads 14, 0.wide reads 8 stores 9 reloads 14"),
        ["a call that is done with an address it stored, ahead of the loop"] = (static code => code.Of(0).Call(Grower).Loop(2, ReadCount),
            "0.count reads 6"),
        ["a call on every iteration"] = (static code => code.Loop(2, static inner => ReadCount(inner).Of(0).Call(Harmless)), ""),
        ["the struct stored on an arm"] = (static code => code.Loop(2, static inner => MoveWide(ReadCount(inner)).Maybe(static arm => arm.Get(1).Set(0))),
            "0.count reads 4 reloads 13, 0.wide reads 8 stores 9 reloads 13"),
        ["the struct cleared on an arm"] = (static code => code.Loop(2, static inner => MoveWide(ReadCount(inner))
            .Maybe(static arm => arm.Of(0).Op(CilOperation.InitializeObject, StructType))), "0.count reads 4 reloads 13, 0.wide reads 8 stores 9 reloads 13"),
        ["an address kept ahead of the loop"] = (static code => code.Of(0).Call(Keeper).Loop(2, ReadCount), ""),
        ["another field's address kept ahead of the loop"] =
            (static code => code.Of(0).Inner(Wide).Call(Keeper).Loop(2, ReadCount), ""),
        ["an address kept in the loop"] = (static code => code.Loop(2, static inner => ReadCount(inner).Maybe(static arm => arm.Of(0).Call(Keeper))),
            ""),
        ["an address kept after the loop"] = (static code => code.Loop(2, ReadCount).Of(0).Call(Keeper), "0.count reads 4"),
        ["an address kept after the loop in one around it"] = (static code => code.Loop(3, static outer => outer.Loop(2, ReadCount)
            .Of(0).Call(Keeper)), ""),
        ["a volatile read"] = (static code => code.Loop(2, static inner => inner.Of(0).Op(CilOperation.Volatile).Read(Count).Drop()), ""),
        ["a field that is a struct"] = (static code => code.Loop(2, static inner => inner.Of(0).Read(Segment).Drop()), ""),
        ["a field of a copy of the struct"] = (static code => code.Loop(2, static inner => ReadCount(inner).Get(1).Read(Count).Drop()),
            "0.count reads 4"),
    };

    // stock++ and a read of goods, and what an arm does with the object. Reads, stores and reloads of each field.
    private static CilBuilder Add(CilBuilder code) => code.Get(6).Get(6).Read(Stock).Int(1).Op(CilOperation.Add).Write(Stock).Get(6).Read(Goods).Drop();

    private static readonly Dictionary<string, (Func<CilBuilder, CilBuilder> Write, string Expected)> Objects = new()
    {
        ["alone"] = (static code => code.New(Make).Set(6).Loop(2, Add), "6.stock 1 1 0, 6.goods 1 0 0"),
        ["a call on an arm"] = (static code => code.New(Make).Set(6).Loop(2, static inner => Add(inner).Maybe(static arm => arm.Get(6).Call(Fill))),
            "6.stock 1 1 1, 6.goods 1 0 1"),
        ["a struct in the object"] = (static code => code.New(Make).Set(6).Loop(2, static inner => inner.Get(6).Inner(Part).Read(Length).Drop()),
            "6.part.length 1 0 0"),
        ["stored away ahead of the loop"] = (static code => code.New(Make).Set(6).Get(6).Call(Stash).Loop(2, Add), ""),
        ["stored away in the loop"] = (static code => code.New(Make).Set(6).Loop(2, static inner => Add(inner)
            .Maybe(static arm => arm.Get(6).Call(Stash))), ""),
        ["copied to another local ahead of the loop"] = (static code => code.New(Make).Set(6).Get(6).Set(7).Loop(2, Add), ""),
        ["stored away after the loop"] = (static code => code.New(Make).Set(6).Loop(2, Add).Get(6).Call(Stash), "6.stock 1 1 0, 6.goods 1 0 0"),
        ["made on an arm"] = (static code => code.Maybe(static arm => arm.New(Make).Set(6)).Loop(2, Add), ""),
        ["another object"] = (static code => code.New(Make).Set(6).New(Make).Set(7).Loop(2, static inner => Add(inner).Get(7).Call(Fill)),
            "6.stock 1 1 0, 6.goods 1 0 0"),
        ["an object someone else made"] = (static code => code.Op(CilOperation.LoadNull).Set(6).New(Make).Set(7)
            .Loop(2, static inner => Add(inner).Get(7).Read(Stock).Drop()), "7.stock 1 0 0"),
    };

    private sealed class Throws(int instruction) : ICaughtInstructionFinder
    {
        public bool[] Find(CilMethodBody body, RoslynLoop loop) =>
            [.. Enumerable.Range(loop.Jump + 1, loop.End - loop.Jump).Select(index => index == instruction)];
    }

    private sealed class Answers(ImmutableArray<int>? answer) : IFieldWriteBackFinder
    {
        public ImmutableArray<int>? Find(LoopFieldMethod method, RoslynLoop loop, LoopField field, ImmutableArray<LoopField> held, bool[] skippable) => answer;
    }
}
