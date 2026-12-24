// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.Analysis.NullChecks.ByRefs;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs.ByRefFixture;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs;

public sealed class SlotLoadReaderTests
{
    [Fact]
    public void ASlotTheBlockLeftAloneIsLoaded()
    {
        Assert.Equal(Loaded(Local(1)) with { Source = Local(1) }, Read(Local(1), null, State(), Facts()));
        Assert.Equal(AddressOrigin.Unknown, Read(Local(1), Address, State(), Facts(exposed: [Local(1)])));
    }

    [Fact]
    public void ASlotTheBlockStoredHoldsThat()
    {
        var state = State();
        state.Stored[Local(1)] = AddressOrigin.Within(4);
        state.Stored[Local(2)] = AddressOrigin.Unknown;

        Assert.Equal(AddressOrigin.Within(4) with { Source = Local(1) }, Read(Local(1), null, state, Facts()));
        Assert.Equal(new AddressOrigin(AddressOriginKind.Stored, Local(2)) with { Source = Local(2) }, Read(Local(2), null, state, Facts()));
    }

    [Fact]
    public void ASlotTheBlockDereferencedIsNonNull()
    {
        var state = State();
        state.Dereferenced.Add(Local(1));

        Assert.Equal(AddressOrigin.NonNull with { Source = Local(1) }, Read(Local(1), null, state, Facts()));
    }

    [Fact]
    public void AnArgumentNoCallerPassesNullIsNonNullWhileNothingStoresIt()
    {
        var facts = Facts(stores: new() { [Argument(1)] = 1 }, nonNullArguments: [0, 1]);

        Assert.Equal(AddressOriginKind.NonNull, Read(Argument(0), null, State(), facts).Kind);
        Assert.Equal(AddressOriginKind.Loaded, Read(Argument(1), null, State(), facts).Kind);
        Assert.Equal(AddressOriginKind.Loaded, Read(Argument(2), null, State(), facts).Kind);
        Assert.Equal(AddressOriginKind.Loaded, Read(Local(0), null, State(), facts).Kind);
    }

    [Fact]
    public void ALoadsValueIsWhatWasStoredAsThatKindOrTheSlots()
    {
        var state = State();
        state.Values = state.Values.Stored(Local(1), LinearValue.Of(4), Int, null);

        Assert.Equal(LinearValue.Of(4), Read(Local(1), Int, state, Facts()).Value);
        Assert.Equal(LinearValue.Of(Local(1)), Read(Local(1), Native, state, Facts()).Value);
        Assert.Equal(LinearValue.Of(Local(0)), Read(Local(0), Address, state, Facts()).Value);
        Assert.Equal(LinearValue.Of(Local(0)), Read(Local(0), Int, state, Facts()).Value);
        Assert.Null(Read(Local(0), Long, state, Facts()).Value);
        Assert.Null(Read(Local(1), null, state, Facts()).Value);
    }

    [Fact]
    public void AStateAndTheFactsAreRequired()
    {
        Assert.Throws<ArgumentNullException>("state", () => Read(Local(0), null, null!, Facts()));
        Assert.Throws<ArgumentNullException>("facts", () => Read(Local(0), null, State(), null!));
    }

    private static AddressOrigin Read(Slot slot, CliValueKind? pushed, ByRefBlockState state, ByRefMethodFacts facts) =>
        new SlotLoadReader().Read(slot, pushed, state, facts);
}
