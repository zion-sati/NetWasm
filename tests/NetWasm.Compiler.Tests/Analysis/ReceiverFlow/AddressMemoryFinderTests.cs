// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

public sealed class AddressMemoryFinderTests
{
    private static readonly CliTypeIdentity Frame = CliTypeIdentity.Named(new("Flow"), "Fixtures", "Frame", true);
    private static readonly AddressMemory Frames = new(Frame);
    private static readonly AddressMemory Others = new(CliTypeIdentity.Named(new("Flow"), "Fixtures", "Other", true));
    private static readonly AddressVariable First = new(AddressVariableKind.Local, 0);
    private static readonly AddressVariable Second = new(AddressVariableKind.Local, 1);

    // Two variables stored into each other hold what either was given, whichever the body stored first.
    [Fact]
    public void MemoriesFlowAroundACycleOfVariables()
    {
        var uses = new AddressUses();
        uses.Store(First, uses.Load(Second));
        uses.Store(Second, uses.Load(First));
        uses.Store(Second, Of(Frames));
        uses.Store(First, Of(Others));

        var memories = new AddressMemoryFinder().Find(uses);

        foreach (var variable in (AddressVariable[])[First, Second])
        {
            var (found, unknown) = memories.Of(uses.Load(variable));
            Assert.True(found.SetEquals([Frames, Others]));
            Assert.False(unknown);
        }
    }

    // An address nothing says the memory of points anywhere, as does what is assigned from it; a constant points nowhere.
    [Fact]
    public void AnUnnamedAddressPointsAnywhereAndAConstantNowhere()
    {
        var uses = new AddressUses();
        uses.Store(First, []);
        uses.Store(Second, uses.Load(First));
        var neverStored = uses.Load(new(AddressVariableKind.Parameter, 0));

        var memories = new AddressMemoryFinder().Find(uses);

        Assert.True(memories.Of(uses.Load(Second)).Unknown);
        Assert.True(memories.Of(neverStored).Unknown);
        Assert.True(memories.Of([]).Unknown);
        var (found, unknown) = memories.Of([AddressOrigin.Constant.Instance]);
        Assert.Empty(found);
        Assert.False(unknown);
    }

    // An offset by whole values of the memory's type stays on their boundaries; any other enters it off them.
    [Fact]
    public void OnlyAnOffsetOfWholeValuesKeepsMemoryAligned()
    {
        var uses = new AddressUses();
        var whole = uses.Offset(Frame, Of(Frames));
        var bytes = uses.Offset(null, Of(Frames));

        var memories = new AddressMemoryFinder().Find(uses);

        Assert.Equal([Frames], memories.Of(whole).Memories);
        Assert.Equal([Frames with { Misaligned = true }], memories.Of(bytes).Memories);
    }

    // At the bound a variable still names its memories; one more and it points anywhere, once, however many follow.
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(3, true)]
    public void PastTheBoundAVariablePointsAnywhere(int past, bool expected)
    {
        var uses = new AddressUses();
        for (var index = 0; index < AddressMemoryFinder.MaximumMemories + past; index++) uses.Store(First, Of(Local(index)));
        uses.Store(First, Of(Local(0)));

        var (found, unknown) = new AddressMemoryFinder().Find(uses).Of(uses.Load(First));

        Assert.Equal(AddressMemoryFinder.MaximumMemories, found.Count);
        Assert.Equal(expected, unknown);
    }

    [Fact]
    public void RejectsMissingUses() => Assert.Throws<ArgumentNullException>("uses", () => new AddressMemoryFinder().Find(null!));

    private static AddressMemory Local(int index) => new(Frame, new FlowNodeKey(FlowNodeKind.Local, "M", index));

    private static ImmutableArray<AddressOrigin> Of(AddressMemory memory) => [new AddressOrigin.Memory(memory)];
}
