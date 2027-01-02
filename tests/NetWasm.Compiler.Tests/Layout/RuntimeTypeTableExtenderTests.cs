// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Tests.Layout;

public sealed class RuntimeTypeTableExtenderTests
{
    private static readonly RuntimeTypeTableForm Form = new(8, 16, IncludeTypeAttributes: false, IncludeInterfaces: false);

    // The same bytes as a table made with all of them at once.
    [Fact]
    public void TheTypesAreInTheTableAsIfTheyHadAlwaysBeen()
    {
        var table = Encode(Entry(1), Entry(2));

        var extended = new RuntimeTypeTableExtender(new RuntimeTypeTableDecoder(), new RuntimeTypeTableEncoder()).Extend(table.AsSpan(), Form, Edit([Entry(5), Entry(6)]));

        Assert.Equal(Encode(Entry(1), Entry(2), Entry(5), Entry(6)), extended!.Value);
    }

    // The assemblies' names end where they end, with or without a zero of their own.
    [Theory]
    [InlineData(new byte[] { })]
    [InlineData(new byte[] { 1, 2, 3 })]
    [InlineData(new byte[] { 1, 2, 0, 0 })]
    public void WhatFollowsTheTypesIsKept(byte[] assemblies)
    {
        var table = Encode([.. assemblies], Entry(1), Entry(2));

        var extended = new RuntimeTypeTableExtender(new RuntimeTypeTableDecoder(), new RuntimeTypeTableEncoder())
            .Extend(Placed(table, 256), Form, Edit([Entry(5)]))!.Value;

        var whole = Encode([.. assemblies], Entry(1), Entry(2), Entry(5));
        Assert.Equal(whole, Placed(extended, whole.Length - extended.Length));
    }

    [Fact]
    public void ATableWithoutRoomIsLeft()
    {
        var extender = new RuntimeTypeTableExtender(new RuntimeTypeTableDecoder(), new RuntimeTypeTableEncoder());
        var table = Encode(Entry(1));
        RuntimeTypeTableEntry[] many = [.. Enumerable.Range(2, 6).Select(Entry)];

        Assert.NotNull(extender.Extend(Placed(table, 256), Form, Edit([Entry(7)])));
        Assert.Null(extender.Extend(Placed(table, 256), Form, Edit([Entry(8)])));
        Assert.True(Encode([Entry(1), .. many]).Length > table.Length);
        Assert.Null(extender.Extend(Placed(table, 0), Form, Edit([.. many])));
    }

    [Fact]
    public void APlaceWithSomethingElseInItIsLeft()
    {
        var place = Placed(Encode(Entry(1)), 16);
        place[^1] = 1;

        Assert.Null(new RuntimeTypeTableExtender(new RuntimeTypeTableDecoder(), new RuntimeTypeTableEncoder()).Extend(place, Form, Edit([Entry(2)])));
    }

    // Read with another form than it was written with, it comes out otherwise.
    [Fact]
    public void ATableThatIsNotReproducedIsLeft() =>
        Assert.Null(new RuntimeTypeTableExtender(new RuntimeTypeTableDecoder(), new RuntimeTypeTableEncoder())
            .Extend(Encode(Entry(1)).AsSpan(), Form with { SectionMultiple = 64 }, Edit([Entry(2)])));

    // A type is marked as often as an edit says so, and is what it was when it is back.
    [Fact]
    public void ARemovedTypeIsMarkedUntilItIsBack()
    {
        var extender = new RuntimeTypeTableExtender(new RuntimeTypeTableDecoder(), new RuntimeTypeTableEncoder());
        var parameter = Entry(3) with { Flags = (uint)RuntimeTypeFactsFlags.GenericTypeParameter };
        var table = Encode(Entry(1), Entry(2), parameter);
        const uint mark = (uint)RuntimeTypeFactsFlags.Removed;

        var gone = extender.Extend(Placed(table, 256), Form, Edit([Entry(5)], new HashSet<int> { 2 }))!.Value;

        Assert.Equal(Encode(Entry(1), Entry(2) with { Flags = Entry(2).Flags | mark }, parameter, Entry(5)), gone);
        Assert.Equal(gone, extender.Extend(Placed(gone, 256), Form, Edit([], new HashSet<int> { 2 }))!.Value);
        Assert.Equal(Encode(Entry(1), Entry(2), parameter, Entry(5)), extender.Extend(Placed(gone, 256), Form, Edit([]))!.Value);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("decoder", () => new RuntimeTypeTableExtender(null!, new RuntimeTypeTableEncoder()));
        Assert.Throws<ArgumentNullException>("encoder", () => new RuntimeTypeTableExtender(new RuntimeTypeTableDecoder(), null!));
        Assert.Throws<ArgumentNullException>("form", () => new RuntimeTypeTableExtender(new RuntimeTypeTableDecoder(), new RuntimeTypeTableEncoder()).Extend([], null!, Edit([])));
        Assert.Throws<ArgumentNullException>("edit", () => new RuntimeTypeTableExtender(new RuntimeTypeTableDecoder(), new RuntimeTypeTableEncoder()).Extend([], Form, null!));
    }

