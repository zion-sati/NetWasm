// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.NullChecks;

// Linear values sum at most two slots, keep their terms in slot order, drop terms that cancel and stay under 2^62; the
// reached addresses of a set of terms cover one interval of constants, from each reached one to 64 KiB above it.
public sealed class ReachedAddressValuesTests
{
    private static readonly Slot R = (true, 1);
    private static readonly Slot I = (false, 1);
    private static readonly Slot J = (false, 2);
    private static readonly Slot K = (false, 3);
    private static readonly Int128 Limit = Int128.One << 62;

    [Fact]
    public void ValuesSumAtMostTwoSlotsInSlotOrder()
    {
        var sum = LinearValue.Of(I).Plus(LinearValue.Of(R))!.Value;

        Assert.Equal(new LinearTerms(I, 1, R, 1), sum.Terms);
        Assert.Equal(sum, LinearValue.Of(R).Plus(LinearValue.Of(I)));
        Assert.Null(sum.Plus(LinearValue.Of(J)));
        Assert.Equal(new LinearTerms(I, 3, R, 1), sum.Plus(LinearValue.Of(I).Times(2)!.Value)!.Value.Terms);
    }

    [Fact]
    public void ATermIsFoundByBothHalvesOfItsSlot()
    {
        var single = LinearValue.Of(I).Times(3)!.Value.Terms;
        var pair = LinearValue.Of(J).Plus(LinearValue.Of(I).Times(5)!.Value)!.Value.Terms;
        var mixed = LinearValue.Of(R).Times(7)!.Value.Plus(LinearValue.Of(I))!.Value.Terms;

        Assert.False(LinearValue.Of(5).Terms.Mentions(I));
        Assert.Equal(0, LinearValue.Of(5).Terms.Coefficient(I));
        Assert.True(single.Mentions(I));
        Assert.Equal(3, single.Coefficient(I));
        Assert.False(single.Mentions(R));
        Assert.Equal(0, single.Coefficient(R));
        Assert.False(single.Mentions(J));
        Assert.Equal(0, single.Coefficient(J));
        Assert.True(pair.Mentions(J));
        Assert.Equal(1, pair.Coefficient(J));
        Assert.False(pair.Mentions(K));
        Assert.Equal(0, pair.Coefficient(K));
        Assert.False(pair.Mentions(R));
        Assert.Equal(0, pair.Coefficient(R));
        Assert.True(mixed.Mentions(R));
        Assert.Equal(7, mixed.Coefficient(R));
        Assert.False(mixed.Mentions((true, 2)));
        Assert.Equal(0, mixed.Coefficient((true, 2)));
    }

    [Fact]
    public void TermsThatCancelAreDropped()
    {
        var sum = LinearValue.Of(R).Plus(LinearValue.Of(I))!.Value.Plus(LinearValue.Of(5))!.Value;
        var difference = sum.Plus(LinearValue.Of(I).Times(-1)!.Value)!.Value;

        Assert.Equal(new LinearValue(new LinearTerms(R, 1, null, 0), 5), difference);
        Assert.Equal(LinearValue.Of(0), LinearValue.Of(I).Times(0));
        Assert.True(LinearValue.Of(7).IsConstant);
        Assert.False(LinearValue.Of(I).IsConstant);
    }

    [Fact]
    public void NumbersStayUnder2To62()
    {
        Assert.True(LinearValue.Fits(Limit - 1));
        Assert.False(LinearValue.Fits(Limit));
        Assert.False(LinearValue.Fits(-Limit));
        Assert.Null(LinearValue.Of(I).Times(Limit));
        Assert.Null(LinearValue.Of(Limit / 2).Times(2));
        Assert.Null(LinearValue.Of(I).Times(Limit / 2)!.Value.Times(2));
        Assert.Null(LinearValue.Of(Limit - 1).Plus(LinearValue.Of(1)));
        Assert.Null(LinearValue.Of(I).Shifted(I, Limit));
        Assert.Null(LinearValue.Of(I).Times(4)!.Value.Shifted(I, Limit / 4));
        Assert.Equal(new LinearValue(new LinearTerms(I, 8, null, 0), -32), LinearValue.Of(I).Times(8)!.Value.Shifted(I, 4));
        Assert.Equal(LinearValue.Of(R), LinearValue.Of(R).Shifted(I, 4));
        var sum = LinearValue.Of(I).Plus(LinearValue.Of(R).Times(2)!.Value)!.Value;
        Assert.Equal(sum.Plus(LinearValue.Of(-6)), sum.Shifted(R, 3));
        Assert.Equal(sum.Plus(LinearValue.Of(-3)), sum.Shifted(I, 3));
        Assert.Equal(LinearValue.Of(-5).Plus(LinearValue.Of(I).Times(-1)!.Value), LinearValue.Of(5).Plus(LinearValue.Of(I))!.Value.Negated());
    }

