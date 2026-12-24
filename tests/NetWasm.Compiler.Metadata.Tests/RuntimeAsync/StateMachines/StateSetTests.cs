// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines.StateMachineFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines;

public sealed class StateSetTests
{
    [Fact]
    public void AStateSetIsSortedAndNeverEmpty()
    {
        var states = new StateSet([5, -1, 2, 5]);

        Assert.Equal((3, -1, 5), (states.Count, states.Min, states.Max));
        Assert.Equal([-1, 2, 5], Enumerable.Range(0, states.Count).Select(position => states[position]));
        Assert.Equal((1, 2, 3), (states.FirstAtLeast(0), states.FirstAtLeast(5), states.FirstAtLeast(6)));
        Assert.True(states.Contains(2));
        Assert.False(states.Contains(3));
        Assert.Throws<ArgumentException>(() => new StateSet([]));
    }
}
