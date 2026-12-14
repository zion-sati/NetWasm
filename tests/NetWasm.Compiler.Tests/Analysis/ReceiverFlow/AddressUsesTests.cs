// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

// A view of a struct as data counts only where its address is used other than as a typed move's or a clear's side, and
// memory read or written as another type, or moved between types, is a re-typing.
public sealed class AddressUsesTests
{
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

    // A load through memory reads its location, and through a by-reference variable also what the locations assigned to
    // it hold; memory without a location (a struct's or a number's) has no node to read. A join's variable names its
    // block and entry slot.
    [Fact]
    public void AMemorysReadsAreItsLocationAndAVariablesReadNode()
    {
        var write = new FlowNodeKey(FlowNodeKind.ReferentWrite, "M", 0);
        var read = new FlowNodeKey(FlowNodeKind.ReferentRead, "M", 0);

        Assert.Empty(Frames.Reads);
        Assert.Equal([StringLocal.Location!.Value], StringLocal.Reads);
        Assert.Equal([read, write], new AddressMemory(String, write, read).Reads);
        Assert.Equal((AddressVariableKind.Join, 2, 1), new AddressVariable(AddressVariableKind.Join, 2, 1) is var (kind, block, slot)
            ? (kind, block, slot) : default);
    }

    [Fact]
    public void NothingNamedResolvesToNothing()
    {
        var uses = new AddressUses();
        uses.Used([]);
        uses.Accessed([], Frame, write: false);

        var (views, retypings) = uses.Resolve();

        Assert.Empty(views);
        Assert.Empty(retypings);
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

        var (views, retypings) = uses.Resolve();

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

        Assert.Equal([Frame], uses.Resolve().Views);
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

        var (views, retypings) = uses.Resolve();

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
        ], uses.Resolve().Retypings);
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

        var (views, retypings) = uses.Resolve();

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
        ], uses.Resolve().Retypings);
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

        Assert.Empty(own.Resolve().Views);
        Assert.Equal([Frame], bytes.Resolve().Views);
        Assert.Equal([Frame, Other], other.Resolve().Views);
        Assert.Equal([Other], unknown.Resolve().Views);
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

        var (alignedViews, alignedRetypings) = aligned.Resolve();
        Assert.Empty(alignedViews);
        Assert.Empty(alignedRetypings);
        Assert.Equal([
            new MemoryRetyping(Frames, null, Write: false, Block: true),
            new MemoryRetyping(Frames, null, Write: true, Block: true),
        ], shifted.Resolve().Retypings);
        var (views, retypings) = accessed.Resolve();
        Assert.Equal([Frame], views);
        Assert.Equal([
            new MemoryRetyping(Frames, Frame, Write: false, Block: true),
            new MemoryRetyping(Others, Other, Write: false, Block: true),
            new MemoryRetyping(Others, Other, Write: true, Block: true),
        ], retypings);
        Assert.Equal([Frame], viewed.Resolve().Views);
    }

    // Past the bound, a variable points anywhere: a move with it is not typed.
    [Fact]
    public void AVariableOfTooManyMemoriesPointsAnywhere()
    {
        var uses = new AddressUses();
        var local = new AddressVariable(AddressVariableKind.Local, 0);
        var copy = new AddressVariable(AddressVariableKind.Local, 1);
        for (var index = 0; index <= AddressUses.MaximumMemories; index++)
            uses.Store(local, Of(new AddressMemory(Frame, new FlowNodeKey(FlowNodeKind.Local, "M", index))));
        uses.Store(local, Of(new AddressMemory(Frame, new FlowNodeKey(FlowNodeKind.Local, "M", 0))));
        uses.Store(copy, uses.Load(local));
        uses.Moved(uses.Load(copy), uses.View(Frame, Of(Frames)));

        Assert.Equal([Frame], uses.Resolve().Views);
    }

    private static ImmutableArray<AddressOrigin> Of(AddressMemory memory) => [new AddressOrigin.Memory(memory)];
}
