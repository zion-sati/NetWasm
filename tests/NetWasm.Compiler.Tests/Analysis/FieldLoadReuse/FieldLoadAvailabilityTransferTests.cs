// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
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
        Assert.Equal([false, false, false], Left(Overwrite(new(FieldContainer.Object, FieldStorage.Either))));
        Assert.Equal([true, true, true], Left(Overwrite(new(FieldContainer.Pointed, FieldStorage.Either))));
        Assert.Equal([true, true, false],
            Left(new FieldLoadEffect.StaticAccess(Holder.ToString(), S.Key, RunsInitializer: false)));
    }

    private static FieldLoadEffect.None Overwrite(FieldOverwrite overwrite) => new FieldLoadEffect.None { Overwrites = overwrite };

    // Of an object's reference and number, a pointer's reference, number and T, the slot's own number and two statics,
    // what an overwrite leaves: the slot's own always, the others by where they live and by what they hold.
    [Theory]
    [InlineData("Object", "Values", "object.ref pointer.ref slot static.ref")]
    [InlineData("Object", "References", "object.number pointer.number slot static.number")]
    [InlineData("Object", "Either", "slot")]
    [InlineData("Pointed", "Values", "object.ref object.number pointer.ref slot static.ref static.number")]
    [InlineData("Pointed", "References", "object.ref object.number pointer.number slot static.ref static.number")]
    [InlineData("Pointed", "Either", "object.ref object.number slot static.ref static.number")]
    public void AnOverwriteDropsWhatItsPlaceAndStorageReach(string from, string stored, string left)
    {
        FieldDefinitionModel Field(int token, bool isStatic = false) =>
            new(new(Assembly, 0x04000010 + token), Holder, $"F{token}", CliValueKind.I4, isStatic);
        Dictionary<string, FieldLoadKey> named = new()
        {
            ["object.ref"] = Key(First, Field(0), FieldContainer.Object, FieldStorage.References),
            ["object.number"] = Key(First, Field(1), FieldContainer.Object, FieldStorage.Values),
            ["pointer.ref"] = Key(Second, Field(2), FieldContainer.Pointed, FieldStorage.References),
            ["pointer.number"] = Key(Second, Field(3), FieldContainer.Pointed, FieldStorage.Values),
            ["pointer.T"] = Key(Second, Field(4), FieldContainer.Pointed, FieldStorage.Either),
            ["slot"] = Key((true, 0), Field(5), FieldContainer.Slot, FieldStorage.Values),
            ["static.ref"] = Key(null, Field(6, true), FieldContainer.Object, FieldStorage.References),
            ["static.number"] = Key(null, Field(7, true), FieldContainer.Object, FieldStorage.Values),
        };
        var keys = new FieldLoadKeys(named.Values);
        var all = named.Values.Aggregate(FieldLoadAvailability.None(keys), (held, key) => held.With(keys.NumberOf(key)));

        var kept = _transfer.Transfer(all, FieldLoadAvailability.None(keys),
            Overwrite(new(Enum.Parse<FieldContainer>(from), Enum.Parse<FieldStorage>(stored))), null);

        Assert.Equal(left, string.Join(' ', named.Where(pair => kept.Holds(keys.NumberOf(pair.Value))).Select(static pair => pair.Key)));
        Assert.True(all.HoldsStaticOf(Holder.ToString()));
        Assert.Equal(left.Contains("static", StringComparison.Ordinal), kept.HoldsStaticOf(Holder.ToString()));
    }

    // A field of T read as an int and as a string is one definition, so a store of either drops both reads.
    [Fact]
    public void ADefinitionReadWithDifferentStoragesMayHoldEither()
    {
        var keys = new FieldLoadKeys([
            Key(First, X, FieldContainer.Object, FieldStorage.Values) with { Field = "of int" },
            Key(Second, X, FieldContainer.Object, FieldStorage.References) with { Field = "of string" }]);
        var all = FieldLoadAvailability.None(keys).With(0).With(1);

        var left = _transfer.Transfer(all, FieldLoadAvailability.None(keys), Overwrite(new(FieldContainer.Object, FieldStorage.Values)), null);

        Assert.False(left.Holds(0) || left.Holds(1));
    }

    // A store through a slot's pointer leaves the other fields of the type reached through that slot, not those of
    // another type or of another slot.
    [Fact]
    public void AnOverwriteSparesTheFieldsOfItsOwner()
    {
        var elsewhere = Key(First, Y) with { DeclaringDefinition = S.Key };
        var keys = new FieldLoadKeys([Key(First, X), Key(Second, X), elsewhere]);
        var all = FieldLoadAvailability.None(keys).With(0).With(1).With(2);
        var effect = Overwrite(new(FieldContainer.Object, FieldStorage.Values) { Spared = new FieldOwner(First, Holder) });

        for (var time = 0; time < 2; time++)
        {
            var left = _transfer.Transfer(all, FieldLoadAvailability.None(keys), effect, null);
            Assert.Equal([true, false, false], new[] { Key(First, X), Key(Second, X), elsewhere }.Select(key => left.Holds(keys.NumberOf(key))));
        }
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
        Assert.False(held.HoldsStaticOf("a type with no statics read"));
    }

    [Fact]
    public void AReadOrAStoreAddsWhatItMakes()
    {
        var made = _transfer.Transfer(Nothing, Nothing, FieldLoadEffect.Everything.Instance, Number(First, X));

        Assert.True(made.Holds(Number(First, X)));
        Assert.Throws<ArgumentNullException>(() => _transfer.Transfer(made, made, null!, null));
    }
}
