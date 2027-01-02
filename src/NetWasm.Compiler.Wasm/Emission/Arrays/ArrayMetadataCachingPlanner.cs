// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

internal sealed class ArrayMetadataCachingPlanner(
    IArgumentSignatureTypeResolver arguments,
    IArrayAccessOriginCollector origins,
    IRepeatedArrayStoreFinder repeatedStores,
    IArrayFirstAccessFinder firstAccesses,
    IArrayLoopEntryReadFinder entryReads) : IArrayMetadataCachingPlanner
{
    private readonly IArgumentSignatureTypeResolver _arguments = arguments ??
        throw new ArgumentNullException(nameof(arguments));
    private readonly IArrayAccessOriginCollector _origins = origins ??
        throw new ArgumentNullException(nameof(origins));
    private readonly IRepeatedArrayStoreFinder _repeatedStores = repeatedStores ??
        throw new ArgumentNullException(nameof(repeatedStores));
    private readonly IArrayFirstAccessFinder _firstAccesses = firstAccesses ??
        throw new ArgumentNullException(nameof(firstAccesses));
    private readonly IArrayLoopEntryReadFinder _entryReads = entryReads ??
        throw new ArgumentNullException(nameof(entryReads));

    public ArrayMetadataCachingPlan Plan(StructuredMethod method, bool enabled, bool hoistNullChecks = false)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (!enabled || !method.ExceptionGroups.IsEmpty)
        {
            return ArrayMetadataCachingPlan.Empty;
        }

        var loopOffsets = new HashSet<int>();
        var loopEntries = new Dictionary<StructuredBlockId, HashSet<int>>();
        var preTested = new HashSet<StructuredBlockId>();
        new LoopOffsetCollection(method, loopEntries, preTested)
            .Walk(method.Body, new(Repeating: false, loopOffsets));
        if (loopOffsets.Count == 0)
        {
            return ArrayMetadataCachingPlan.Empty;
        }

        var candidates = new HashSet<ArrayReferenceSlot>();
        var ranks = new Dictionary<ArrayReferenceSlot, int>();
        foreach (var instruction in method.Header.Instructions)
        {
            if (instruction.Operation is not (CilOperation.LoadLocal or CilOperation.LoadArgument))
            {
                continue;
            }
            var slot = new ArrayReferenceSlot(
                instruction.Operation == CilOperation.LoadArgument,
                CilOperandReader.GetIndex(instruction));
            var type = slot.IsArgument
                ? _arguments.Resolve(method.Header, slot.Index)
                : method.Header.LocalSignatureTypes[slot.Index];
            if (type.Shape == CliTypeShape.SzArray)
            {
                candidates.Add(slot);
            }
            else if (type is { Shape: CliTypeShape.Array, ArrayRank: >= 2 })
            {
                candidates.Add(slot);
                ranks[slot] = type.ArrayRank;
            }
        }
        foreach (var instruction in method.Header.Instructions)
        {
            if (instruction.Operation is CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress)
            {
                candidates.Remove(new(
                    instruction.Operation == CilOperation.LoadArgumentAddress,
                    CilOperandReader.GetIndex(instruction)));
            }
        }

        var accesses = _origins.Collect(method, candidates);

        var selected = accesses.Where(pair => loopOffsets.Contains(pair.Key))
            .Select(pair => pair.Value).ToImmutableHashSet()
            .Except(_repeatedStores.Find(method, accesses, ranks.Keys.ToHashSet()));
        if (selected.IsEmpty)
        {
            return ArrayMetadataCachingPlan.Empty;
        }
        var selectedAccesses = accesses.Where(pair => selected.Contains(pair.Value)).ToImmutableDictionary();
        // A loop whose blocks also occur outside it (a copy that splitting an irreducible cycle placed before the
        // loop) can run one of its accesses before its entry checks anything, so only an exclusive loop checks.
        if (hoistNullChecks && preTested.Count != 0)
        {
            preTested.IntersectWith(StructuredLoopRegions.Collect(method)
                .Where(loop => loop.Exclusive && loop.Region is StructuredLoop { Condition: not null })
                .Select(loop => ((StructuredLoop)loop.Region).Condition!.Block));
        }
        var entryChecks = hoistNullChecks
            ? EntryNullChecks(method, preTested, loopEntries, selectedAccesses)
            : [];
        var proof = method.Header.ArrayBoundsProof is { } candidate &&
            candidate.Describes(method.Header.Instructions, method.Header.Locals, method.Header.LocalSignatureTypes)
            ? candidate
            : null;
        // An earlier access already proves some of these arrays non-null.
        var unproven = entryChecks
            .Select(pair => KeyValuePair.Create(pair.Key, pair.Value
                .Where(check => proof?.ProvesNonNull(check.Offset) != true)
                .Select(check => check.Slot).ToImmutableArray()))
            .Where(pair => !pair.Value.IsEmpty)
            .ToImmutableDictionary();
        var singleRow = selected.Where(slot => !ranks.ContainsKey(slot)).ToImmutableHashSet();
        // Method entry snapshots each argument and each store snapshots its slot, or leaves it to the access after it in its
        // block or to the loop after that block, so the snapshot an access reads is current. Every collector is non-moving,
        // so a snapshot's data address holds until its slot is stored.
        return new(
            [.. selected.OrderBy(slot => slot.IsArgument).ThenBy(slot => slot.Index)],
            selectedAccesses)
        {
            FirstAccesses = _firstAccesses.Find(method, singleRow, selectedAccesses),
            Ranks = ranks.Where(pair => selected.Contains(pair.Key)).ToImmutableDictionary(),
            EntryNullChecks = unproven,
            EntryReads = _entryReads.Find(method, unproven, singleRow, selectedAccesses),
            // A loop's entry checks only what the loop doesn't store, so a slot checked or
            // proven non-null on entry stays non-null for every access in that loop.
            CheckedAccesses = [.. entryChecks.SelectMany(entry => selectedAccesses
                .Where(access => loopEntries[entry.Key].Contains(access.Key) &&
                    entry.Value.Any(check => check.Slot == access.Value))
                .Select(access => access.Key))],
        };
    }

    // Instructions with no effect a caller could observe once a null check
    // ahead of them throws: the method has no handlers, so a store to a local
    // is lost with the frame.
    internal static readonly FrozenSet<CilOperation> Unobservable = new[]
    {
        CilOperation.Nop, CilOperation.LoadLocal, CilOperation.LoadArgument, CilOperation.StoreLocal,
        CilOperation.StoreArgument, CilOperation.LoadInt32, CilOperation.LoadInt64, CilOperation.LoadFloat32,
        CilOperation.LoadFloat64, CilOperation.LoadVector128, CilOperation.LoadNull, CilOperation.Duplicate, CilOperation.Pop,
        CilOperation.Add, CilOperation.Subtract, CilOperation.Multiply, CilOperation.BitwiseAnd,
        CilOperation.BitwiseOr, CilOperation.BitwiseXor, CilOperation.ShiftLeft, CilOperation.ShiftRightSigned,
        CilOperation.ShiftRightUnsigned, CilOperation.Negate, CilOperation.OnesComplement,
        CilOperation.CompareEqual, CilOperation.CompareGreaterThanSigned, CilOperation.CompareGreaterThanUnsigned,
        CilOperation.CompareLessThanSigned, CilOperation.CompareLessThanUnsigned, CilOperation.ConvertInt32,
        CilOperation.ConvertInt32Unsigned, CilOperation.ConvertInt64, CilOperation.ConvertInt64Unsigned,
        CilOperation.ConvertNativeInt, CilOperation.ConvertNativeUInt,
    }.ToFrozenSet();

    // A pre-test loop evaluates its condition first on entry. When the
    // condition's first effect is the null check of a cached array, the loop
    // entry can make that check instead: it throws exactly when the first
    // evaluation would. A length read has no other effect, so the next one
    // can move too; an element access may throw something else first.
    private static ImmutableDictionary<StructuredBlockId, ImmutableArray<(ArrayReferenceSlot Slot, int Offset)>> EntryNullChecks(
        StructuredMethod method,
        HashSet<StructuredBlockId> preTested,
        Dictionary<StructuredBlockId, HashSet<int>> loops,
        ImmutableDictionary<int, ArrayReferenceSlot> accesses)
    {
        var stores = method.Header.Instructions
            .Where(static at => at.Operation is CilOperation.StoreLocal or CilOperation.StoreArgument)
            .ToDictionary(static at => at.Offset,
                static at => new ArrayReferenceSlot(at.Operation == CilOperation.StoreArgument, CilOperandReader.GetIndex(at)));
        var checks = ImmutableDictionary.CreateBuilder<StructuredBlockId, ImmutableArray<(ArrayReferenceSlot Slot, int Offset)>>();
        foreach (var condition in preTested)
        {
            // Each array with the offset of its first access.
            var slots = ImmutableArray.CreateBuilder<(ArrayReferenceSlot Slot, int Offset)>();
            HashSet<ArrayReferenceSlot>? stored = null;
            foreach (var instruction in method.Blocks[condition].Instructions)
            {
                if (accesses.TryGetValue(instruction.Offset, out var slot))
                {
                    // The array a later turn reads may be another one.
                    stored ??= [.. loops[condition].Where(stores.ContainsKey).Select(offset => stores[offset])];
                    if (stored.Contains(slot)) break;
                    if (!slots.Any(check => check.Slot == slot)) slots.Add((slot, instruction.Offset));
                    if (instruction.Operation == CilOperation.LoadArrayLength) continue;
                    break;
                }
                if (!Unobservable.Contains(instruction.Operation)) break;
            }
            if (slots.Count != 0) checks.Add(condition, slots.ToImmutable());
        }
        return checks.ToImmutable();
    }

    // Where a sequence stands: whether it repeats, and the offsets its repeating code adds to.
    private readonly record struct LoopScope(bool Repeating, HashSet<int> Offsets);

    // The offsets of the code that repeats, and each conditional loop's entry offsets, walked without recursion. A
    // conditional loop's body and continue body add to the loop's own offsets, which join the enclosing ones and the
    // loop's entry before its exit body is walked.
    private sealed class LoopOffsetCollection(
        StructuredMethod method,
        Dictionary<StructuredBlockId, HashSet<int>> loopEntries,
        HashSet<StructuredBlockId> preTested) : StructuredSequenceWalker<LoopScope>
    {
        private readonly Stack<HashSet<int>> _loops = new();

        protected override void VisitLeaf(StructuredRegion region, LoopScope scope)
        {
            switch (region)
            {
                case StructuredCode code:
                    Add(code.Occurrence, scope.Repeating, scope.Offsets);
                    break;
                case StructuredSwitch table:
                    Add(table.Head, scope.Repeating, scope.Offsets);
                    break;
            }
        }

        protected override void Enter(StructuredRegion region, LoopScope scope)
        {
            switch (region)
            {
                case StructuredIf conditional:
                    Add(conditional.Condition, scope.Repeating, scope.Offsets);
                    break;
                case StructuredLoop { Condition: { } condition }:
                    preTested.Add(condition.Block);
                    EnterLoop(condition);
                    break;
                case StructuredPostTestLoop loop:
                    EnterLoop(loop.Condition);
                    break;
                case StructuredDispatcher dispatcher:
                    foreach (var block in dispatcher.Blocks) Add(block.Occurrence, true, scope.Offsets);
                    break;
            }
        }

        protected override LoopScope EnterBody(StructuredRegion region, int index, LoopScope scope)
        {
            switch (region)
            {
                case StructuredLoop { Condition: not null } when index < 2:
                    return new(true, _loops.Peek());
                case StructuredLoop { Condition: { } condition }:
                    LeaveLoop(condition, scope);
                    return scope;
                case StructuredPostTestLoop when index < 2:
                    return new(true, _loops.Peek());
                case StructuredPostTestLoop loop:
                    LeaveLoop(loop.Condition, scope);
                    return scope;
                // Like a dispatcher, an unconditional loop has no entry condition to check arrays before; its
                // body repeats. Its continue and exit bodies are empty (StructuredTargetValidator).
                case StructuredLoop:
                    return scope with { Repeating = true };
                // Like an unconditional loop, its body repeats.
                case StructuredLabeledLoop:
                    return scope with { Repeating = true };
                default:
                    return scope;
            }
        }

        private void EnterLoop(StructuredBlockOccurrence condition)
        {
            _loops.Push(method.Blocks[condition.Block].Instructions.Select(value => value.Offset).ToHashSet());
        }

        private void LeaveLoop(StructuredBlockOccurrence condition, LoopScope scope)
        {
            var current = _loops.Pop();
            scope.Offsets.UnionWith(current);
            if (loopEntries.TryGetValue(condition.Block, out var existing)) existing.UnionWith(current);
            else loopEntries.Add(condition.Block, current);
        }

        private void Add(StructuredBlockOccurrence occurrence, bool inLoop, HashSet<int> offsets)
        {
            if (inLoop)
                offsets.UnionWith(method.Blocks[occurrence.Block].Instructions.Select(value => value.Offset));
        }
    }
}
