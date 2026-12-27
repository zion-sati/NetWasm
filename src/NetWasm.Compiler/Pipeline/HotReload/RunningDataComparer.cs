// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Wasm.Emission.Results;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed class RunningDataComparer(IStaticImageReader images) : IRunningDataComparer
{
    // Equal bytes shorter than a segment's own header do not end one.
    private const int ShortestGap = 8;

    // What a program writes as it runs or holds references to, and what it knows of its files: those a host gives it are of the
    // build it started from, and it may read one only after an edit.
    private static readonly ImmutableHashSet<StaticDataKind> Own =
    [
        StaticDataKind.StaticField, StaticDataKind.ConstructedStaticField, StaticDataKind.StringLiteral, StaticDataKind.ExceptionObject,
        StaticDataKind.TypeObjectCache, StaticDataKind.TypeObject, StaticDataKind.StaticInitializerGuard,
        StaticDataKind.StaticInitializerFailure, StaticDataKind.NativeCallbackReadiness, StaticDataKind.SidecarDescriptor,
    ];

    private readonly IStaticImageReader _images = images ?? throw new ArgumentNullException(nameof(images));

    public RunningDataChanges Compare(RunningProgram running, ModuleParts compiled, IEnumerable<KeyValuePair<StaticDataKey, StaticDataPlacement>> placements)
    {
        ArgumentNullException.ThrowIfNull(running);
        ArgumentNullException.ThrowIfNull(compiled);
        ArgumentNullException.ThrowIfNull(placements);
        var own = placements.Where(placement => Own.Contains(placement.Key.Kind) &&
            running.Numbers.StaticData.TryGetValue(placement.Key, out var held) && held.Address == placement.Value.Address)
            .Select(static placement => placement.Value.Address).ToHashSet();
        var image = _images.Read(running.Module, running.Numbers.EndAddress!.Value);
        var (all, patch, kept) = (ImmutableArray.CreateBuilder<DataSegment>(), ImmutableArray.CreateBuilder<DataSegment>(), ImmutableArray.CreateBuilder<DataSegment>());
        // Each piece of data has a segment of its own, from its address.
        foreach (var segment in compiled.Data)
        {
            foreach (var difference in Differences(segment, image))
            {
                all.Add(difference);
                (own.Contains(segment.Address) ? kept : patch).Add(difference);
            }
        }
        return new(all.ToImmutable(), patch.ToImmutable(), kept.ToImmutable());
    }

    private static IEnumerable<DataSegment> Differences(DataSegment segment, byte[] image)
    {
        var bytes = segment.Data;
        for (var at = 0; at < bytes.Length; at++)
        {
            if (bytes[at] == image[segment.Address + at]) continue;
            var last = at;
            for (var next = at + 1; next < bytes.Length && next - last <= ShortestGap; next++)
            {
                if (bytes[next] != image[segment.Address + next]) last = next;
            }
            yield return new(segment.Address + at, bytes[at..(last + 1)]);
            at = last;
        }
    }
}