    // An object of the program may convert to a type of the edit; what the entry had stays. A base type is in no entry, for it is reached anyway.
    [Fact]
    public void ATypeOfTheProgramConvertsToAnAddedOne()
    {
        var extender = new RuntimeTypeTableExtender(new RuntimeTypeTableDecoder(), new RuntimeTypeTableEncoder());
        var known = Entry(2) with { AssignableTypeIds = [3] };
        var edit = Edit([Entry(5)]) with { Converted = new Dictionary<int, ImmutableArray<int>> { [2] = [5] } };

        var extended = extender.Extend(Placed(Encode(Entry(1), known, Entry(3)), 256), Form, edit)!.Value;

        Assert.Equal(Encode(Entry(1), known with { AssignableTypeIds = [3, 5] }, Entry(3), Entry(5)), extended);
        Assert.Equal(extended, extender.Extend(Placed(extended, 256), Form, edit with { Added = [] })!.Value);
    }

    // An array of the program is listed with the interfaces of its element, which no code of the program may have named.
    [Fact]
    public void AnArrayOfTheProgramIsListedWithAnAddedInterface()
    {
        var extender = new RuntimeTypeTableExtender(new RuntimeTypeTableDecoder(), new RuntimeTypeTableEncoder());
        var known = Entry(2) with { AssignableTypeIds = [3], ImplementedInterfaceTypeIds = [3] };
        var edit = Edit([Entry(5), Entry(6)]) with
        {
            Converted = new Dictionary<int, ImmutableArray<int>> { [2] = [5, 6], [3] = [6] },
            Listed = new Dictionary<int, ImmutableArray<int>> { [2] = [5] },
        };

        var extended = extender.Extend(Placed(Listing(Entry(1), known, Entry(3)), 256), Form with { IncludeInterfaces = true }, edit)!.Value;

        Assert.Equal(Listing(Entry(1), known with { AssignableTypeIds = [3, 5, 6], ImplementedInterfaceTypeIds = [3, 5] }, Entry(3) with { AssignableTypeIds = [6] }, Entry(5), Entry(6)), extended);

        static ImmutableArray<byte> Listing(params RuntimeTypeTableEntry[] entries) =>
            new RuntimeTypeTableEncoder().Encode(new([.. entries], 8, false, false, false) { Capacity = 8, SectionMultiple = 16, IncludeInterfaces = true });
    }

    private static RuntimeTypeTableEdit Edit(ImmutableArray<RuntimeTypeTableEntry> added, HashSet<int>? removed = null) =>
        new(added, ImmutableDictionary<int, ImmutableArray<int>>.Empty, removed ?? []);

    private static RuntimeTypeTableEntry Entry(int id) => new(id, 1, 16 + id * 8, id % 2 == 0 ? [8] : [], id == 1 ? 0 : 1, []);

    private static byte[] Placed(ImmutableArray<byte> table, int room) => [.. table, .. new byte[room]];

    private static ImmutableArray<byte> Encode(params RuntimeTypeTableEntry[] entries) => Encode([], entries);

    private static ImmutableArray<byte> Encode(ImmutableArray<byte> assemblies, params RuntimeTypeTableEntry[] entries) =>
        new RuntimeTypeTableEncoder().Encode(new([.. entries], 8, false, false, false) { Capacity = 8, SectionMultiple = 16, AssemblyTable = assemblies });
}
