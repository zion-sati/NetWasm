// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Inlining.ReceiverGroups;
using NetWasm.Compiler.Analysis.Inlining.Requests;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.ReceiverGroups;

public sealed class ReceiverAddressedLocalFinderTests
{
    private static readonly CliValueKind[] Address = [CliValueKind.ManagedAddress];
    private static readonly CilOperand.MethodInstance Read = Of(Instance("Read", false));

    // ldloca 0; call; ldloca 0; call; ret
    private static readonly CilMethodBody TwoCalls = Body([Point],
    [
        I(0, CilOperation.LoadLocalAddress, Local(0)), I(1, CilOperation.Call, Read),
        I(2, CilOperation.LoadLocalAddress, Local(0)), I(3, CilOperation.Call, Read), I(4, CilOperation.Return),
    ]);

    [Fact]
    public void ALocalsReceiverCallsAreGroupedWhenItsAddressGoesNowhereElse()
    {
        var producers = Producers(TwoCalls, [], Address, [], Address, []);

        var group = Assert.Single(Find(producers, (1, 0), (3, 0)));

        Assert.Equal(0, group.Key);
        Assert.Equal([TwoCalls.Instructions[1], TwoCalls.Instructions[3]], group.Value.Calls.Select(static call => call.Call));
        Assert.All(group.Value.Calls, static call => Assert.Same(Read.Value, call.Method));
        // One of the two addresses is no receiver.
        Assert.Empty(Find(producers, (1, 0)));
    }

    // Each call carries whether a loop repeats it and whether its result is the loop's condition: here the second call is
    // past the loop the first one closes.
    [Fact]
    public void EachCallKnowsTheLoopItIsIn()
    {
        var body = Body([Point],
        [
            I(0, CilOperation.LoadLocalAddress, Local(0)), I(1, CilOperation.Call, Read), I(2, CilOperation.Branch, Target(0)),
            I(3, CilOperation.LoadLocalAddress, Local(0)), I(4, CilOperation.Call, Read), I(5, CilOperation.Return),
        ]);

        var calls = Assert.Single(Find(Producers(body, [], Address, [], [], Address, []), (1, 0), (4, 0))).Value.Calls;

        Assert.Equal([(true, true), (false, false)], calls.Select(static call => (call.InLoop, call.ConditionsLoop)));
    }

    // A constrained call takes its receiver by address for its prefix's sake, so it is no receiver call.
    [Fact]
    public void AConstrainedCallIsNotOneOfThem()
    {
        var body = Body([Point],
        [
            I(0, CilOperation.LoadLocalAddress, Local(0)), I(1, CilOperation.Constrained, new CilOperand.TypeIdentity(Point)),
            I(2, CilOperation.CallVirtual, Read), I(3, CilOperation.Return),
        ]);

        Assert.Empty(Find(Producers(body, [], Address, Address, []), (2, 0)));
    }

    // An address a field access or initobj consumes in place, or a pop drops, does not count; one below a stored value does not either.
    [Theory]
    [InlineData("LoadField", true)]
    [InlineData("InitializeObject", true)]
    [InlineData("StoreField", true)]
    [InlineData("Pop", true)]
    [InlineData("Duplicate", false)]
    [InlineData("unknown stack", false)]
    [InlineData("short stack", false)]
    [InlineData("another value", false)]
    [InlineData("argument's address", true)]
    [InlineData("no producer", false)]
    public void AnAddressUsedInPlaceIsNotPassedOn(string use, bool grouped)
    {
        var isStore = use == "StoreField";
        var operation = Enum.TryParse<CilOperation>(use, out var named) ? named : CilOperation.LoadField;
        // ldloca 0; call; ldloca 0; (ldc); use; ret, and a branch to the use where the value has no known producer.
        var body = Body([Point],
        [
            I(0, CilOperation.LoadLocalAddress, Local(0)), I(1, CilOperation.Call, Read),
            I(2, use == "argument's address" ? CilOperation.LoadArgumentAddress : CilOperation.LoadLocalAddress, Local(0)),
            I(3, isStore || use == "another value" ? CilOperation.LoadInt32 : CilOperation.Nop,
                isStore || use == "another value" ? new CilOperand.ConstantI4(1) : null),
            I(4, operation), I(5, CilOperation.Branch, Target(use == "no producer" ? 4 : 0)),
        ]);
        CliValueKind[]? entry = use switch
        {
            "unknown stack" => null,
            "short stack" => [],
            "StoreField" or "another value" => [CliValueKind.ManagedAddress, CliValueKind.I4],
            _ => Address,
        };

        Assert.Equal(grouped, Find(Producers(body, [], Address, [], Address, entry, []), (1, 0)).ContainsKey(0));
    }

    [Fact]
    public void ABodyThatTakesNoAddressHasNone()
    {
        var receivers = new GivenReceivers();
        Assert.Empty(new ReceiverAddressedLocalFinder(receivers, new Conditions()).Find(Producers(Body([Point], [I(0, CilOperation.Return)]), [])));
        Assert.Throws<ArgumentNullException>(() => new ReceiverAddressedLocalFinder(receivers, new Conditions()).Find(null!));
        Assert.Throws<ArgumentNullException>("receivers", () => new ReceiverAddressedLocalFinder(null!, new Conditions()));
        Assert.Throws<ArgumentNullException>("loopConditions", () => new ReceiverAddressedLocalFinder(receivers, null!));
    }

    private static ImmutableDictionary<int, NetWasm.Compiler.Analysis.Inlining.LocalReceiverCalls> Find(
        StackSlotProducers producers, params (int Call, int Local)[] receivers) =>
        new ReceiverAddressedLocalFinder(new GivenReceivers(receivers), new Conditions(1)).Find(producers);

    // The calls whose result is a loop's condition, by index.
    private sealed class Conditions(params int[] calls) : ILoopConditionCallDecider
    {
        public bool ConditionsLoop(CilMethodBody body, ImmutableArray<(int Start, int End)> loops, int call) =>
            calls.Contains(call) && loops.SequenceEqual(LoopSpans.Of(body));
    }

    private sealed class GivenReceivers(params (int Call, int Local)[] receivers) : IReceiverLocalReader
    {
        public int? Read(StackSlotProducers producers, int call) =>
            receivers.Where(receiver => receiver.Call == call).Select(static receiver => (int?)receiver.Local).FirstOrDefault();
    }
}
