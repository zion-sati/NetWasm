// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

// The unprotected parts come first and the tests before them, as the code before the region runs into those. Each protected
// part comes right before its handler: the region's own for the last one, and a copy for each of the others.
internal sealed class RegionSplitWriter(
    IRegionPartWriter parts, IKeptBlockWriter kept, ISplitRegionReader regions, ICodeLabelResolver labels) : IRegionSplitWriter
{
    private readonly IRegionPartWriter _parts = parts ?? throw new ArgumentNullException(nameof(parts));
    private readonly IKeptBlockWriter _kept = kept ?? throw new ArgumentNullException(nameof(kept));
    private readonly ISplitRegionReader _regions = regions ?? throw new ArgumentNullException(nameof(regions));
    private readonly ICodeLabelResolver _labels = labels ?? throw new ArgumentNullException(nameof(labels));

    public CilMethodBody Write(RegionSplit split)
    {
        ArgumentNullException.ThrowIfNull(split);
        var (graph, region, parts, _) = split;
        var code = new LabeledCode();
        var entry = graph.GetBlockAtOffset(region.TryOffset).Index;
        var handler = graph.Blocks.Where(block => Holds(region.HandlerOffset, region.HandlerLength, block.StartOffset)).ToArray();
        var isProtected = parts.Any(static part => part.IsProtected);
        foreach (var block in graph.Blocks)
        {
            if (block.Index == entry) WriteParts(code, split, handler);
            // With nothing to protect the handler goes.
            if (!Holds(region.TryOffset, region.TryLength, block.StartOffset) &&
                (isProtected || !Holds(region.HandlerOffset, region.HandlerLength, block.StartOffset))) _kept.Write(code, split, block, null);
        }
        return graph.MethodBody with { Instructions = _labels.Resolve(code), ExceptionRegions = _regions.Read(code, split) };
    }

    private void WriteParts(LabeledCode code, RegionSplit split, BasicBlock[] handler)
    {
        int[] order = [.. Enumerable.Range(0, split.Parts.Length).OrderBy(part => split.Parts[part].IsProtected)];
        foreach (var part in order)
        {
            _parts.Write(code, split, part);
            if (!split.Parts[part].IsProtected || part == order[^1]) continue;
            foreach (var block in handler) _kept.Write(code, split, block, part);
        }
    }

    private static bool Holds(int start, int length, int offset) => offset >= start && offset < start + length;
}
