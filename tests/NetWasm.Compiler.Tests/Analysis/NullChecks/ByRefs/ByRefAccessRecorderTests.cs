// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.Analysis.NullChecks.ByRefs;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs.ByRefFixture;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs;

public sealed class ByRefAccessRecorderTests
{
    private readonly ByRefEvidence _evidence = new();

    [Fact]
    public void AnAccessThroughANonNullAddressIsProven()
    {
        Record(Typed(CilOperation.LoadObject, Int32Type), [Address], State(AddressOrigin.NonNull));

        Assert.Equal([7], _evidence.Proven);
        Assert.Empty(_evidence.Unproven);
        Assert.Empty(_evidence.ShownNonNull);
    }

    // The slot the address was loaded from is dereferenced, whatever the block's start held.
    [Fact]
    public void AnAccessThroughALoadedSlotWaitsForItsBlocksDominators()
    {
        var state = State(Loaded(Argument(0)), Loaded(Local(1)));

        Record(Typed(CilOperation.CopyObject, Int32Type), [Address, Address], state);

        var (block, offset, slots) = Assert.Single(_evidence.Unproven);
        Assert.Equal((3, 7), (block, offset));
        Assert.Equal([Argument(0), Local(1)], slots);
        Assert.Equal([Local(1), Argument(0)], state.Dereferenced.Order());
        Assert.Equal([3], _evidence.ShownNonNull[Argument(0)]);
        Assert.Equal([3], _evidence.ShownNonNull[Local(1)]);
    }

    [Fact]
    public void AnAccessPartlyThroughALoadedSlotNeedsOnlyThat()
    {
        Record(Typed(CilOperation.CopyObject, Int32Type), [Address, Address], State(AddressOrigin.NonNull, Loaded(Local(1))));

        Assert.Equal([Local(1)], Assert.Single(_evidence.Unproven).Slots);
    }

    [Fact]
    public void AnAccessThroughAnUnknownAddressIsNeverProven()
    {
        Record(Typed(CilOperation.CopyObject, Int32Type), [Address, Address], State(Loaded(Local(1)), AddressOrigin.Unknown));

        Assert.Empty(_evidence.Unproven);
        Assert.Empty(_evidence.Proven);
    }

    [Fact]
    public void ASlotTheBlockStoredIsNonNullPastTheAccess()
    {
        var state = State(new AddressOrigin(AddressOriginKind.Stored, Local(1)));

        Record(Typed(CilOperation.LoadObject, Int32Type), [Address], state);

        Assert.Equal(AddressOrigin.NonNull, state.Stored[Local(1)]);
        Assert.Empty(state.Dereferenced);
        Assert.Empty(_evidence.ShownNonNull);
    }

    [Theory]
    [InlineData(CilOperation.LoadObject)]
    [InlineData(CilOperation.InitializeObject)]
    public void AReachedAddressProvesALaterOneAboveIt(CilOperation access)
    {
        var state = State(Valued(LinearValue.Of(Local(0))));
        Record(Typed(access, Int32Type), [Address], state);
        Assert.Empty(_evidence.Proven);

        state.Stack[0] = Valued(Linear(Local(0), 8));
        Record(Typed(access, Int32Type), [Address], state);

        Assert.Equal([7], _evidence.Proven);
    }

    [Theory]
    [InlineData("i4", true)]
    [InlineData("nativeint", true)]
    [InlineData("nativeuint", true)]
    [InlineData("struct", false)]
    public void OnlyAnAccessOfATypeWithBytesReachesItsAddress(string type, bool reaches)
    {
        var state = State(Valued(LinearValue.Of(Local(0))), AddressOrigin.Unknown);

        Record(Typed(CilOperation.StoreObject, type == "struct" ? Pair : CliTypeIdentity.Primitive(type, Native)), [Address, Native], state);

        Assert.Equal(reaches, !state.Witnesses.IsEmpty);
    }

    [Fact]
    public void AnAccessPastItsAddressOrOfNoLinearValueReachesNothing()
    {
        var field = State(Valued(LinearValue.Of(Local(0))));
        Record(Op(CilOperation.LoadField, new CilOperand.Entity(new(Assembly, 0x04000001))), [Address], field);
        var unknown = State(AddressOrigin.Unknown);
        Record(Typed(CilOperation.LoadObject, Int32Type), [Address], unknown);

        Assert.True(field.Witnesses.IsEmpty);
        Assert.True(unknown.Witnesses.IsEmpty);
    }

    // An address one above the reached 64 KiB, and one the block knows nothing about, stay unproven.
    [Fact]
    public void AnAddressNothingReachedStaysUnknown()
    {
        var state = State(Valued(Linear(Local(0), AddressWitnesses.Reach + 1)));
        state.Witnesses = state.Witnesses.With(LinearValue.Of(Local(0)));

        Record(Op(CilOperation.LoadField), [Address], state);
        Record(Op(CilOperation.LoadField), [Address], State(Valued(LinearValue.Of(Local(0)))));
        state.Stack[0] = AddressOrigin.Unknown;
        Record(Op(CilOperation.LoadField), [Address], state);

        Assert.Empty(_evidence.Proven);
    }

    [Fact]
    public void WhatIsNoCheckedAccessThroughAManagedAddressIsNotRecorded()
    {
        Record(Typed(CilOperation.LoadObject, Int32Type), [Native], State(AddressOrigin.NonNull));
        Record(Op(CilOperation.Pop), [Address], State(AddressOrigin.NonNull));
        Record(Typed(CilOperation.LoadObject, Int32Type), [Address], State(AddressOrigin.NonNull), Op(CilOperation.Unaligned, 1));

        Assert.Empty(_evidence.Proven);
    }

    [Fact]
    public void ABlockItsStateAndTheEvidenceAreRequired()
    {
        var recorder = new ByRefAccessRecorder(new NonNullSlotRecorder());
        var block = new BasicBlock(3, 7, [Op(CilOperation.Return, null, 7)]);

        Assert.Throws<ArgumentNullException>("block", () => recorder.Record(null!, 0, [], State(), _evidence));
        Assert.Throws<ArgumentNullException>("state", () => recorder.Record(block, 0, [], null!, _evidence));
        Assert.Throws<ArgumentNullException>("evidence", () => recorder.Record(block, 0, [], State(), null!));
    }

    // The access, at offset 7 of block 3, after the prefix if there is one.
    private void Record(CilInstruction access, ImmutableArray<CliValueKind> stack, ByRefBlockState state, CilInstruction? prefix = null)
    {
        access = access with { Offset = 7, NextOffset = 8 };
        new ByRefAccessRecorder(new NonNullSlotRecorder()).Record(new(3, 6, prefix is null ? [access] : [prefix, access]), prefix is null ? 0 : 1, stack, state, _evidence);
    }
}