    // A wasm32 memory stops a page short of 4 GiB, and a wasm64 one far below 2^64, so 64 KiB above an address that
    // was reached never wraps to 0.
    [Fact]
    public void AReachStaysWithinTheAddressSpaceTheMemoryLeaves()
    {
        const long wasm32Maximum = 65_535L * 65_536;
        Assert.True(AddressWitnesses.Reach <= (1L << 32) - wasm32Maximum);
        Assert.Equal(65_536, AddressWitnesses.Reach);
    }

    [Fact]
    public void AReachedAddressCoversItsConstantTo64KiBAbove()
    {
        var reached = Address(16);
        var witnesses = AddressWitnesses.Empty.With(reached);

        Assert.True(AddressWitnesses.Empty.IsEmpty);
        Assert.False(AddressWitnesses.Empty.Proves(reached));
        Assert.False(witnesses.IsEmpty);
        Assert.True(witnesses.Proves(Address(16)));
        Assert.True(witnesses.Proves(Address(16 + AddressWitnesses.Reach)));
        Assert.False(witnesses.Proves(Address(17 + AddressWitnesses.Reach)));
        Assert.False(witnesses.Proves(Address(15)));
        Assert.False(witnesses.Proves(LinearValue.Of(R).Plus(LinearValue.Of(16))!.Value));
    }

    [Fact]
    public void CoversThatTouchJoinAndACoverApartReplaces()
    {
        var joined = AddressWitnesses.Empty.With(Address(0)).With(Address(AddressWitnesses.Reach + 1));
        Assert.True(joined.Proves(Address(0)) && joined.Proves(Address(2 * AddressWitnesses.Reach + 1)));

        var below = AddressWitnesses.Empty.With(Address(AddressWitnesses.Reach + 1)).With(Address(0));
        Assert.True(below.Proves(Address(0)) && below.Proves(Address(2 * AddressWitnesses.Reach + 1)));

        var apart = AddressWitnesses.Empty.With(Address(0)).With(Address(AddressWitnesses.Reach + 2));
        Assert.False(apart.Proves(Address(0)));
        Assert.True(apart.Proves(Address(AddressWitnesses.Reach + 2)));

        var beneath = AddressWitnesses.Empty.With(Address(AddressWitnesses.Reach + 2)).With(Address(0));
        Assert.True(beneath.Proves(Address(0)));
        Assert.False(beneath.Proves(Address(AddressWitnesses.Reach + 1)));
    }

    [Fact]
    public void AStoreForgetsOrMovesWhatMentionsItsSlot()
    {
        var other = LinearValue.Of(R).Plus(LinearValue.Of(J))!.Value;
        var witnesses = AddressWitnesses.Empty.With(Address(0)).With(other);

        var forgotten = witnesses.Without(I);
        Assert.False(forgotten.Proves(Address(0)));
        Assert.True(forgotten.Proves(other));
        Assert.True(forgotten.Without(I).Proves(other));
        Assert.False(witnesses.Without(R).Proves(other));

        // i += 4 over 8-byte elements: what was reached at r + 8i is now 32 bytes below r + 8i.
        var moved = witnesses.Shifted(I, 4);
        Assert.True(moved.Proves(Address(-32)));
        Assert.False(moved.Proves(Address(-33)));
        Assert.True(moved.Shifted(I, -4).Proves(Address(0)));
        Assert.True(moved.Proves(other));
        Assert.False(witnesses.Shifted(I, Limit / 8).Proves(Address(0)));
        Assert.True(witnesses.Shifted(I, Limit / 8).Proves(other));
    }

