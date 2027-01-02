// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow;

public sealed record BasicBlock(
    int Index,
    int StartOffset,
    ImmutableArray<CilInstruction> Instructions)
{
    public CilInstruction Terminator => Instructions[^1];
}

/// <summary>
/// Each block's edges, by block index. Blocks are numbered densely from zero, so the edges
/// are an array: a lookup is an index, not a hash, and the graph allocates one array.
/// </summary>
public sealed class BlockEdgeDictionary : IReadOnlyDictionary<int, ImmutableArray<int>>
{
    private readonly ImmutableArray<int>[] _edges;

    private BlockEdgeDictionary(ImmutableArray<int>[] edges) => _edges = edges;

    public ImmutableArray<int> this[int block] =>
        (uint)block < (uint)_edges.Length ? _edges[block] : throw new KeyNotFoundException($"block {block}");

    public int Count => _edges.Length;

    public IEnumerable<int> Keys
    {
        get
        {
            for (var block = 0; block < _edges.Length; block++) yield return block;
        }
    }

    public IEnumerable<ImmutableArray<int>> Values => _edges;

    // Takes ownership of the array; blocks without edges must hold empty arrays.
    internal static BlockEdgeDictionary Over(ImmutableArray<int>[] edges) => new(edges);

    // The edges of a map keyed by block index; blocks it omits have none.
    public static BlockEdgeDictionary From(IReadOnlyDictionary<int, ImmutableArray<int>> edges, int blockCount)
    {
        ArgumentNullException.ThrowIfNull(edges);
        if (edges is BlockEdgeDictionary dense && dense.Count == blockCount)
            return dense;
        var count = blockCount;
        foreach (var block in edges.Keys)
        {
            if (block < 0) throw new ArgumentOutOfRangeException(nameof(edges), "a block index is negative");
            count = Math.Max(count, block + 1);
        }
        var array = new ImmutableArray<int>[count];
        Array.Fill(array, []);
        foreach (var (block, targets) in edges) array[block] = targets.IsDefault ? [] : targets;
        return new(array);
    }

    public bool ContainsKey(int block) => (uint)block < (uint)_edges.Length;

    public bool TryGetValue(int block, [MaybeNullWhen(false)] out ImmutableArray<int> value)
    {
        if ((uint)block < (uint)_edges.Length)
        {
            value = _edges[block];
            return true;
        }
        value = default;
        return false;
    }

    // A copy with one block's edges replaced.
    public BlockEdgeDictionary SetItem(int block, ImmutableArray<int> targets)
    {
        var array = (ImmutableArray<int>[])_edges.Clone();
        array[block] = targets;
        return new(array);
    }

    // A copy with a new block's edges added.
    public BlockEdgeDictionary Add(int block, ImmutableArray<int> targets)
    {
        if (ContainsKey(block))
            throw new ArgumentException($"block {block} already has edges", nameof(block));
        var array = new ImmutableArray<int>[block + 1];
        Array.Fill(array, []);
        _edges.CopyTo(array, 0);
        array[block] = targets;
        return new(array);
    }

    // A copy of the edges to change before building a new graph.
    internal ImmutableArray<int>[] ToArray() => (ImmutableArray<int>[])_edges.Clone();

