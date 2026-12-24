// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

/// <summary>
/// The dispatched calls that share one target list, by what reached their receivers: the receiver types that arrived
/// at each and the bounds of what arrived unfollowed, grouped by their types. A target the list gains finds the calls
/// it serves, and a bound a call gains finds the list's receivers within it, without testing every call or every
/// receiver: on the issue-253 three-app at O0 those tests were most of the first closure's receiver flow.
/// </summary>
/// <remarks>
/// Calls are numbered in the order they joined the list and receivers in the order the list gained them; both
/// answers keep those orders, which are the orders the flow dispatches in.
/// </remarks>
internal sealed class FlowSiteIndex(Func<CliTypeIdentity, FlowBound, bool> within)
{
    private readonly Func<CliTypeIdentity, FlowBound, bool> _within =
        within ?? throw new ArgumentNullException(nameof(within));
    private readonly Dictionary<CliTypeIdentity, List<int>> _arrivedAt = [];
    private readonly Dictionary<ImmutableArray<CliTypeIdentity>, BoundGroup> _groupsByTypes =
        new(TypeSequenceComparer.Instance);
    private readonly List<BoundGroup> _groups = [];
    private readonly List<CliTypeIdentity> _receivers = [];
    private readonly Dictionary<CliTypeIdentity, int> _receiverNumbers = [];

    // The bounds with one list of types: the calls that gained one, and the receivers within them so far.
    private sealed class BoundGroup(FlowBound bound)
    {
        public FlowBound Bound { get; } = bound;
        public List<int> Sites { get; } = [];
        public List<CliTypeIdentity> Within { get; } = [];
        // Whether each receiver the group tested is within its bound, by the receiver's number.
        public List<bool> Admits { get; } = [];
        public int Checked { get; set; }
    }

    // A receiver type the list gained; each is added once.
    internal void AddReceiver(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        _receiverNumbers.Add(type, _receivers.Count);
        _receivers.Add(type);
    }

    // A type arrived at the call numbered site for the first time.
    internal void Arrived(int site, CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (!_arrivedAt.TryGetValue(type, out var sites)) _arrivedAt.Add(type, sites = []);
        sites.Add(site);
    }

    // A bound the call numbered site gained, and the list's receivers within it in the order the list gained them.
    internal IReadOnlyList<CliTypeIdentity> Bounded(int site, FlowBound bound)
    {
        ArgumentNullException.ThrowIfNull(bound);
        if (!_groupsByTypes.TryGetValue(bound.Types, out var group))
        {
            group = new BoundGroup(bound);
            _groupsByTypes.Add(bound.Types, group);
            _groups.Add(group);
        }
        group.Sites.Add(site);
        Check(group, _receivers.Count);
        return group.Within;
    }

    // Tests the group's bound against the list's receivers up to count, in the order the list gained them.
    private void Check(BoundGroup group, int count)
    {
        for (; group.Checked < count; group.Checked++)
        {
            var receiver = _receivers[group.Checked];
            var admits = _within(receiver, group.Bound);
            group.Admits.Add(admits);
            if (admits) group.Within.Add(receiver);
        }
    }

    // The calls a target for the type serves, in the order they joined the list: those the type arrived at and those
    // with a bound it is within. A receiver of the list is tested against each group's bound once, as Bounded tests
    // it (up to the receiver, in the order the list gained them); another type is tested here.
    internal List<int> Sites(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var sites = new List<int>();
        if (_arrivedAt.TryGetValue(type, out var arrived)) sites.AddRange(arrived);
        var isReceiver = _receiverNumbers.TryGetValue(type, out var number);
        foreach (var group in _groups)
        {
            if (isReceiver) Check(group, number + 1);
            if (isReceiver ? group.Admits[number] : _within(type, group.Bound)) sites.AddRange(group.Sites);
        }
        sites.Sort();
        var kept = 0;
        for (var index = 0; index < sites.Count; index++)
        {
            if (kept == 0 || sites[index] != sites[kept - 1]) sites[kept++] = sites[index];
        }
        sites.RemoveRange(kept, sites.Count - kept);
        return sites;
    }

    // Type lists equal when they hold the same types in the same order.
    private sealed class TypeSequenceComparer : IEqualityComparer<ImmutableArray<CliTypeIdentity>>
    {
        public static TypeSequenceComparer Instance { get; } = new();

        public bool Equals(ImmutableArray<CliTypeIdentity> x, ImmutableArray<CliTypeIdentity> y) =>
            x.AsSpan().SequenceEqual(y.AsSpan());

        public int GetHashCode(ImmutableArray<CliTypeIdentity> types)
        {
            var hash = new HashCode();
            foreach (var type in types) hash.Add(type);
            return hash.ToHashCode();
        }
    }
}
