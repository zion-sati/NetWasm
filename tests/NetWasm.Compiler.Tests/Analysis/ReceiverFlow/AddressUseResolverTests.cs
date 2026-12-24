// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

// A view of a struct as data counts only where its address is used other than as a typed move's or a clear's side, and
// memory read or written as another type, or moved between types, is a re-typing.
public sealed class AddressUseResolverTests
{
    private static readonly AddressUseResolver Resolver = new(new AddressMemoryFinder());
    private static readonly AssemblyIdentity Assembly = new("Flow");
    private static readonly CliTypeIdentity Frame = CliTypeIdentity.Named(Assembly, "Fixtures", "Frame", true);
    private static readonly CliTypeIdentity Other = CliTypeIdentity.Named(Assembly, "Fixtures", "Other", true);
    private static readonly CliTypeIdentity Byte = CliTypeIdentity.Primitive("byte", CliValueKind.I4, isValueType: true);
    private static readonly CliTypeIdentity String = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity Object = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);
    private static readonly AddressMemory Frames = new(Frame);
    private static readonly AddressMemory Others = new(Other);
    private static readonly AddressMemory Bytes = new(Byte);
    private static readonly AddressMemory StringLocal = new(String, new FlowNodeKey(FlowNodeKind.Local, "M", 0));

    [Fact]
    public void NothingNamedResolvesToNothing()
    {
        var uses = new AddressUses();
        uses.Used([]);
        uses.Accessed([], Frame, write: false);

        var (views, retypings) = Resolver.Resolve(uses);

        Assert.Empty(views);
        Assert.Empty(retypings);
    }

    [Fact]
    public void RejectsAMissingFinderAndUses()
    {
        Assert.Throws<ArgumentNullException>("memories", () => new AddressUseResolver(null!));
        Assert.Throws<ArgumentNullException>("uses", () => Resolver.Resolve(null!));
    }

    // Two views of one struct's memory moved between, through locals and a join, view nothing.
    [Fact]
    public void ATypedMoveOfViewsThroughVariablesViewsNothing()
    {
        var uses = new AddressUses();
        var destination = uses.View(Frame, Of(Frames));
        var source = uses.View(Frame, Of(Frames));
        var local = new AddressVariable(AddressVariableKind.Local, 0);
        var join = new AddressVariable(AddressVariableKind.Join, 2, 1);
        uses.Store(local, destination);
        uses.Store(join, uses.Load(local));
        uses.Moved(uses.Load(join), source);

        var (views, retypings) = Resolver.Resolve(uses);

        Assert.Empty(views);
        Assert.Empty(retypings);
    }

    // A view used both as a move's side and otherwise counts; so does a view whose variable loops back to itself.
    [Fact]
    public void AViewUsedOtherwiseCountsThroughItsVariables()
    {
        var uses = new AddressUses();
        var view = uses.View(Frame, Of(Frames));
        var local = new AddressVariable(AddressVariableKind.Local, 0);
        uses.Store(local, view);
        uses.Store(local, uses.Load(local));
        uses.Moved(uses.Load(local), uses.View(Frame, Of(Frames)));
        uses.Used(uses.Load(local));

        Assert.Equal([Frame], Resolver.Resolve(uses).Views);
    }

    // A move between memory of two types, or from memory the body does not name, views both sides and re-types each.
    [Fact]
    public void AMoveBetweenTypesOrFromUnknownMemoryRetypesBothSides()
    {
        var uses = new AddressUses();
        uses.Moved(uses.View(Frame, Of(Frames)), uses.View(Other, Of(Others)));
        var unknown = new AddressVariable(AddressVariableKind.Parameter, 1);
        uses.Store(unknown, []);
        uses.Moved(Of(Others), uses.Load(unknown));

        var (views, retypings) = Resolver.Resolve(uses);

        Assert.Equal([Frame, Other], views);
        Assert.Equal([
            new MemoryRetyping(Others, null, Write: false, Block: true),
            new MemoryRetyping(Frames, null, Write: true, Block: true),
            new MemoryRetyping(Others, null, Write: true, Block: true),
        ], retypings);
    }

    // Memory accessed as its own type, a reference location as another reference type, or a number as another number,
    // is no re-typing; as another type, or through the data references location, it is one, once.
    [Fact]
    public void AnAccessAsAnotherTypeOrThroughDataRetypes()
    {
        var uses = new AddressUses();
        uses.Accessed(Of(Frames), Frame, write: false);
        uses.Accessed(Of(StringLocal), Object, write: true);
        uses.Accessed(Of(Frames), Byte, write: true);
        uses.Accessed(Of(Frames), Byte, write: true);
        uses.Accessed(Of(StringLocal), String, write: false, throughData: true);
        uses.Accessed(Of(Bytes), CliTypeIdentity.FromStackKind(CliValueKind.I4), write: true);

        Assert.Equal([
            new MemoryRetyping(Frames, Byte, Write: true),
            new MemoryRetyping(StringLocal, String, Write: false),
        ], Resolver.Resolve(uses).Retypings);
    }

    // An address leaving the body as its own type re-types nothing; as another type it is accessed as that type both
    // ways, and as a pointer or a number it is a block both ways. Either way its view counts.
    [Fact]
    public void AnEscapedAddressIsAccessedAsItsDestinationsType()
    {
        var uses = new AddressUses();
        uses.Escaped(Of(Frames), Frame);
        uses.Escaped(uses.View(Frame, Of(Frames)), Byte);
        uses.Escaped(Of(Others), null);
        uses.Escaped([], null);

        var (views, retypings) = Resolver.Resolve(uses);

        Assert.Equal([Frame], views);
        Assert.Equal([
            new MemoryRetyping(Frames, Byte, Write: false),
            new MemoryRetyping(Frames, Byte, Write: true),
            new MemoryRetyping(Others, null, Write: false, Block: true),
            new MemoryRetyping(Others, null, Write: true, Block: true),
        ], retypings);
    }

    // A variable read before what it reads is resolved still gets that variable's memories, and an unknown one stays
    // unknown; data moved as a block moves no reference.
    [Fact]
    public void AVariableResolvedLateReachesItsReadersAndDataBlocksAreNone()
    {
        var uses = new AddressUses();
        var reader = new AddressVariable(AddressVariableKind.Local, 0);
        var source = new AddressVariable(AddressVariableKind.Local, 1);
        var unknown = new AddressVariable(AddressVariableKind.Local, 2);
        uses.Store(reader, Of(Frames));
        uses.Store(reader, uses.Load(source));
        uses.Store(source, Of(Others));
        uses.Store(unknown, []);
        uses.Store(unknown, uses.Load(source));
        uses.Moved(uses.Load(reader), Of(Bytes));
        uses.Moved(uses.Load(unknown), Of(Bytes));

        Assert.Equal([
            new MemoryRetyping(Frames, null, Write: true, Block: true),
            new MemoryRetyping(Others, null, Write: true, Block: true),
        ], Resolver.Resolve(uses).Retypings);
    }

    // A pointer used as a struct's address views it where it may point into other memory, and views a struct it does
    // point into; one that points only into the struct's own memory, or into none, views nothing.
    [Fact]
    public void APointerUsedAsAStructsAddressViewsItWhereItMayPointElsewhere()
    {
        var own = new AddressUses();
        own.ViewedAs(Of(Frames), Frame);
        own.ViewedAs([AddressOrigin.Constant.Instance], Frame);
        var bytes = new AddressUses();
        bytes.ViewedAs(Of(Bytes), Frame);
        var other = new AddressUses();
        other.ViewedAs(Of(Others), Frame);
        var unknown = new AddressUses();
        unknown.ViewedAs([], Other);

        Assert.Empty(Resolver.Resolve(own).Views);
        Assert.Equal([Frame], Resolver.Resolve(bytes).Views);
        Assert.Equal([Frame, Other], Resolver.Resolve(other).Views);
        Assert.Equal([Other], Resolver.Resolve(unknown).Views);
    }

    // An address offset by whole values of its memory's type stays on their boundaries: a move of it is typed. Offset by
    // bytes or by another type's values, directly or through a variable, it is misaligned: a move of it, an access
    // through it and its escape as its own type move its memory's references as bytes, and a pointer view of it views
    // the struct. A view's address offset and then used makes the view count, and the offset is no view.
    [Fact]
    public void AnAddressOffBoundariesMovesItsMemoryAsBytes()
    {
        var aligned = new AddressUses();
        aligned.Moved(Of(Frames), aligned.Offset(Frame, Of(Frames)));
        var shifted = new AddressUses();
        var local = new AddressVariable(AddressVariableKind.Local, 0);
        shifted.Store(local, shifted.Offset(null, Of(Frames)));
        shifted.Moved(Of(Frames), shifted.Load(local));
        var accessed = new AddressUses();
        accessed.Accessed(accessed.Offset(Byte, Of(Frames)), Frame, write: false);
        accessed.Escaped(accessed.Offset(null, Of(Others)), Other);
        accessed.ViewedAs(accessed.Offset(null, Of(Frames)), Frame);
        var viewed = new AddressUses();
        viewed.Used(viewed.Offset(Byte, viewed.View(Frame, Of(Frames))));

        var (alignedViews, alignedRetypings) = Resolver.Resolve(aligned);
        Assert.Empty(alignedViews);
        Assert.Empty(alignedRetypings);
        Assert.Equal([
            new MemoryRetyping(Frames, null, Write: false, Block: true),
            new MemoryRetyping(Frames, null, Write: true, Block: true),
        ], Resolver.Resolve(shifted).Retypings);
        var (views, retypings) = Resolver.Resolve(accessed);
        Assert.Equal([Frame], views);
        Assert.Equal([
            new MemoryRetyping(Frames, Frame, Write: false, Block: true),
            new MemoryRetyping(Others, Other, Write: false, Block: true),
            new MemoryRetyping(Others, Other, Write: true, Block: true),
        ], retypings);
        Assert.Equal([Frame], Resolver.Resolve(viewed).Views);
    }

    // Past the bound, a variable points anywhere: a move with it is not typed.
    [Fact]
    public void AVariableOfTooManyMemoriesPointsAnywhere()
    {
        var uses = new AddressUses();
        var local = new AddressVariable(AddressVariableKind.Local, 0);
        var copy = new AddressVariable(AddressVariableKind.Local, 1);
        for (var index = 0; index <= AddressMemoryFinder.MaximumMemories; index++)
            uses.Store(local, Of(new AddressMemory(Frame, new FlowNodeKey(FlowNodeKind.Local, "M", index))));
        uses.Store(local, Of(new AddressMemory(Frame, new FlowNodeKey(FlowNodeKind.Local, "M", 0))));
        uses.Store(copy, uses.Load(local));
        uses.Moved(uses.Load(copy), uses.View(Frame, Of(Frames)));

        Assert.Equal([Frame], Resolver.Resolve(uses).Views);
    }

    private static ImmutableArray<AddressOrigin> Of(AddressMemory memory) => [new AddressOrigin.Memory(memory)];
}
