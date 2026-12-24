// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.EntryInitialization;
using static NetWasm.Compiler.Tests.Analysis.EntryInitialization.EntryInitializationFixture;

namespace NetWasm.Compiler.Tests.Analysis.EntryInitialization;

public sealed class PendingInitializationDeciderTests
{
    private readonly Program _program = new();

    [Fact]
    public void AnUncheckedTypeWithAnInitializerIsPending()
    {
        var state = State(A);
        var decider = new PendingInitializationDecider(_program);

        Assert.False(decider.IsPending(A, state));
        Assert.True(decider.IsPending(B, state));
        Assert.False(decider.IsPending(Plain, state));
        state.Checked.Add(B.InitializationKey);
        Assert.False(decider.IsPending(B, state));
        // Each type is read once.
        Assert.Equal(3, _program.Reads);
    }

    [Fact]
    public void AnOwnerAndAStateAreRequired()
    {
        var decider = new PendingInitializationDecider(_program);

        Assert.Throws<ArgumentNullException>("owner", () => decider.IsPending(null!, State()));
        Assert.Throws<ArgumentNullException>("state", () => decider.IsPending(A, null!));
    }
}