    // Each access and store costs a bounded amount: past Capacity sets of terms the oldest goes, and only its proofs.
    [Fact]
    public void TheOldestSetOfTermsGoesPastTheCapacity()
    {
        var witnesses = AddressWitnesses.Empty;
        for (var element = 1; element <= AddressWitnesses.Capacity + 1; element++)
        {
            witnesses = witnesses.With(Scaled(element));
        }

        Assert.False(witnesses.Proves(Scaled(1)));
        Assert.True(witnesses.Proves(Scaled(2)));
        Assert.True(witnesses.Proves(Scaled(AddressWitnesses.Capacity + 1)));
        Assert.True(witnesses.With(Scaled(2)).Proves(Scaled(3)));
        Assert.False(witnesses.With(Scaled(1)).Proves(Scaled(2)));
    }

    // A local holds the value stored to it, as the kind it was stored as, until it or a slot the value mentions is stored.
    [Fact]
    public void ALocalHoldsWhatWasStoredUntilAStoreChangesIt()
    {
        var tmp = (false, 7);
        var values = StoredValues.Empty.Stored(tmp, Address(4), CliValueKind.ManagedAddress, null);

        Assert.Equal(Address(4), values.Of(tmp, CliValueKind.ManagedAddress));
        Assert.Null(values.Of(tmp, CliValueKind.NativeInt));
        Assert.Null(values.Of(J, CliValueKind.ManagedAddress));
        Assert.Null(StoredValues.Empty.Of(tmp, CliValueKind.ManagedAddress));
        Assert.Null(values.Stored(tmp, null, CliValueKind.ManagedAddress, null).Of(tmp, CliValueKind.ManagedAddress));
        Assert.Equal(LinearValue.Of(J), values.Stored(tmp, LinearValue.Of(J), CliValueKind.ManagedAddress, null).Of(tmp, CliValueKind.ManagedAddress));
        Assert.Null(values.Stored(I, LinearValue.Of(J), CliValueKind.NativeInt, null).Of(tmp, CliValueKind.ManagedAddress));
        Assert.Equal(Address(4), values.Stored(J, LinearValue.Of(K), CliValueKind.NativeInt, null).Of(tmp, CliValueKind.ManagedAddress));
        Assert.Equal(LinearValue.Of(K), values.Stored(J, LinearValue.Of(K), CliValueKind.NativeInt, null).Of(J, CliValueKind.NativeInt));

        // i += 2 over 8-byte elements: r + 8i + 4 is now r + 8i - 12.
        Assert.Equal(Address(-12), values.Stored(I, null, CliValueKind.NativeInt, 2).Of(tmp, CliValueKind.ManagedAddress));
        Assert.Null(values.Stored(I, null, CliValueKind.NativeInt, Limit / 8 + 1).Of(tmp, CliValueKind.ManagedAddress));

        // A value that mentions the slot's old value is not what the slot holds after.
        Assert.Null(values.Stored(tmp, LinearValue.Of(tmp).Plus(LinearValue.Of(1)), CliValueKind.ManagedAddress, null)
            .Of(tmp, CliValueKind.ManagedAddress));
    }

    [Fact]
    public void TheOldestStoredValueGoesPastTheCapacity()
    {
        var values = StoredValues.Empty;
        for (var local = 10; local <= 10 + StoredValues.Capacity; local++)
        {
            values = values.Stored((false, local), LinearValue.Of(local), CliValueKind.NativeInt, null);
        }

        Assert.Null(values.Of((false, 10), CliValueKind.NativeInt));
        Assert.Equal(LinearValue.Of(11), values.Of((false, 11), CliValueKind.NativeInt));
        Assert.Equal(LinearValue.Of(10 + StoredValues.Capacity), values.Of((false, 10 + StoredValues.Capacity), CliValueKind.NativeInt));
    }

    // r + element * i.
    private static LinearValue Scaled(int element) => LinearValue.Of(R).Plus(LinearValue.Of(I).Times(element)!.Value)!.Value;

    // r + 8i + constant.
    private static LinearValue Address(Int128 constant) =>
        LinearValue.Of(R).Plus(LinearValue.Of(I).Times(8)!.Value)!.Value.Plus(LinearValue.Of(constant))!.Value;
}
