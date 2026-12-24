// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;
using static NetWasm.Compiler.Wasm.Tests.Aggregates.AggregateFixture;

namespace NetWasm.Compiler.Wasm.Tests.Aggregates;

public sealed class AggregateLocalFinderTests
{
    [Fact]
    public void FindsEachReachableAggregateLocalWhoseAddressIsTaken()
    {
        var fixture = new AggregateFixture { Size = 12 };
        var other = CliTypeIdentity.Named(new("aggregate-actor-tests"), "Tests", "Other", true);
        var method = Method([Aggregate, IntType, Aggregate, other],
        [
            [
                (I(0, CilOperation.LoadLocalAddress, 0), 0),
                (I(1, CilOperation.LoadLocalAddress, 0), 1),
                (I(2, CilOperation.LoadLocalAddress, 1), 2),
                (I(3, CilOperation.LoadLocalAddress, 7), 3),
                (I(4, CilOperation.LoadLocalAddress, 3), 4),
                (I(5, CilOperation.LoadLocalAddress, 2), 5),
                (I(6, CilOperation.LoadLocal, 2), 6),
            ],
        ]);
        // The address of local 2 is taken only where no entry stack was recorded: unreachable.
        method = method with { InstructionEntryStacks = method.InstructionEntryStacks.Remove(5) };

        var found = new AggregateLocalFinder(fixture, new PromotableAggregateDecider()).Find(method);

        Assert.Equal([0], found.Keys);
        Assert.Equal(12, found[0].Size);
        Assert.Equal(3, found[0].StorageSlots.Length);
    }

    [Fact]
    public void LeavesOutWhatTheDeciderRefuses()
    {
        var method = Method([Aggregate], [[(I(0, CilOperation.LoadLocalAddress, 0), 0)]]);

        Assert.Empty(new AggregateLocalFinder(new AggregateFixture(), new Refusing()).Find(method));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new AggregateLocalFinder(null!, new Refusing()));
        Assert.Throws<ArgumentNullException>(() => new AggregateLocalFinder(new AggregateFixture(), null!));
    }

    private sealed class Refusing : IPromotableAggregateDecider
    {
        public bool Decide(ValueLayout layout) => false;
    }
}
