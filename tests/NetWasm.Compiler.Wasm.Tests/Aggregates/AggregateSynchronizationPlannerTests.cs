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

public sealed class AggregateSynchronizationPlannerTests
{
    private static readonly AddressTakenAggregateProjection Store = new(0, 0, 4, CliValueKind.I4);

    private static PendingCallSynchronization Call(int[] locals, params int[] reloads)
    {
        var call = new PendingCallSynchronization();
        call.Locals.UnionWith(locals);
        call.Reloads.UnionWith(reloads);
        return call;
    }

    private static string Plan(StructuredMethod method, int[] stores, params (int Offset, PendingCallSynchronization Call)[] calls)
    {
        var plan = new AggregateSynchronizationPlanner().Plan(method, [0],
            stores.ToImmutableDictionary(offset => offset, _ => Store),
            calls.ToDictionary(call => call.Offset, call => call.Call));
        return string.Join(" ", plan.OrderBy(pair => pair.Key).Select(pair =>
            $"{pair.Key}:{string.Join(",", pair.Value.LocalIndices)}/{string.Join(",", pair.Value.ReloadLocalIndices)}"));
    }

    private static (CilInstruction, int) Store_(int offset) => (I(offset, CilOperation.StoreField), 0);
    private static (CilInstruction, int) Call_(int offset) => (I(offset, CilOperation.Call), 0);

    [Fact]
    public void WritesBackOnlyWhatWasStoredSinceTheLastCall()
    {
        var method = Method([Aggregate], [[Store_(0), Call_(1), Call_(2), Store_(3), Call_(4)]]);

        Assert.Equal("1:0/ 4:0/",
            Plan(method, [0, 3], (1, Call([0])), (2, Call([0])), (4, Call([0]))));
    }

    [Fact]
    public void ReadsBackWhatACallMayWriteEvenWithNothingToWrite()
    {
        var method = Method([Aggregate], [[Call_(0)]]);

        Assert.Equal("0:/0", Plan(method, [], (0, Call([0], 0))));
    }

    [Fact]
    public void IgnoresCallsOfLocalsThatAreNotPromoted()
    {
        var method = Method([Aggregate], [[Store_(0), Call_(1)]]);

        Assert.Equal("", Plan(method, [0], (1, Call([3], 3))));
    }

    [Fact]
    public void AStoreOnAnyPathReachesTheCallAfterTheyMeet()
    {
        var method = Method([Aggregate],
            [
                new StructuredConditionalExit(new(0, CilOperation.BranchIfTrue, 0, CliValueKind.I4, null), new(1), new(2)),
                new StructuredBranchExit(-1, new(3)),
                new StructuredFallthroughExit(new StructuredBlockId(3)),
                new StructuredFallthroughExit(null),
            ],
            [[(I(0, CilOperation.Nop), 0)], [Store_(1)], [(I(2, CilOperation.Nop), 0)], [Call_(3)]]);

        Assert.Equal("3:0/", Plan(method, [1], (3, Call([0]))));
    }

    [Fact]
    public void AStoreInALoopReachesTheCallAtItsHead()
    {
        var method = Method([Aggregate],
            [
                new StructuredFallthroughExit(new StructuredBlockId(1)),
                new StructuredConditionalExit(new(0, CilOperation.BranchIfTrue, 0, CliValueKind.I4, null), new(2), new(3)),
                new StructuredBranchExit(-1, new(1)),
                new StructuredBranchExit(-1, new(9)),
            ],
            [[(I(0, CilOperation.Nop), 0)], [Call_(1)], [Store_(2)], [(I(3, CilOperation.Nop), 0)]]);

        Assert.Equal("1:0/", Plan(method, [2], (1, Call([0]))));
    }
}
