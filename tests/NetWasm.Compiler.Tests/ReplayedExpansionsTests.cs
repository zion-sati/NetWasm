// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests;

// A replayed bounded call's admission is kept across the builds of one compile while its slot use's targets keep the
// same receivers; a change updates it by what left and arrived, and with verification every reuse is checked against
// a fresh one.
public sealed class ReplayedExpansionsTests
{
    private static readonly CliTypeIdentity Sequence = Named("Seq");
    private static readonly CliTypeIdentity ArraySeq = Named("ArraySeq");
    private static readonly CliTypeIdentity ListSeq = Named("ListSeq");
    private static readonly CliTypeIdentity Outside = Named("Outside");
    private static readonly MethodInstanceModel Map = new(
        new(new(new("Test"), 0x06000001), new EntityKey(new("Test"), 0x02000001), "Map", false, null!, 1) { IsVirtual = true },
        Sequence, [], null!);
    private static readonly DispatchSlot Slot = new(CilOperation.CallVirtual, Map.CanonicalName);
    private static readonly FlowBound Bound = FlowBound.Of(Sequence, "exception handler entry");

    [Fact]
    public void ALaterBuildWithTheSameReceiversReusesTheExpansionAndTheJoin()
    {
        var calls = 0;
        var expansions = new ReplayedExpansions(verifies: false);
        IReadOnlyList<FlowBound> bounds = [Bound];
        ImmutableHashSet<CliTypeIdentity> reached = [Outside];

        expansions.BeginBuild();
        var first = expansions.Admitted("Caller@20", Slot, bounds, reached, Targets(ArraySeq, ListSeq), Within(() => calls++));
        var firstCalls = calls;
        expansions.BeginBuild();
        var second = expansions.Admitted("Caller@20", Slot, bounds, reached, Targets(ListSeq, ArraySeq), Within(() => calls++));

        Assert.Same(first, second);
        Assert.Equal(firstCalls, calls);
        Assert.True(second.SetEquals([ArraySeq, ListSeq, Outside]));
    }

    // A changed slot use's expansion loses the receivers that left and checks only those that arrived.
    [Fact]
    public void ASlotUseWhoseReceiversChangedIsUpdatedByTheChange()
    {
        var calls = new List<CliTypeIdentity>();
        var expansions = new ReplayedExpansions(verifies: false);
        IReadOnlyList<FlowBound> bounds = [Bound];
        ImmutableHashSet<CliTypeIdentity> reached = [ArraySeq];

        expansions.BeginBuild();
        var first = expansions.Admitted("Caller@20", Slot, bounds, reached, Targets(ArraySeq, Outside), Within(calls));
        calls.Clear();
        expansions.BeginBuild();
        var added = expansions.Admitted("Caller@20", Slot, bounds, reached, Targets(ArraySeq, Outside, ListSeq), Within(calls));
        var addedCalls = calls.ToArray();
        calls.Clear();
        expansions.BeginBuild();
        var dropped = expansions.Admitted("Caller@20", Slot, bounds, reached, Targets(Outside), Within(calls));
        expansions.BeginBuild();
        var emptied = expansions.Admitted("Caller@20", Slot, bounds, reached, null, Within(calls));

        Assert.True(first.SetEquals([ArraySeq]));
        Assert.True(added.SetEquals([ArraySeq, ListSeq]));
        Assert.Equal([ListSeq], addedCalls);
        Assert.True(dropped.SetEquals([ArraySeq]));
        Assert.Empty(calls);
        Assert.True(emptied.SetEquals([ArraySeq]));
    }

    // The updates match a fresh expansion, which verification recomputes at every reuse.
    [Fact]
    public void UpdatedExpansionsPassVerification()
    {
        var expansions = new ReplayedExpansions(verifies: true);
        IReadOnlyList<FlowBound> bounds = [Bound];
        ImmutableHashSet<CliTypeIdentity> reached = [];
        CliTypeIdentity[][] builds = [[ArraySeq], [ArraySeq, ListSeq, Outside], [ListSeq], [], [Outside, ArraySeq]];

        foreach (var receivers in builds)
        {
            expansions.BeginBuild();
            var admitted = expansions.Admitted("Caller@20", Slot, bounds, reached, Targets(receivers), Within([]));
            Assert.True(admitted.SetEquals(receivers.Where(static receiver => receiver != Outside)));
        }
    }

    // Sites with equal bounds share their slot use's expansion; a site whose first-build receivers are a different set
    // takes its own join.
    [Fact]
    public void SitesWithEqualBoundsShareAnExpansion()
    {
        var expansions = new ReplayedExpansions(verifies: true);
        var targets = Targets(ArraySeq, ListSeq);
        expansions.BeginBuild();

        var one = expansions.Admitted("Caller@20", Slot, [Bound], [ArraySeq], targets, Within(static () => { }));
        var other = expansions.Admitted("Other@4", Slot, [Bound], [ListSeq], targets, Within(static () => { }));
        var outside = expansions.Admitted("Other@9", Slot, [Bound], [Outside], targets, Within(static () => { }));

        Assert.Same(one, other);
        Assert.True(outside.SetEquals([ArraySeq, ListSeq, Outside]));
    }

