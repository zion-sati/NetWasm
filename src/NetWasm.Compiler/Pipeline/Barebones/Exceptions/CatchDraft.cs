// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

namespace NetWasm.Compiler.Pipeline.Barebones.Exceptions;

// A method while its catches are rewritten, one after the other. A place is an offset of the body that was read, and is found without
// a search, so a rewrite costs what its own handler holds.
internal sealed class CatchDraft
{
    private readonly CilBodyDraft _draft;
    private readonly ImmutableDictionary<int, CilBodyLabel> _labels;
    private readonly Dictionary<CilBodyLabel, int> _offsets;
    private readonly LinkedList<CilBodyElement> _elements = new();
    private readonly Dictionary<CilBodyLabel, LinkedListNode<CilBodyElement>> _marks = [];
    private readonly List<CilBodyRegion>[] _added;
    private readonly CilBodyRegion?[] _regions;
    private readonly Dictionary<(int Offset, int Length), int> _firstOfTry = [];
    private readonly ILookup<int, int> _ending;

    public CatchDraft(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        (Method, Regions) = (body.Method, body.ExceptionRegions);
        (_draft, _labels) = CilBodyDrafts.Read(body);
        _offsets = _labels.ToDictionary(static label => label.Value, static label => label.Key);
        foreach (var element in _draft.Elements)
        {
            var node = _elements.AddLast(element);
            if (element is CilBodyElement.Mark mark) _marks.Add(mark.Label, node);
        }
        _regions = [.. _draft.Regions];
        _added = [.. Regions.Select(static _ => new List<CilBodyRegion>())];
        for (var index = 0; index < Regions.Length; index++) _firstOfTry.TryAdd((Regions[index].TryOffset, Regions[index].TryLength), index);
        _ending = Regions.SelectMany(static (region, index) => new[] { region.TryOffset + region.TryLength, region.HandlerOffset + region.HandlerLength }
            .Distinct().Select(end => (End: end, Index: index))).ToLookup(static end => end.End, static end => end.Index);
    }

    public MethodDefinitionModel Method { get; }

    // The regions of the body that was read. A rewrite names one by its index.
    public ImmutableArray<CilExceptionRegion> Regions { get; }

    internal CilBodyLabel At(int offset) => _labels[offset];

    // Whether a branch goes to an instruction of the handler. A label of a rewrite before this one is inside: its handler was.
    internal bool StaysInHandler(int region, CilBodyLabel target) => !_offsets.TryGetValue(target, out var offset) || Regions[region].Handles(offset);

    internal void AddAfter(int offset, IEnumerable<CilBodyElement> elements)
    {
        ArgumentNullException.ThrowIfNull(elements);
        var node = _marks[At(offset)];
        foreach (var element in elements) node = _elements.AddAfter(node, element);
    }

    internal void AddBefore(int offset, IEnumerable<CilBodyElement> elements)
    {
        ArgumentNullException.ThrowIfNull(elements);
        var node = _marks[At(offset)];
        foreach (var element in elements) _elements.AddBefore(node, element);
    }

    // Asks what each element between two places becomes. Null leaves it.
    internal void Rewrite(int start, int end, Func<CilBodyElement, IEnumerable<CilBodyElement>?> rewrite)
    {
        ArgumentNullException.ThrowIfNull(rewrite);
        var last = _marks[At(end)];
        for (var node = _marks[At(start)].Next; node != last;)
        {
            var next = node!.Next;
            if (rewrite(node.Value) is { } elements)
            {
                foreach (var element in elements) _elements.AddBefore(node, element);
                _elements.Remove(node);
            }
            node = next;
        }
    }

    // Lets the blocks inside a handler that end where it does end at a label before that.
    internal void EndInside(int region, CilBodyLabel end)
    {
        var handler = Regions[region];
        foreach (var index in _ending[handler.HandlerOffset + handler.HandlerLength])
        {
            if (index == region || _regions[index] is not { } inner) continue;
            var last = At(handler.HandlerOffset + handler.HandlerLength);
            _regions[index] = inner with
            {
                TryEnd = inner.TryEnd == last && handler.Handles(Regions[index].TryOffset) ? end : inner.TryEnd,
                HandlerEnd = inner.HandlerEnd == last && handler.Handles(Regions[index].HandlerOffset) ? end : inner.HandlerEnd,
            };
        }
    }

    // A region comes before those around it, and the catches of one try stay together.
    internal void AddRegion(int inside, CilBodyRegion region) =>
        _added[_firstOfTry[(Regions[inside].TryOffset, Regions[inside].TryLength)]].Add(region);

    internal void ReplaceRegion(int region, Func<CilBodyRegion, CilBodyRegion> replace)
    {
        ArgumentNullException.ThrowIfNull(replace);
        _regions[region] = replace(_regions[region]!);
    }

    internal void RemoveRegion(int region) => _regions[region] = null;

    internal CilBodyDraft ToDraft() => _draft with
    {
        Elements = [.. _elements],
        Regions = [.. _regions.SelectMany((region, index) => region is null ? _added[index] : _added[index].Append(region))],
    };
}