    public IEnumerator<KeyValuePair<int, ImmutableArray<int>>> GetEnumerator()
    {
        for (var block = 0; block < _edges.Length; block++) yield return new(block, _edges[block]);
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

public sealed record ControlFlowGraph
{
    private readonly BlocksByOffset _blocksByOffset;
    // Found on first read: most graphs are never asked. Threads that race find the same answer.
    private ImmutableHashSet<int>? _protectedEntries;
    private ImmutableHashSet<int>? _handlerEntries;
    private ExceptionRegionBlocks? _regionBlocks;
    private ExceptionRegionRanges? _regionRanges;
    private LeaveEdges? _finallyEdges;

    internal ControlFlowGraph(
        CilMethodBody methodBody,
        ImmutableArray<BasicBlock> blocks,
        IReadOnlyDictionary<int, ImmutableArray<int>> successors,
        IReadOnlyDictionary<int, ImmutableArray<int>> predecessors,
        IReadOnlyDictionary<int, ImmutableArray<int>> exceptionalSuccessors,
        IReadOnlyDictionary<int, ImmutableArray<int>> exceptionalPredecessors,
        ImmutableHashSet<int> reachableBlocks)
    {
        MethodBody = methodBody;
        Blocks = blocks;
        Successors = BlockEdgeDictionary.From(successors, blocks.Length);
        Predecessors = BlockEdgeDictionary.From(predecessors, blocks.Length);
        ExceptionalSuccessors = BlockEdgeDictionary.From(exceptionalSuccessors, blocks.Length);
        ExceptionalPredecessors = BlockEdgeDictionary.From(exceptionalPredecessors, blocks.Length);
        ReachableBlocks = reachableBlocks;
        _blocksByOffset = new(blocks);
    }

    public CilMethodBody MethodBody { get; }
    public ImmutableArray<BasicBlock> Blocks { get; }
    public BlockEdgeDictionary Successors { get; }
    public BlockEdgeDictionary Predecessors { get; }
    public BlockEdgeDictionary ExceptionalSuccessors { get; }
    public BlockEdgeDictionary ExceptionalPredecessors { get; }
    public ImmutableHashSet<int> ReachableBlocks { get; }
    public BasicBlock Entry => Blocks[0];

    // The blocks a protected region or a handler starts at, found once for the passes that ask it for every loop.
    public ImmutableHashSet<int> ProtectedEntries => Volatile.Read(ref _protectedEntries) ?? Publish(ref _protectedEntries,
        [.. MethodBody.ExceptionRegions
            .SelectMany(region => new[] { region.TryOffset, region.HandlerOffset })
            .Select(offset => _blocksByOffset.TryGet(offset, out var block) ? block.Index : -1)
            .Where(index => index >= 0)]);

    // The blocks a handler or a filter starts at, found once for the dominance analysis of every domain: control enters
    // them from wherever their protected block throws.
    public ImmutableHashSet<int> HandlerEntries => Volatile.Read(ref _handlerEntries) ?? Publish(ref _handlerEntries,
        [.. MethodBody.ExceptionRegions
            .SelectMany(static region => region.FilterOffset is int filter
                ? new[] { region.HandlerOffset, filter }
                : [region.HandlerOffset])
            .Select(offset => GetBlockAtOffset(offset).Index)]);

    // The regions whose handlers can run. The code of any other may be broken: nothing validates it.
    public IEnumerable<CilExceptionRegion> ReachableRegions => MethodBody.ExceptionRegions
        .Where(region => ReachableBlocks.Contains(GetBlockAtOffset(region.HandlerOffset).Index));

    // The method's exception regions against its blocks, indexed once.
    internal ExceptionRegionBlocks RegionBlocks =>
        Volatile.Read(ref _regionBlocks) ?? Publish(ref _regionBlocks, new ExceptionRegionBlocks(MethodBody, Blocks));

    // The method's exception regions as sorted offset ranges, sorted once.
    internal ExceptionRegionRanges RegionRanges =>
        Volatile.Read(ref _regionRanges) ?? Publish(ref _regionRanges, new ExceptionRegionRanges(MethodBody.ExceptionRegions));

    // Where a leave runs through the finally handlers it exits (FinallyLeaveEdges), which the normal edges skip: for
    // dataflow that follows what a finally reads and stores. Structuring takes a leave and its finally from the
    // method's exception regions instead.
    public BlockEdgeDictionary FinallySuccessors => FinallyEdges.Successors;
    public BlockEdgeDictionary FinallyPredecessors => FinallyEdges.Predecessors;

    // The block control always comes from when it enters this one, or none. The edges alone do not say: the caller enters
    // the method's first block, a throw or a leave enters a handler's or a filter's, and a finally that a leave runs on its
    // way enters the leave's target, whatever branches there too.
    public int? SolePredecessor(int block) =>
        Predecessors[block] is [var only] && block != Entry.Index && !HandlerEntries.Contains(block) && FinallyPredecessors[block].IsEmpty
            ? only
            : null;

    public BasicBlock GetBlock(int index) => Blocks[index];
    public BasicBlock GetBlockAtOffset(int offset) => _blocksByOffset[offset];

    private LeaveEdges FinallyEdges
    {
        get
        {
            if (Volatile.Read(ref _finallyEdges) is { } edges) return edges;
            var (successors, predecessors) = FinallyLeaveEdges.Build(MethodBody, Blocks, _blocksByOffset);
            return Publish(ref _finallyEdges, new(BlockEdgeDictionary.Over(successors), BlockEdgeDictionary.Over(predecessors)));
        }
    }

    private static T Publish<T>(ref T? field, T value)
        where T : class
    {
        Volatile.Write(ref field, value);
        return value;
    }

    private sealed record LeaveEdges(BlockEdgeDictionary Successors, BlockEdgeDictionary Predecessors);

    // Where the conditional branch ending a block goes when taken and when not. A branch to the
    // next instruction has a single successor, which both reach.
    public (int Taken, int NotTaken) GetConditionalTargets(int block) => Successors[block] switch
    {
        [var taken, var notTaken] => (taken, notTaken),
        [var both] => (both, both),
        var successors => throw new InvalidOperationException(
            $"Block {block} has {successors.Length} successors, not the one or two of a conditional branch."),
    };
}