    // Verification recomputes every reuse: a within that answers differently in a later build (as a defect in what the
    // memo keys on would) fails loudly rather than reuse the earlier set.
    [Fact]
    public void VerificationFailsLoudlyWhenAReuseDiffersFromAFreshComputation()
    {
        var expansions = new ReplayedExpansions(verifies: true);
        IReadOnlyList<FlowBound> bounds = [Bound];
        ImmutableHashSet<CliTypeIdentity> reached = [ArraySeq];
        expansions.BeginBuild();
        expansions.Admitted("Caller@20", Slot, bounds, reached, Targets(ArraySeq, ListSeq), Within(static () => { }));
        expansions.BeginBuild();

        var failure = Assert.Throws<InvalidOperationException>(() => expansions.Admitted("Caller@20", Slot, bounds, reached,
            Targets(ArraySeq, ListSeq), static (_, _) => false));

        Assert.Contains("differs from a fresh one at Caller@20", failure.Message, StringComparison.Ordinal);
    }

    // Verification's fresh side takes each build's own within: a pair the builds' shared within answers wrongly fails.
    [Fact]
    public void VerificationUsesEachBuildsOwnWithin()
    {
        var expansions = new ReplayedExpansions(verifies: true, static () => static (_, _) => false);
        IReadOnlyList<FlowBound> bounds = [Bound];
        ImmutableHashSet<CliTypeIdentity> reached = [];
        expansions.BeginBuild();
        expansions.Admitted("Caller@20", Slot, bounds, reached, Targets(ArraySeq), Within(static () => { }));
        expansions.BeginBuild();

        Assert.Throws<InvalidOperationException>(() => expansions.Admitted("Caller@20", Slot, bounds, reached,
            Targets(ArraySeq), Within(static () => { })));
    }

    // A join over an expansion that changed once since follows the change: a receiver that reached the site and left
    // the expansion stays admitted, and one that arrived in it is no longer missing from it. Verification checks each
    // against a fresh join.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AJoinFollowsItsExpansionsChange(bool verifies)
    {
        var expansions = new ReplayedExpansions(verifies);
        IReadOnlyList<FlowBound> bounds = [Bound];
        ImmutableHashSet<CliTypeIdentity> reached = [ArraySeq, Outside];
        CliTypeIdentity[][] builds = [[ArraySeq, ListSeq], [ListSeq], [ListSeq, ArraySeq], [ArraySeq], [ArraySeq]];
        CliTypeIdentity[][] admitted = [[ArraySeq, ListSeq, Outside], [ArraySeq, ListSeq, Outside],
            [ArraySeq, ListSeq, Outside], [ArraySeq, Outside], [ArraySeq, Outside]];

        for (var build = 0; build < builds.Length; build++)
        {
            expansions.BeginBuild();
            var admission = expansions.Admitted("Caller@20", Slot, bounds, reached, Targets(builds[build]), Within([]));
            Assert.True(admission.SetEquals(admitted[build]), $"build {build}");
        }
    }

    // A join more than one change behind its expansion (its site was not replayed in a build that changed it), or made
    // over other receivers, is made again from what reached the site.
    [Fact]
    public void AJoinMoreThanOneChangeBehindIsMadeAgain()
    {
        var expansions = new ReplayedExpansions(verifies: true);
        IReadOnlyList<FlowBound> bounds = [Bound];
        ImmutableHashSet<CliTypeIdentity> reached = [ArraySeq];

        expansions.BeginBuild();
        expansions.Admitted("Caller@20", Slot, bounds, reached, Targets(ArraySeq, ListSeq), Within([]));
        expansions.BeginBuild();
        expansions.Admitted("Other@4", Slot, bounds, [], Targets(ListSeq), Within([]));
        expansions.BeginBuild();
        expansions.Admitted("Other@4", Slot, bounds, [], Targets(ListSeq, Sequence), Within([]));
        var behind = expansions.Admitted("Caller@20", Slot, bounds, reached, Targets(ListSeq, Sequence), Within([]));
        var other = expansions.Admitted("Caller@20", Slot, bounds, [Outside], Targets(ListSeq, Sequence), Within([]));

        Assert.True(behind.SetEquals([ArraySeq, ListSeq, Sequence]));
        Assert.True(other.SetEquals([ListSeq, Sequence, Outside]));
    }

