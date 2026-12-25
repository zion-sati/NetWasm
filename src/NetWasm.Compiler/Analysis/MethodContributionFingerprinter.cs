// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO.Hashing;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Generations;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Analysis.CalleeFacts;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Analysis;

/// <summary>
/// Fingerprints what a method's analysis adds to the whole program: the items the program
/// holds because any method adds them (<see cref="IMethodContributionItemReader"/>), and what
/// is the method's own: the constructors it chains to before it can collect, what its callers' code
/// took of its body (<see cref="ICallerViewFingerprinter"/>), what they rely on of when it collects
/// (<see cref="ICollectionBehaviorFingerprinter"/>) and the shape of its exception regions
/// (<see cref="IContributedExceptionRegionReader"/>). Each list is taken as a sorted
/// set, and nothing keyed by the method's own IL offsets is included, since those reach no
/// other method: an edit that only moves code keeps its contribution.
/// </summary>
internal sealed class MethodContributionFingerprinter(
    IMethodContributionItemReader items,
    IYoungConstructorChainReader constructorChains,
    ICollectionBehaviorFingerprinter collections,
    IContributedExceptionRegionReader exceptionRegions,
    ITypeSwitchGroupFactNamer groupFacts,
    ICallerViewFingerprinter callerViews) : IMethodContributionFingerprinter
{
    private readonly IMethodContributionItemReader _items = items ?? throw new ArgumentNullException(nameof(items));
    private readonly IYoungConstructorChainReader _constructorChains = constructorChains ??
        throw new ArgumentNullException(nameof(constructorChains));
    private readonly ICollectionBehaviorFingerprinter _collections = collections ?? throw new ArgumentNullException(nameof(collections));
    private readonly IContributedExceptionRegionReader _exceptionRegions = exceptionRegions ?? throw new ArgumentNullException(nameof(exceptionRegions));
    private readonly ITypeSwitchGroupFactNamer _groupFacts = groupFacts ?? throw new ArgumentNullException(nameof(groupFacts));
    private readonly ICallerViewFingerprinter _callerViews = callerViews ?? throw new ArgumentNullException(nameof(callerViews));

    public InputFingerprint Fingerprint(ReachableMethodAnalysis analysis)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        var hash = new XxHash128();
        var names = new List<string>();
        void Set(int tag)
        {
            names.Sort(StringComparer.Ordinal);
            Int(hash, tag);
            string? last = null;
            foreach (var name in names)
            {
                if (string.Equals(name, last, StringComparison.Ordinal)) continue;
                Text(hash, name);
                last = name;
            }
            Int(hash, -1);
            names.Clear();
        }
        _items.Read(analysis, (kind, added) =>
        {
            names.AddRange(added);
            Set(kind);
        });
        // The constructors it chains to with its own this before anything in it can collect: whether their this is
        // young when they start, and so which of their stores a collector with generations is told of, depends on it.
        foreach (var (_, target) in _constructorChains.Read(analysis.Body.Method, analysis.Body.Body))
            names.Add(target.CanonicalName);
        Set(18);
        var callerView = _callerViews.Fingerprint(analysis.Body.Method);
        Long(hash, (ulong)(callerView >> 64));
        Long(hash, (ulong)callerView);
        var collections = _collections.Fingerprint(analysis.Body);
        Long(hash, collections.First);
        Long(hash, collections.Second);
        // Exception metadata is laid out per region, so the regions' shape is a contribution.
        var regions = _exceptionRegions.Read(analysis.Body.Body);
        Int(hash, regions.Length);
        foreach (var region in regions)
        {
            Int(hash, (int)region.Kind);
            Text(hash, region.CatchTypeIdentity?.CanonicalName ?? "");
            Int(hash, region.FilterOffset is null ? 0 : 1);
        }
        // What each comparison with typeof holds back, which the program gains when its type's Type object can exist.
        foreach (var group in analysis.TypeSwitchGroups)
        {
            Text(hash, group.Type.CanonicalName);
            Int(hash, group.Parent);
            names.AddRange(_groupFacts.Name(group));
            Set(21);
        }
        var digest = hash.GetCurrentHashAsUInt128();
        return new((ulong)(digest >> 64), (ulong)digest);
    }

    private static void Int(XxHash128 hash, int value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        hash.Append(bytes);
    }

    private static void Long(XxHash128 hash, ulong value)
    {
        Span<byte> bytes = stackalloc byte[8];
        BinaryPrimitives.WriteUInt64LittleEndian(bytes, value);
        hash.Append(bytes);
    }

    private static void Text(XxHash128 hash, string value)
    {
        Int(hash, value.Length);
        hash.Append(MemoryMarshal.AsBytes(value.AsSpan()));
    }
}
