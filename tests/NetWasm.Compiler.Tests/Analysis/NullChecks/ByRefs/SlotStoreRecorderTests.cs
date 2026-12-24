// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.Analysis.NullChecks.ByRefs;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs.ByRefFixture;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs;

public sealed class SlotStoreRecorderTests
{
    private readonly ByRefEvidence _evidence = new();

    [Fact]
    public void ANonNullStoreShowsTheSlotNonNull()
    {
        var state = State(AddressOrigin.Within(4) with { Value = LinearValue.Of(Local(0)), Source = Local(0), Data = new(Local(0), UInt64Type) });
        state.Dereferenced.Add(Local(1));

        Record(Local(1), state);

        Assert.Empty(state.Stack);
        Assert.Equal(AddressOrigin.Within(4), state.Stored[Local(1)]);
        Assert.Empty(state.Dereferenced);
        Assert.Equal(1, _evidence.NonNullStores[Local(1)]);
        Assert.Equal([3], _evidence.ShownNonNull[Local(1)]);
        Assert.Equal(LinearValue.Of(Local(0)), state.Values.Of(Local(1), Address));

        state.Stack.Add(AddressOrigin.NonNull);
        Record(Local(1), state);
        Assert.Equal(2, _evidence.NonNullStores[Local(1)]);
    }

    [Fact]
    public void AMaybeNullStoreOrOneToAnExposedSlotShowsNothing()
    {
        var state = State(AddressOrigin.NonNull, Loaded(Local(0)));

        Record(Local(1), state);
        Record(Local(2), state, Facts(exposed: [Local(2)]));

        Assert.Equal(AddressOrigin.Unknown, state.Stored[Local(1)]);
        Assert.Equal(AddressOrigin.Unknown, state.Stored[Local(2)]);
        Assert.Empty(_evidence.NonNullStores);
        Assert.Empty(_evidence.ShownNonNull);
    }

    // i += 8 moves what was reached to the new value of i; any other store of it loses that.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReachedAddressesMoveWithACounter(bool counts)
    {
        var state = State(Valued(LinearValue.Of(Local(0))), Valued(counts ? Linear(Local(0), 8) : LinearValue.Of(Local(1))));
        state.Witnesses = state.Witnesses.With(LinearValue.Of(Local(0)));
        state.Values = state.Values.Stored(Local(2), Linear(Local(0), 1), Int, null);

        Record(Local(0), state, kind: Int);

        Assert.Equal(counts, state.Witnesses.Proves(Linear(Local(0), -8)));
        Assert.Equal(counts ? Linear(Local(0), -8) : null, Assert.Single(state.Stack).Value);
        Assert.Equal(counts ? Linear(Local(0), -7) : null, state.Values.Of(Local(2), Int));
    }

    [Fact]
    public void ValuesLoadedFromTheSlotBeforeTheStoreHoldTheOldOne()
    {
        var stored = new AddressOrigin(AddressOriginKind.Stored, Local(0));
        var state = State(Loaded(Local(0)), stored, Loaded(Local(1)), Valued(LinearValue.Of(Local(1))), AddressOrigin.NonNull, AddressOrigin.Unknown);

        Record(Local(0), state);

        Assert.Equal([AddressOrigin.Unknown, AddressOrigin.Unknown, Loaded(Local(1)), Valued(LinearValue.Of(Local(1))), AddressOrigin.NonNull], state.Stack);
    }

    [Fact]
    public void AStateTheFactsAndTheEvidenceAreRequired()
    {
        var recorder = new SlotStoreRecorder(new NonNullSlotRecorder());

        Assert.Throws<ArgumentNullException>("state", () => recorder.Record(Local(0), Int, 0, null!, Facts(), _evidence));
        Assert.Throws<ArgumentNullException>("facts", () => recorder.Record(Local(0), Int, 0, State(), null!, _evidence));
        Assert.Throws<ArgumentNullException>("evidence", () => recorder.Record(Local(0), Int, 0, State(), Facts(), null!));
    }

    private void Record(Slot slot, ByRefBlockState state, ByRefMethodFacts? facts = null, CliValueKind kind = Address) =>
        new SlotStoreRecorder(new NonNullSlotRecorder()).Record(slot, kind, 3, state, facts ?? Facts(), _evidence);
}