    [Fact]
    public void AJoinIsTheExpansionItselfWhenItHoldsWhatReached()
    {
        ImmutableHashSet<CliTypeIdentity> expansion = [ArraySeq, ListSeq];

        Assert.Same(expansion, ReplayedExpansions.Joined(expansion, new HashSet<CliTypeIdentity> { ListSeq }));
        Assert.True(ReplayedExpansions.Joined(expansion, new HashSet<CliTypeIdentity> { Outside }).SetEquals([ArraySeq, ListSeq, Outside]));
        Assert.Empty(ReplayedExpansions.Expand(null, [Bound], static (_, _) => true));
    }

    // A first build's expansion is kept: the next build (a replay, or a first build again after a restart) updates it by
    // what left and arrived rather than expand its slot use again.
    [Fact]
    public void AFirstBuildsExpansionIsKeptForTheNextBuild()
    {
        var calls = new List<CliTypeIdentity>();
        var expansions = new ReplayedExpansions(verifies: false);
        IReadOnlyList<FlowBound> bounds = [Bound];

        expansions.BeginBuild();
        var first = expansions.Expanded(Slot, bounds, Targets(ArraySeq, Outside), Within(calls));
        calls.Clear();
        expansions.BeginBuild();
        var again = expansions.Expanded(Slot, [Bound], Targets(Outside, ArraySeq), Within(calls));
        expansions.BeginBuild();
        var restarted = expansions.Expanded(Slot, [Bound], Targets(ArraySeq, Outside, ListSeq), Within(calls));
        var replayed = expansions.Admitted("Caller@20", Slot, bounds, restarted, Targets(ArraySeq, Outside, ListSeq), Within(calls));

        Assert.True(first.SetEquals([ArraySeq]));
        Assert.Same(first, again);
        Assert.True(restarted.SetEquals([ArraySeq, ListSeq]));
        Assert.Same(restarted, replayed);
        Assert.Equal([ListSeq], calls);
    }

    // A replay's first join where what reached the site is the expansion, or the expansion before its last update, reads
    // nothing that reached it: the join is the expansion, or the expansion with what the update took out. Verification
    // checks each against a join made from what reached the site.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AReplaysJoinOverTheFirstBuildsExpansionFollowsItsUpdate(bool verifies)
    {
        var expansions = new ReplayedExpansions(verifies);
        IReadOnlyList<FlowBound> bounds = [Bound];

        expansions.BeginBuild();
        var first = expansions.Expanded(Slot, bounds, Targets(ArraySeq, ListSeq, Outside), Within([]));
        expansions.BeginBuild();
        var same = expansions.Admitted("Caller@20", Slot, bounds, first, Targets(ArraySeq, ListSeq, Outside), Within([]));
        expansions.BeginBuild();
        var updated = expansions.Admitted("Other@4", Slot, bounds, first, Targets(ArraySeq, Sequence), Within([]));

        Assert.Same(first, same);
        Assert.True(updated.SetEquals([ArraySeq, ListSeq, Sequence]));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var expansions = new ReplayedExpansions(verifies: false);
        var targets = Targets(ArraySeq);
        Assert.Throws<ArgumentNullException>(() => expansions.Admitted(null!, Slot, [Bound], [], targets, static (_, _) => true));
        Assert.Throws<ArgumentNullException>(() => expansions.Admitted("s", Slot, null!, [], targets, static (_, _) => true));
        Assert.Throws<ArgumentNullException>(() => expansions.Admitted("s", Slot, [Bound], null!, targets, static (_, _) => true));
        Assert.Throws<ArgumentNullException>(() => expansions.Admitted("s", Slot, [Bound], [], targets, null!));
        Assert.Throws<ArgumentNullException>(() => expansions.Expanded(Slot, null!, targets, static (_, _) => true));
        Assert.Throws<ArgumentNullException>(() => expansions.Expanded(Slot, [Bound], targets, null!));
    }

    private static CliTypeIdentity Named(string name) => CliTypeIdentity.Named(new("Test"), "Test", name, false);

    private static Dictionary<string, DispatchTargetModel> Targets(params CliTypeIdentity[] receivers)
    {
        var targets = new Dictionary<string, DispatchTargetModel>(StringComparer.Ordinal);
        foreach (var receiver in receivers) targets.Add(receiver.CanonicalName, new(receiver, Map));
        return targets;
    }

    // Everything but Outside is within the bound; each call is counted.
    private static Func<CliTypeIdentity, FlowBound, bool> Within(Action counted) => (receiver, _) =>
    {
        counted();
        return receiver != Outside;
    };

    // Everything but Outside is within the bound; each receiver checked is recorded.
    private static Func<CliTypeIdentity, FlowBound, bool> Within(List<CliTypeIdentity> checkedReceivers) => (receiver, _) =>
    {
        checkedReceivers.Add(receiver);
        return receiver != Outside;
    };
}
