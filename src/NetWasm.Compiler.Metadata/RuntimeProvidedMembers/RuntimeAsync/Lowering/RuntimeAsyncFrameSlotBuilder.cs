// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncFrameSlotBuilder : IRuntimeAsyncFrameSlotBuilder
{
    private readonly Func<IRuntimeAsyncFrameLayoutResolver> _frames;

    public RuntimeAsyncFrameSlotBuilder(Func<IRuntimeAsyncFrameLayoutResolver> frames)
    {
        _frames = frames ?? throw new ArgumentNullException(nameof(frames));
    }

    // A slot per value a suspension keeps, of the value's type; a value takes the next slot of its type that its suspension
    // has not taken, so suspensions share slots by type and the frame has the most of each that any keeps. Upstream lays
    // out a continuation per suspension and asks the VM for a type of that size and layout (async.cpp's
    // ContinuationLayoutBuilder and getContinuationType); a NetWasm frame serves the whole activation, so its type covers
    // every suspension.
    public RuntimeAsyncFrameSlots Build(
        ImmutableArray<RuntimeAsyncSite> sites, ImmutableArray<CliTypeIdentity> parameters, CliTypeIdentity returnType)
    {
        var types = new List<CliTypeIdentity>();
        var byType = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        var siteSlots = ImmutableArray.CreateBuilder<ImmutableArray<int>>();
        foreach (var site in sites)
        {
            var taken = new Dictionary<string, int>(StringComparer.Ordinal);
            var slots = ImmutableArray.CreateBuilder<int>();
            foreach (var saved in site.Saved)
            {
                var type = RuntimeAsyncTypes.Slot(saved.Type);
                var occurrence = taken.GetValueOrDefault(type.CanonicalName);
                taken[type.CanonicalName] = occurrence + 1;
                if (!byType.TryGetValue(type.CanonicalName, out var ofType)) byType.Add(type.CanonicalName, ofType = []);
                if (occurrence == ofType.Count)
                {
                    ofType.Add(types.Count);
                    types.Add(type);
                }
                slots.Add(ofType[occurrence]);
            }
            siteSlots.Add(slots.ToImmutable());
        }
        var layout = _frames().Resolve([.. types], parameters, returnType);
        return new(layout.Type, layout.Paths, siteSlots.ToImmutable());
    }
}
