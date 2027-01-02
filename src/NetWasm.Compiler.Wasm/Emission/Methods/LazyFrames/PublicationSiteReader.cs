// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.LazyFrames;

internal sealed class PublicationSiteReader(IRootClearElisionPlanner clears, IFallbackPublicationClassifier fallbacks,
    IDeferredRootSelector deferredRoots) :
    IPublicationSiteReader
{
    private readonly IRootClearElisionPlanner _clears = clears ?? throw new ArgumentNullException(nameof(clears));
    private readonly IFallbackPublicationClassifier _fallbacks = fallbacks ?? throw new ArgumentNullException(nameof(fallbacks));
    private readonly IDeferredRootSelector _deferredRoots = deferredRoots ?? throw new ArgumentNullException(nameof(deferredRoots));

    public PublicationSites? Read(StructuredMethod method, MethodEmissionContext context)
    {
        // The blocks of each instruction offset, the exit's (a throw, a branch, a leave, a condition) among them: a block
        // copied where a tail is duplicated shares its offsets with the original.
        var blocksOf = new Dictionary<int, List<StructuredBlockId>>();
        var constructions = method.Blocks.Values.SelectMany(static block => block.Instructions)
            .Where(static instruction => instruction.Operation == CilOperation.NewObject)
            .Select(static instruction => instruction.Offset).ToHashSet();
        foreach (var (id, block) in method.Blocks)
        {
            foreach (var offset in StructuredBlockEdges.Offsets(block))
            {
                if (!blocksOf.TryGetValue(offset, out var list)) blocksOf[offset] = list = [];
                list.Add(id);
            }
        }
        // A lazy frame starts zeroed, so its clear elisions, and the roots a throw-only point leaves unpublished where
        // their slot holds null, are those of a zeroed frame: such a point publishes nothing.
        var zeroed = _clears.Plan(method, context with { RootFrameStartsZeroed = true });
        // The blocks and offsets whose safepoint enters the frame on every path through it, and the blocks whose
        // safepoint may enter it. A publication on an allocation's fallback enters the frame itself; the path through
        // the allocation does not: it may enter the frame but need not.
        var publishing = new HashSet<StructuredBlockId>();
        var publishingOffsets = new HashSet<int>();
        var mayPublish = new HashSet<StructuredBlockId>();
        var fallbacks = _fallbacks.Classify(method, context);
        foreach (var (offset, point) in context.RootMap.Safepoints)
        {
            zeroed.TryGetValue((offset, false), out var knownZero);
            var deferred = _deferredRoots.Select(context.RootMap, point, knownZero);
            var publishesFirst = !point.Roots.All(deferred.Contains);
            if (!publishesFirst && point.ConstructorCallRoots.IsEmpty) continue;
            if (!blocksOf.TryGetValue(offset, out var ids)) return null;
            mayPublish.UnionWith(ids);
            // A construction always publishes its constructor call's roots. A call that runs a member through its
            // descriptor does so only for the members that need an object made first.
            if (fallbacks.Contains(offset) || !publishesFirst && !constructions.Contains(offset)) continue;
            publishing.UnionWith(ids);
            publishingOffsets.Add(offset);
        }
        return new(publishing, publishingOffsets, mayPublish);
    }
}
