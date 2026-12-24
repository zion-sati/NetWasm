// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.FieldLoadReuse.FieldReuseFixtures;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.FieldLoadReuse;

public sealed class FieldLoadAvailabilityTransferTests
{
    private readonly FieldLoadAvailabilityTransfer _transfer = new();
    private readonly FieldLoadKeys _keys = new([Key(First, X), Key(Second, Y, FieldContainer.Object), Key(null, S)]);

    private FieldLoadAvailability Nothing => FieldLoadAvailability.None(_keys);

    // Which of the first slot's X, the second slot's Y and the static S an effect leaves available, from all three.
    private bool[] Left(FieldLoadEffect effect)
    {
        var nothing = Nothing;
        var all = nothing.With(Number(First, X)).With(Number(Second, Y)).With(Number(null, S));
        var left = _transfer.Transfer(all, nothing, effect, null);
        return [left.Holds(Number(First, X)), left.Holds(Number(Second, Y)), left.Holds(Number(null, S))];
    }

    private int Number(Slot? owner, FieldDefinitionModel field) => _keys.NumberOf(Key(owner, field));

    [Fact]
    public void AnEffectDropsWhatItMayChange()
    {
        Assert.Equal([true, true, true], Left(FieldLoadEffect.None.Instance));
        Assert.Equal([false, false, false], Left(FieldLoadEffect.Everything.Instance));
        Assert.Equal([false, true, true], Left(new FieldLoadEffect.FieldStore(X.Key)));
        Assert.Equal([true, false, true], Left(new FieldLoadEffect.SlotStore(Second)));
        Assert.Equal([false, false, true], Left(new FieldLoadEffect.None { Overwrites = FieldContainer.Object }));
        Assert.Equal([true, true, false],
            Left(new FieldLoadEffect.StaticAccess(Holder.ToString(), S.Key, RunsInitializer: false)));
    }

    [Fact]
    public void AFirstStaticAccessThatMayRunItsInitializerDropsEverything()
    {
        var nothing = Nothing;
        var slot = nothing.With(Number(First, X));
        var held = slot.With(Number(null, S));
        var access = new FieldLoadEffect.StaticAccess(Holder.ToString(), null, RunsInitializer: true);

        Assert.False(_transfer.Transfer(slot, nothing, access, null).Holds(Number(First, X)));
        Assert.Same(held, _transfer.Transfer(held, nothing, access, null));
    }

    [Fact]
    public void AReadOrAStoreAddsWhatItMakes()
    {
        var made = _transfer.Transfer(Nothing, Nothing, FieldLoadEffect.Everything.Instance, Number(First, X));

        Assert.True(made.Holds(Number(First, X)));
        Assert.Throws<ArgumentNullException>(() => _transfer.Transfer(made, made, null!, null));
    }
}
