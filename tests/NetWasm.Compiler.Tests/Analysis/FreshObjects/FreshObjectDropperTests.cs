// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.FreshObjects;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.FreshObjects;

using static FreshObjectFixtures;
using static ObjectReplacementFixtures;

public sealed class FreshObjectDropperTests
{
    private readonly FreshObjectDropper _dropper = new();

    [Fact]
    public void ADroppedObjectIsKnownNowhere()
    {
        var state = State(Object(1), Zero, Object(2)).In(1, (false, 0), (true, 0)).In(2, (false, 1))
            .With(1, (FirstKey, Zero)).With(2, (LinkKey, Object(1)), (FirstKey, Number(4)));

        Assert.Equal("? 0 o2 l1=o2 o2{1:4,3:?}", _dropper.Drop(state, Object(1)).Text());
    }

    // What reaches an object reaches what its fields hold, around a ring too.
    [Fact]
    public void TheObjectsItsFieldsHoldGoWithIt()
    {
        var state = State().In(3, (false, 0)).With(1, (LinkKey, Object(2))).With(2, (LinkKey, Object(1)), (FirstKey, Object(3)))
            .With(3).With(4, (FirstKey, Zero));

        Assert.Equal("o4{1:0}", _dropper.Drop(state, Object(1)).Text());
    }

    [Fact]
    public void NoSlotMayHoldADroppedObject() =>
        Assert.Equal("l1?o2 o2{}", _dropper.Drop(State().MaybeIn(1, (false, 0), (false, 1)).MaybeIn(2, (false, 1)).With(1).With(2), Object(1)).Text());

    [Fact]
    public void AnythingElseChangesNothing()
    {
        var state = State(Object(1)).With(1);

        Assert.All(new[] { null, Zero, Local(0), Object(9) }, value => Assert.Same(state, _dropper.Drop(state, value)));
        Assert.Throws<ArgumentNullException>(() => _dropper.Drop(null!, Zero));
    }
}
