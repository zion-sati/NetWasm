// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO.Hashing;
using System.Linq;
using System.Text;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

/// <summary>
/// What one method body gives the receiver flow, as a fingerprint an edit keeps exactly when the body gives the flow the
/// same graph: its summary's sites in order (the flow files their candidates in that order), its edges as a set (with their
/// casts and target types; the flow's result does not depend on their order), and its reached methods, address escapes and
/// reinterpretations, with every identity the summarizer takes from an IL offset renamed by the order of its offsets (a
/// call site's key, the caller's call results by offset, its stack entries by block, and each local's stores among that
/// local's). An edit that only moves code, or reorders statements storing to different locals without changing what flows
/// where, keeps it. The graph is taken whole, not
/// collapsed to what reaches the method's boundary: casts compose along a path and a node past its object cap becomes a
/// bound, so only the graph, up to that renaming, decides what the whole-program flow computes.
/// </summary>
internal static class ReceiverFlowFingerprint
{
    // Without the methods it calls: those the contribution names (MethodContributionItemReader), and one that the flow
    // follows already gives it nothing more by being called again.
    public static InputFingerprint OfGraph(string caller, ReceiverFlowSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        return Of(caller, summary with { Reached = [] });
    }

    public static InputFingerprint Of(string caller, ReceiverFlowSummary summary)
    {
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(summary);
        var names = new Renaming(caller, summary);
        var hash = new XxHash128();
        Int(hash, summary.Sites.Length);
        foreach (var site in summary.Sites)
        {
            Int(hash, (int)site.Kind);
            Text(hash, names.Site(site.Key));
            Text(hash, site.Declaration.CanonicalName);
            Int(hash, site.ArgumentCount);
            Text(hash, site.Result is { } result ? names.Node(result) : "");
        }
        Set(hash, summary.Edges.Select(edge =>
            names.Source(edge.Source) + "->" + names.Node(edge.Target) + ":" + (edge.TargetType?.CanonicalName ?? "")));
        // Reached methods and escaping addresses are sets the flow takes whole; their order is the body's.
        Set(hash, summary.Reached.Select(static method => method.CanonicalName));
        Set(hash, summary.AddressEscapes.Select(static method => method.CanonicalName));
        Int(hash, summary.Reinterpretations.Length);
        foreach (var (type, source) in summary.Reinterpretations)
        {
            Text(hash, type.CanonicalName);
            Text(hash, names.Node(source));
        }
        Set(hash, summary.Views.Select(static type => type.CanonicalName));
        Set(hash, summary.Offsets.Select(offset => names.Node(offset.Node) + "@" + Container(offset.Container)));
        Set(hash, summary.Locations.Select(location =>
            names.Node(location.Variable) + "->" + names.Node(location.Location) + "@" + Container(location.Container)));
        Set(hash, summary.Allocated.Select(static type => type.CanonicalName));
        Set(hash, summary.Retypings.Select(retyping =>
            retyping.Memory.Type.CanonicalName + "@" + Optional(names, retyping.Memory.Location) + "/" +
            Optional(names, retyping.Memory.Read) + " as " + (retyping.As?.CanonicalName ?? "") +
            (retyping.Write ? " w" : " r") + (retyping.Block ? " block" : "")));
        // What the flow holds until a comparison's group opens, by group.
        if (!summary.GuardedSites.IsEmpty || !summary.GuardedReached.IsEmpty || !summary.GuardedEscapes.IsEmpty)
        {
            Set(hash, summary.GuardedSites.Select(guarded =>
                $"{guarded.Group}:{(int)guarded.Site.Kind}:{names.Site(guarded.Site.Key)}:" +
                $"{guarded.Site.Declaration.CanonicalName}:{guarded.Site.ArgumentCount}:" +
                (guarded.Site.Result is { } result ? names.Node(result) : "")));
            Set(hash, summary.GuardedReached.Select(static guarded => $"{guarded.Group}:{guarded.Method.CanonicalName}"));
            Set(hash, summary.GuardedEscapes.Select(static guarded => $"{guarded.Group}:{guarded.Method.CanonicalName}"));
        }
        var digest = hash.GetCurrentHashAsUInt128();
        return new((ulong)(digest >> 64), (ulong)digest);
    }

    private static string Optional(Renaming names, FlowNodeKey? key) => key is { } node ? names.Node(node) : "";

