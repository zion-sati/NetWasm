// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.CompilerServices;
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
        var expansions = SharedReceiverExpansions.Create(verifies: false);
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
        var expansions = SharedReceiverExpansions.Create(verifies: false);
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
        var expansions = SharedReceiverExpansions.Create(verifies: true);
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
        var expansions = SharedReceiverExpansions.Create(verifies: true);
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
        var expansions = SharedReceiverExpansions.Create(verifies: true);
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
        var expansions = SharedReceiverExpansions.Create(verifies: true, static () => static (_, _) => false);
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
        var expansions = SharedReceiverExpansions.Create(verifies);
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
        var expansions = SharedReceiverExpansions.Create(verifies: true);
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

    // A first build's calls whose bounds hold what reached them admit the expansion itself; those the same receivers from
    // outside the bounds reached admit one set, whichever set brought them.
    [Fact]
    public void AFirstBuildsCallsThatAdmitTheSameShareOneSet()
    {
        var expansions = SharedReceiverExpansions.Create(verifies: false);
        var targets = Targets(ArraySeq, ListSeq);
        expansions.BeginBuild();
        ImmutableHashSet<CliTypeIdentity> Joined(params CliTypeIdentity[] reached) =>
            expansions.Joined(Slot, [Bound], reached.ToHashSet(), targets, Within([]));

        var within = Joined(ListSeq);
        var outside = Joined(Outside);

        Assert.True(within.SetEquals([ArraySeq, ListSeq]));
        Assert.Same(within, Joined());
        Assert.True(outside.SetEquals([ArraySeq, ListSeq, Outside]));
        Assert.Same(outside, Joined(Outside, ArraySeq));
        Assert.Empty(ReplayedExpansions.Expand(null, [Bound], static (_, _) => true));
    }

    [Fact]
    public void CallsWithoutBoundsThatTheSameReceiversReachedShareOneSet()
    {
        var expansions = SharedReceiverExpansions.Create(verifies: false);
        expansions.BeginFirstBuild();

        var first = expansions.Reached(new HashSet<CliTypeIdentity> { ArraySeq, Outside });

        Assert.True(first.SetEquals([ArraySeq, Outside]));
        Assert.Same(first, expansions.Reached(new HashSet<CliTypeIdentity> { Outside, ArraySeq }));
    }

    // Calls whose different bounds hold the same receivers admit one set. Each bound is asked about each receiver once,
    // in whatever calls it is, and about those that arrive later.
    [Fact]
    public void DifferentBoundsThatHoldTheSameShareOneSet()
    {
        var asked = new List<(CliTypeIdentity Receiver, CliTypeIdentity Bound)>();
        bool Within(CliTypeIdentity receiver, FlowBound bound)
        {
            asked.Add((receiver, bound.Types[0]));
            return bound.Types[0] == Sequence || bound.Types[0] == receiver;
        }
        var expansions = SharedReceiverExpansions.Create(verifies: false);
        var array = FlowBound.Of(ArraySeq, "array");
        var list = FlowBound.Of(ListSeq, "list");
        HashSet<CliTypeIdentity> nothing = [];

        expansions.BeginBuild();
        var targets = Targets(ArraySeq, ListSeq);
        var all = expansions.Joined(Slot, [Bound], nothing, targets, Within);
        var withArray = expansions.Joined(Slot, [array, Bound], nothing, targets, Within);
        var withBoth = expansions.Joined(Slot, [list, Bound, array], nothing, targets, Within);
        var listOnly = expansions.Joined(Slot, [list], nothing, targets, Within);
        var narrow = expansions.Joined(Slot, [list, array], nothing, targets, Within);

        Assert.True(all.SetEquals([ArraySeq, ListSeq]));
        Assert.Same(all, withArray);
        Assert.Same(all, withBoth);
        Assert.Equal([ListSeq], listOnly);
        Assert.Same(all, narrow);
        Assert.Equal(6, asked.Count);

        asked.Clear();
        expansions.BeginBuild();
        targets = Targets(ArraySeq, Outside);

        Assert.True(expansions.Joined(Slot, [array, Bound], nothing, targets, Within).SetEquals([ArraySeq, Outside]));
        Assert.Equal([ArraySeq], expansions.Joined(Slot, [list, array], nothing, targets, Within));
        Assert.Empty(expansions.Joined(Slot, [list], nothing, targets, Within));
        Assert.Equal(3, asked.Count);
        Assert.All(asked, static question => Assert.Equal(Outside, question.Receiver));
    }

    // Sites that different sets reached share the set they admit while they add the same to the expansion: when a type
    // leaves the slot use that reached them all, and when it comes back.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SitesThatAddTheSameToAnExpansionShareTheSetTheyAdmit(bool verifies)
    {
        var expansions = SharedReceiverExpansions.Create(verifies);
        IReadOnlyList<FlowBound> bounds = [Bound];
        ImmutableHashSet<CliTypeIdentity> one = [ArraySeq];
        ImmutableHashSet<CliTypeIdentity> other = [ArraySeq, ListSeq];
        CliTypeIdentity[][] builds = [[ArraySeq, ListSeq], [ListSeq], [ListSeq, Sequence], [ListSeq, ArraySeq]];

        foreach (var receivers in builds)
        {
            expansions.BeginBuild();
            var first = expansions.Admitted("Caller@20", Slot, bounds, one, Targets(receivers), Within([]));
            var second = expansions.Admitted("Other@4", Slot, bounds, other, Targets(receivers), Within([]));
            var again = expansions.Admitted("Third@7", Slot, bounds, one, Targets(receivers), Within([]));

            Assert.True(first.SetEquals([ArraySeq, .. receivers]));
            Assert.Same(first, second);
            Assert.Same(first, again);
        }
    }

    // A first build's expansion is kept: the next build (a replay, or a first build again after a restart) updates it by
    // what left and arrived rather than expand its slot use again.
    [Fact]
    public void AFirstBuildsExpansionIsKeptForTheNextBuild()
    {
        var calls = new List<CliTypeIdentity>();
        var expansions = SharedReceiverExpansions.Create(verifies: false);
        IReadOnlyList<FlowBound> bounds = [Bound];

        expansions.BeginBuild();
        var first = expansions.Joined(Slot, bounds, new HashSet<CliTypeIdentity>(), Targets(ArraySeq, Outside), Within(calls));
        calls.Clear();
        expansions.BeginBuild();
        var again = expansions.Joined(Slot, [Bound], new HashSet<CliTypeIdentity>(), Targets(Outside, ArraySeq), Within(calls));
        expansions.BeginBuild();
        var restarted = expansions.Joined(Slot, [Bound], new HashSet<CliTypeIdentity>(), Targets(ArraySeq, Outside, ListSeq), Within(calls));
        var replayed = expansions.Admitted("Caller@20", Slot, bounds, restarted, Targets(ArraySeq, Outside, ListSeq), Within(calls));

        Assert.True(first.SetEquals([ArraySeq]));
        Assert.Same(first, again);
        Assert.True(restarted.SetEquals([ArraySeq, ListSeq]));
        Assert.Same(restarted, replayed);
        Assert.Equal([ListSeq], calls);
    }

    // A replay's first join where what reached the site is the expansion before its last update reads nothing that
    // reached it: the join is the expansion with what the update took out. Verification checks it against a join made
    // from what reached the site.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AReplaysJoinOverTheFirstBuildsExpansionFollowsItsUpdate(bool verifies)
    {
        var expansions = SharedReceiverExpansions.Create(verifies);
        IReadOnlyList<FlowBound> bounds = [Bound];

        expansions.BeginBuild();
        var first = expansions.Joined(Slot, bounds, new HashSet<CliTypeIdentity>(), Targets(ArraySeq, ListSeq, Outside), Within([]));
        expansions.BeginBuild();
        var updated = expansions.Admitted("Caller@20", Slot, bounds, first, Targets(ArraySeq, Sequence), Within([]));

        Assert.True(first.SetEquals([ArraySeq, ListSeq]));
        Assert.True(updated.SetEquals([ArraySeq, ListSeq, Sequence]));
    }

    // The expansions outlive the builds, but not what reached the calls of a flow that a new one replaced, nor the sets a
    // build made that nothing holds.
    [Fact]
    public void ANewFlowHoldsNothingOfTheOneBefore()
    {
        var expansions = SharedReceiverExpansions.Create(verifies: false);
        IReadOnlyList<FlowBound> bounds = [Bound];

        var earlier = Reached(expansions, bounds);
        expansions.BeginFirstBuild();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.All(earlier, static set => Assert.False(set.IsAlive));
        Assert.True(expansions.Joined(Slot, bounds, new HashSet<CliTypeIdentity>(), Targets(ArraySeq, ListSeq), Within([]))
            .SetEquals([ArraySeq, ListSeq]));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference[] Reached(ReplayedExpansions expansions, IReadOnlyList<FlowBound> bounds)
    {
        expansions.BeginFirstBuild();
        var reached = expansions.Reached(new HashSet<CliTypeIdentity> { ArraySeq, Outside });
        expansions.BeginBuild();
        var admitted = expansions.Admitted("Caller@20", Slot, bounds, reached, Targets(ArraySeq, ListSeq), Within([]));
        return [new(reached), new(admitted)];
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var expansions = SharedReceiverExpansions.Create(verifies: false);
        var targets = Targets(ArraySeq);
        Assert.Throws<ArgumentNullException>(() => expansions.Admitted(null!, Slot, [Bound], [], targets, static (_, _) => true));
        Assert.Throws<ArgumentNullException>(() => expansions.Admitted("s", Slot, null!, [], targets, static (_, _) => true));
        Assert.Throws<ArgumentNullException>(() => expansions.Admitted("s", Slot, [Bound], null!, targets, static (_, _) => true));
        Assert.Throws<ArgumentNullException>(() => expansions.Admitted("s", Slot, [Bound], [], targets, null!));
        Assert.Throws<ArgumentNullException>(() => expansions.Joined(Slot, null!, new HashSet<CliTypeIdentity>(), targets, static (_, _) => true));
        Assert.Throws<ArgumentNullException>(() => expansions.Joined(Slot, [Bound], new HashSet<CliTypeIdentity>(), targets, null!));
        Assert.Throws<ArgumentNullException>(() => expansions.Joined(Slot, [Bound], null!, targets, static (_, _) => true));
        Assert.Throws<ArgumentNullException>(() => new ReplayedExpansions(verifies: false, null!));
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