    // The renaming of one summary's offset-derived identities, each numbered by the order of its offset among its kind's.
    private sealed class Renaming
    {
        private readonly string _caller;
        private readonly string _sitePrefix;
        private readonly Dictionary<string, int> _sites;
        private readonly Dictionary<(FlowNodeKind Kind, int Group, int Index), int> _offsets;

        public Renaming(string caller, ReceiverFlowSummary summary)
        {
            _caller = caller;
            _sitePrefix = caller + "@";
            var sites = new SortedSet<int>();
            var offsets = new SortedSet<(FlowNodeKind Kind, int Group, int Index)>();
            void Note(FlowNodeKey key)
            {
                if (OwnSite(key.Owner) is { } site) sites.Add(site);
                if (Offset(key) is { } offset) offsets.Add(offset);
            }
            foreach (var site in summary.Sites.Concat(summary.GuardedSites.Select(static guarded => guarded.Site)))
            {
                if (OwnSite(site.Key) is { } offset) sites.Add(offset);
                if (site.Result is { } result) Note(result);
            }
            foreach (var edge in summary.Edges)
            {
                if (edge.Source is FlowSource.Node node) Note(node.Key);
                Note(edge.Target);
            }
            foreach (var (_, source) in summary.Reinterpretations) Note(source);
            foreach (var retyping in summary.Retypings)
            {
                if (retyping.Memory.Location is { } location) Note(location);
                if (retyping.Memory.Read is { } read) Note(read);
            }
            foreach (var (node, _) in summary.Offsets) Note(node);
            foreach (var (variable, location, _) in summary.Locations)
            {
                Note(variable);
                Note(location);
            }
            _sites = sites.Select(static (offset, number) => (offset, number))
                .ToDictionary(static pair => $"{pair.offset}", static pair => pair.number, StringComparer.Ordinal);
            // Each offset's rank within its kind and group.
            _offsets = offsets.GroupBy(static offset => (offset.Kind, offset.Group))
                .SelectMany(static group => group.Select(static (offset, number) => (offset, number)))
                .ToDictionary(static pair => pair.offset, static pair => pair.number);
        }

        // A call site of this caller (its key is the caller and the call's offset, in hex), by the order of its offset.
        internal string Site(string key) =>
            OwnSite(key) is { } offset ? "@" + _sites[$"{offset}"] : key;

        internal string Node(FlowNodeKey key) =>
            string.Join('|', (int)key.Kind, Site(key.Owner), Offset(key) is { } offset ? _offsets[offset] : key.Index, key.Slot);

        private int? OwnSite(string key) =>
            key.StartsWith(_sitePrefix, StringComparison.Ordinal) &&
            int.TryParse(key.AsSpan(_sitePrefix.Length), System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture, out var offset)
                ? offset
                : null;

        // A local's store ranks among that local's stores (its Slot is the local), the others among their kind's.
        private (FlowNodeKind, int, int)? Offset(FlowNodeKey key) =>
            key.Owner == _caller && key.Kind is FlowNodeKind.LocalStore or FlowNodeKind.Result or FlowNodeKind.StackEntry
                ? (key.Kind, key.Kind == FlowNodeKind.LocalStore ? key.Slot : 0, key.Index)
                : null;

        internal string Source(FlowSource source) => source switch
        {
            FlowSource.Top { Bound: var bound } => "t|" +
                string.Join(',', bound.Types.Select(static type => type.CanonicalName).Order(StringComparer.Ordinal)) + "|" +
                bound.Cause + "|" + (bound.Followed ? "1" : "0"),
            FlowSource.Node node => "n|" + Node(node.Key) + "|" +
                string.Join(',', node.Casts.Select(static type => type.CanonicalName)),
            // The kind left is an object: a delegate with its target, or an object of its exact type.
            _ => ((FlowSource.Object)source).Value switch
            {
                FlowObject.Delegate made => "d|" + made.DelegateType.CanonicalName + "|" + made.Target.CanonicalName,
                var exact => "o|" + exact.Type.CanonicalName,
            },
        };

    }

    private static string Container(FlowContainer? container) =>
        container is { } known ? known.Type.CanonicalName + (known.Statics ? ":static" : "") : "";

    private static void Set(XxHash128 hash, IEnumerable<string> values)
    {
        var sorted = values.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        Int(hash, sorted.Length);
        foreach (var value in sorted) Text(hash, value);
    }

    private static void Int(XxHash128 hash, int value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        hash.Append(bytes);
    }

    private static void Text(XxHash128 hash, string value)
    {
        Int(hash, value.Length);
        hash.Append(Encoding.UTF8.GetBytes(value));
    }
}
