// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection;

public sealed class RootMapAnalyzer(
    IValueLayoutProvider layouts,
    IStackStorageTypeAnalyzer stackStorage,
    IStackStorageContinuationAnalyzer continuations,
    IStackStorageAnchorPlanner anchors,
    IRootDecisionClassifier rootDecisions,
    ICalleeArgumentRootingClassifier calleeArguments,
    IRootSlotAllocator rootSlots,
    IYoungObjectStoreFinder youngObjectStores,
    INullStackValueFinder nullStackValues,
    IVariableCopyStackValueFinder variableCopies,
    IExceptionalTransferClassifier transfers,
    IFrameAddressFinder frameAddresses,
    IConstructedObjectClassifier constructedObjects,
    IAllocationTemporaryCallClassifier? allocationCalls = null) :
    IRootMapAnalyzer
{
    private readonly IValueLayoutProvider _layouts =
        layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IStackStorageTypeAnalyzer _stackStorage =
        stackStorage ?? throw new ArgumentNullException(nameof(stackStorage));
    private readonly IStackStorageContinuationAnalyzer _continuations =
        continuations ?? throw new ArgumentNullException(nameof(continuations));
    private readonly IStackStorageAnchorPlanner _anchors =
        anchors ?? throw new ArgumentNullException(nameof(anchors));
    private readonly IRootDecisionClassifier _rootDecisions =
        rootDecisions ?? throw new ArgumentNullException(nameof(rootDecisions));
    private readonly ICalleeArgumentRootingClassifier _calleeArguments =
        calleeArguments ?? throw new ArgumentNullException(nameof(calleeArguments));
    private readonly IRootSlotAllocator _rootSlots =
        rootSlots ?? throw new ArgumentNullException(nameof(rootSlots));
    private readonly IAllocationTemporaryCallClassifier? _allocationCalls = allocationCalls;
    private readonly IYoungObjectStoreFinder _youngObjectStores =
        youngObjectStores ?? throw new ArgumentNullException(nameof(youngObjectStores));
    private readonly INullStackValueFinder _nullStackValues =
        nullStackValues ?? throw new ArgumentNullException(nameof(nullStackValues));
    private readonly IVariableCopyStackValueFinder _variableCopies =
        variableCopies ?? throw new ArgumentNullException(nameof(variableCopies));
    private readonly IExceptionalTransferClassifier _transfers = transfers ??
        throw new ArgumentNullException(nameof(transfers));
    private readonly IFrameAddressFinder _frameAddresses = frameAddresses ??
        throw new ArgumentNullException(nameof(frameAddresses));
    private readonly IConstructedObjectClassifier _constructedObjects = constructedObjects ??
        throw new ArgumentNullException(nameof(constructedObjects));

    public MethodRootMap Analyze(RootMapAnalysisRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Method);
        ArgumentNullException.ThrowIfNull(request.AllocatingMethods);
        ArgumentNullException.ThrowIfNull(request.AllocatingConstructedMethods);
        return AnalyzeCore(
            request.Method,
            request.AllocatingMethods,
            request.AllocatingConstructedMethods);
    }

    private MethodRootMap AnalyzeCore(
        ManagedMethodBody method,
        IMembership<EntityKey> allocatingMethods,
        IMembership<string> allocatingConstructedMethods)
    {
        var graph = method.ControlFlow.Graph;
        var blockInstructions = graph.Blocks.ToImmutableDictionary(
            block => block.Index,
            block => block.Instructions);
        var instructionBlocks = blockInstructions
            .SelectMany(pair => pair.Value.Select(instruction =>
                (instruction.Offset, Block: pair.Key)))
            .ToImmutableDictionary(pair => pair.Offset, pair => pair.Block);
        var (liveAfter, liveIntoHandlers) = AnalyzeVariableLiveness(method, blockInstructions);
        var exposed = AnalyzeAddressExposure(method, blockInstructions);
        ImmutableArray<RootSource> persistent =
            [.. GetPersistentManagedAddressArgumentRoots(method), .. GetPinnedLocalRoots(method)];
        var safepoints = new List<SafepointRootMap>();
        var selected = new List<(CilInstruction Instruction, ImmutableArray<CliValueKind> Stack, int CalleeRooted,
            int? ThrowingBlock)>();
        foreach (var instruction in method.Body.Instructions)
        {
            if (!method.ControlFlow.InstructionEntryStacks.TryGetValue(
                    instruction.Offset, out var entryStack) ||
                !instructionBlocks.TryGetValue(instruction.Offset, out var block) ||
                !_rootDecisions.Decide(new(
                    method,
                    block,
                    instruction,
                    allocatingMethods,
                    allocatingConstructedMethods)))
            {
                continue;
            }

            var calleeRooted = _calleeArguments.Classify(new(
                method,
                block,
                instruction,
                allocatingMethods,
                allocatingConstructedMethods));
            // A point decided only because what it throws may reach a handler here collects only on the way there.
            var throwsOnly = !_rootDecisions.Decide(new(
                method,
                block,
                instruction,
                allocatingMethods,
                allocatingConstructedMethods)
            { IgnoresHandlers = true });
            selected.Add((instruction, entryStack, calleeRooted, throwsOnly ? block : null));
        }
        var storage = selected.Count == 0
            ? StackStorageAnalysis.Empty
            : _stackStorage.Analyze(method);
        // A null an ldnull pushed or a literal an ldstr pushed is no root: the collector never needs to see it.
        var points = selected.Select(static point => point.Instruction.Offset).ToHashSet();
        var nulls = _nullStackValues.Find(method, points);
        var copies = _variableCopies.Find(method, points);
        var frameAddresses = _frameAddresses.Find(method, points);
        var pending = new List<(CilInstruction Instruction, ImmutableHashSet<RootSource> Roots,
            ImmutableHashSet<RootSource>? Kept)>();
        var demands = ImmutableDictionary.CreateBuilder<int, ImmutableHashSet<StackStorageAnchor>>();
        foreach (var (instruction, entryStack, calleeRooted, throwingBlock) in selected)
        {
            var roots = liveAfter[instruction.Offset].ToBuilder();
            var demanded = ImmutableHashSet.CreateBuilder<StackStorageAnchor>();
            roots.UnionWith(persistent);
            if (exposed.TryGetValue(instruction.Offset, out var exposedRoots)) roots.UnionWith(exposedRoots);
            if (storage.Locals.TryGetValue(instruction.Offset, out var localTypes))
            {
                foreach (var localIndex in roots
                             .Where(source => source.Kind == RootSourceKind.ManagedAddressLocal)
                             .Select(source => source.Index).ToArray())
                {
                    AddAnchorDemands(method, instruction, localTypes[localIndex],
                        new(StackStorageLocationKind.Local, localIndex), demanded);
                }
            }
            // Nor is a copy of a variable that is a root here itself: the variable's slot keeps the object.
            var rooted = nulls.GetValueOrDefault(instruction.Offset, []);
            if (copies.TryGetValue(instruction.Offset, out var copied))
                rooted = rooted.Union(copied.Where(copy => roots.Contains(copy.Value)).Select(static copy => copy.Key));
            AddStackRoots(roots, entryStack, calleeRooted, rooted);
            if (storage.Entries.TryGetValue(instruction.Offset, out var stackTypes))
            {
                AddEmbeddedStackRoots(method, instruction, entryStack, stackTypes, calleeRooted, roots);
                for (var index = 0; index < stackTypes.Length; index++)
                {
                    AddAnchorDemands(method, instruction, stackTypes[index],
                        new(StackStorageLocationKind.EvaluationStack, index), demanded);
                }
            }
            // Nor is an address in a frame: it keeps no object alive.
            roots.ExceptWith(frameAddresses.GetValueOrDefault(instruction.Offset, []));
            // What a throw-only point must still publish: what its handlers read, and storage that stays a root wherever
            // its address reaches.
            var kept = throwingBlock is { } thrower
                ? liveIntoHandlers[thrower].Union(persistent).Union(exposedRoots ?? [])
                : null;
            pending.Add((instruction, roots.ToImmutable(), kept));
            if (demanded.Count != 0) demands.Add(instruction.Offset, demanded.ToImmutable());
        }

        var anchorPlan = demands.Count == 0 ? StackStorageAnchorPlan.Empty :
            _anchors.Plan(new(method, storage, demands.ToImmutable()));
        var anchorSlots = anchorPlan.Anchors.Select((anchor, index) => (anchor, index))
            .ToDictionary(item => item.anchor, item => item.index);
        foreach (var (instruction, ordinaryRoots, kept) in pending)
        {
            var roots = ordinaryRoots.ToBuilder();
            if (demands.TryGetValue(instruction.Offset, out var demanded))
            {
                foreach (var anchor in demanded)
                    roots.Add(new(RootSourceKind.StackStorageAnchor, anchorSlots[anchor]));
            }
            var orderedRoots = Order(roots);
            var constructorRoots = ImmutableArray<RootSource>.Empty;
            if (instruction.Operation == CilOperation.NewObject &&
                _constructedObjects.Classify(instruction) &&
                IsAllocatingConstructor(
                    instruction,
                    allocatingMethods,
                    allocatingConstructedMethods) ||
                _allocationCalls?.Classify(instruction) == true)
            {
                roots.Add(new RootSource(RootSourceKind.AllocationTemporary, 0));
                constructorRoots = Order(roots);
            }

            safepoints.Add(new SafepointRootMap(
                instruction.Offset,
                orderedRoots,
                constructorRoots)
            {
                // Anchors stay published: they hold storage a managed address may still reach.
                Deferrable = kept is null || !constructorRoots.IsEmpty ? [] :
                    [.. orderedRoots.Where(source => source.Kind != RootSourceKind.StackStorageAnchor && !kept.Contains(source))],
            });
        }

        var byOffset = safepoints.ToImmutableDictionary(safepoint => safepoint.IlOffset);
        return new MethodRootMap(
            method.Method.Definition.Key,
            _rootSlots.Allocate(safepoints),
            byOffset)
        {
            AnchorPlan = anchorPlan,
            UnrecordedStores = _youngObjectStores.Find(method, byOffset),
        };
    }

    // What is live after each instruction (on its normal and exceptional paths both), and what each block's handlers
    // read on entry.
    private (ImmutableDictionary<int, ImmutableHashSet<RootSource>> LiveAfter,
        ImmutableDictionary<int, ImmutableHashSet<RootSource>> LiveIntoHandlers)
        AnalyzeVariableLiveness(
            ManagedMethodBody method,
            ImmutableDictionary<int, ImmutableArray<CilInstruction>> blockInstructions)
    {
        var graph = method.ControlFlow.Graph;
        var flow = _continuations.Analyze(method);
        var blockLiveIn = graph.Blocks.ToDictionary(
            block => block.Index,
            _ => ImmutableHashSet<RootSource>.Empty);
        var liveAfter = new Dictionary<int, ImmutableHashSet<RootSource>>();
        var blocks = graph.Blocks
            .OrderByDescending(block => block.Index)
            .ToArray();
        bool changed;
        do
        {
            changed = false;
            foreach (var block in blocks)
            {
                var live = flow.Normal[block.Index]
                    .SelectMany(successor => blockLiveIn[successor.Block])
                    .ToImmutableHashSet();
                var instructions = blockInstructions[block.Index];
                for (var index = instructions.Length - 1; index >= 0; index--)
                {
                    var instruction = instructions[index];
                    if (_transfers.MayTransfer(instruction))
                    {
                        // A throwing filter is rejected before later stores run.
                        live = live.Union(flow.Exceptional[block.Index]
                            .SelectMany(successor => blockLiveIn[successor.Block]));
                    }
                    liveAfter[instruction.Offset] = live;
                    live = Transfer(method, instruction, live);
                }

                if (!blockLiveIn[block.Index].SetEquals(live))
                {
                    blockLiveIn[block.Index] = live;
                    changed = true;
                }
            }
        }
        while (changed);

        var liveIntoHandlers = graph.Blocks.ToImmutableDictionary(
            block => block.Index,
            block => flow.Exceptional[block.Index].SelectMany(successor => blockLiveIn[successor.Block]).ToImmutableHashSet());
        return (liveAfter.ToImmutableDictionary(), liveIntoHandlers);
    }

    // A local or an argument whose address is taken can be read and written
    // through whatever holds that address: a byref, a span over it or a ref
    // struct that keeps one, here or in a callee, long after the last load of
    // the storage itself. Ref safety keeps each holder within this method, so
    // the storage stays a root at every safepoint its address reaches; its
    // frame starts zeroed.
    private ImmutableDictionary<int, ImmutableHashSet<RootSource>> AnalyzeAddressExposure(
        ManagedMethodBody method,
        ImmutableDictionary<int, ImmutableArray<CilInstruction>> blockInstructions)
    {
        var exposures = method.Body.Instructions
            .Select(instruction => (instruction.Offset, Sources: Exposes(method, instruction)))
            .Where(exposure => !exposure.Sources.IsEmpty)
            .ToImmutableDictionary(exposure => exposure.Offset, exposure => exposure.Sources);
        if (exposures.IsEmpty) return ImmutableDictionary<int, ImmutableHashSet<RootSource>>.Empty;

        var graph = method.ControlFlow.Graph;
        var flow = _continuations.Analyze(method);
        var exposedIn = graph.Blocks.ToDictionary(block => block.Index, _ => ImmutableHashSet<RootSource>.Empty);
        var exposedAfter = new Dictionary<int, ImmutableHashSet<RootSource>>();
        var blocks = graph.Blocks.OrderBy(block => block.Index).ToArray();
        bool changed;
        do
        {
            changed = false;
            foreach (var block in blocks)
            {
                var exposed = exposedIn[block.Index];
                foreach (var instruction in blockInstructions[block.Index])
                {
                    if (exposures.TryGetValue(instruction.Offset, out var sources)) exposed = exposed.Union(sources);
                    exposedAfter[instruction.Offset] = exposed;
                }
                // Exposure only grows along a block, so its last set covers
                // every instruction that can throw to a handler.
                foreach (var successor in flow.Normal[block.Index].Concat(flow.Exceptional[block.Index]))
                {
                    var merged = exposedIn[successor.Block].Union(exposed);
                    if (merged.Count == exposedIn[successor.Block].Count) continue;
                    exposedIn[successor.Block] = merged;
                    changed = true;
                }
            }
        }
        while (changed);

        return exposedAfter.ToImmutableDictionary();
    }

    private ImmutableArray<RootSource> Exposes(ManagedMethodBody method, CilInstruction instruction) =>
        instruction.Operation switch
        {
            CilOperation.LoadLocalAddress => SourcesFor(RootSourceKind.Local, ((CilOperand.Index)instruction.Operand).Value,
                method.Body.LocalSignatureTypes[((CilOperand.Index)instruction.Operand).Value]),
            CilOperation.LoadArgumentAddress => SourcesFor(RootSourceKind.Argument, ((CilOperand.Index)instruction.Operand).Value,
                method.Method.GetArgumentTypes()[((CilOperand.Index)instruction.Operand).Value]),
            _ => [],
        };

    private ImmutableHashSet<RootSource> Transfer(
        ManagedMethodBody method,
        CilInstruction instruction,
        ImmutableHashSet<RootSource> liveAfter)
    {
        if (instruction.Operand is not CilOperand.Index index)
        {
            return liveAfter;
        }

        var sources = instruction.Operation switch
        {
            CilOperation.LoadArgument or CilOperation.LoadArgumentAddress or
                CilOperation.StoreArgument =>
                SourcesFor(
                    RootSourceKind.Argument,
                    index.Value,
                    method.Method.GetArgumentTypes()[index.Value]),
            CilOperation.LoadLocal or CilOperation.LoadLocalAddress or
                CilOperation.StoreLocal =>
                SourcesFor(
                    RootSourceKind.Local,
                    index.Value,
                    method.Body.LocalSignatureTypes[index.Value]),
            _ => [],
        };
        if (sources.IsEmpty)
        {
            return liveAfter;
        }
        return instruction.Operation is CilOperation.StoreLocal or CilOperation.StoreArgument
            ? liveAfter.Except(sources)
            : liveAfter.Union(sources);
    }

    private static bool IsAllocatingConstructor(
        CilInstruction instruction,
        IMembership<EntityKey> allocatingMethods,
        IMembership<string> allocatingConstructedMethods)
    {
        if (instruction.Operand is CilOperand.Entity constructor)
        {
            return allocatingMethods.Contains(constructor.Key);
        }

        var constructorMethod = ((CilOperand.MethodInstance)instruction.Operand).Value;
        return constructorMethod.IsConstructed
            ? allocatingConstructedMethods.Contains(constructorMethod.CanonicalName)
            : allocatingMethods.Contains(constructorMethod.Definition.Key);
    }

    // A pinned local keeps what it holds alive until it is overwritten, though
    // the code reads it only to take an address; it is zero until stored.
    private ImmutableArray<RootSource> GetPinnedLocalRoots(ManagedMethodBody method) =>
        [.. method.Body.PinnedLocals.Order().SelectMany(local =>
            SourcesFor(RootSourceKind.Local, local, method.Body.LocalSignatureTypes[local]))];

    // A byref argument, a value type's receiver among them, stays a root for
    // the whole call, keeping the object it points into alive. What it
    // addresses is not this method's to publish: heap storage is traced through
    // its object, and frame storage through its frame's reference map.
    private ImmutableArray<RootSource> GetPersistentManagedAddressArgumentRoots(
        ManagedMethodBody method)
    {
        var parameters = method.Method.GetArgumentTypes();
        return [.. parameters.SelectMany((type, index) => type.StackKind == CliValueKind.ManagedAddress
            ? SourcesFor(RootSourceKind.Argument, index, type)
            : [])];
    }

    private ImmutableArray<RootSource> SourcesFor(
        RootSourceKind kind,
        int index,
        CliTypeIdentity type)
    {
        return type.StackKind == CliValueKind.ManagedAddress
            ? [new RootSource(AddressKind(kind), index)]
            : ReferenceSourcesForStorage(kind, index, type);
    }

    // The references a value on the stack holds, but for the arguments a callee that roots its parameters takes
    // (calleeRooted, the top of the stack): it copies a value-type parameter it keeps across its own safepoints into its
    // own frame before the first of them, as it publishes an object reference (AddStackRoots).
    private void AddEmbeddedStackRoots(
        ManagedMethodBody method,
        CilInstruction instruction,
        ImmutableArray<CliValueKind> stack,
        ImmutableArray<StackStorageType> stackTypes,
        int calleeRooted,
        ImmutableHashSet<RootSource>.Builder roots)
    {
        for (var stackIndex = 0; stackIndex < stackTypes.Length; stackIndex++)
        {
            // A byref on the stack is a root of its own (AddStackRoots).
            if (stack[stackIndex] != CliValueKind.ValueType || stackIndex >= stack.Length - calleeRooted) continue;
            if (stackTypes[stackIndex].Type is not { } type)
            {
                if (!stackTypes[stackIndex].BackingCovered && !stackTypes[stackIndex].CompleteBackingKnown)
                {
                    throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.InvalidCil,
                        "live stack storage identity is unresolved at a collection safepoint",
                        method.Method.Definition.Name, instruction.Offset));
                }
                continue;
            }

            roots.UnionWith(ReferenceSourcesForStorage(RootSourceKind.EvaluationStack, stackIndex, type));
        }
    }

    private void AddAnchorDemands(
        ManagedMethodBody method,
        CilInstruction instruction,
        StackStorageType storage,
        StackStorageLocation location,
        ImmutableHashSet<StackStorageAnchor>.Builder demands)
    {
        if (location.Kind == StackStorageLocationKind.Local && storage.Type is null &&
            !storage.BackingCovered && !storage.CompleteBackingKnown)
        {
            throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.InvalidCil,
                "live storage identity is unresolved at a collection safepoint",
                method.Method.Definition.Name, instruction.Offset));
        }
        foreach (var backing in storage.CapturedBackings)
        {
            var pointee = storage.Type?.StackKind == CliValueKind.ManagedAddress
                ? storage.Type.ElementType : storage.Type;
            if (backing.Equals(pointee) ||
                ReferenceSourcesForStorage(RootSourceKind.StackStorageAnchor, 0, backing).IsEmpty)
                continue;
            if (!storage.CompleteBackingKnown)
            {
                throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.InvalidCil,
                    "live storage backing is incomplete at a collection safepoint",
                    method.Method.Definition.Name, instruction.Offset));
            }
            demands.Add(new(location, backing));
        }
    }

    // The references a storage of the type holds: itself, or a value's
    // reference fields at their offsets.
    private ImmutableArray<RootSource> ReferenceSourcesForStorage(
        RootSourceKind kind,
        int index,
        CliTypeIdentity type) => type.StackKind switch
        {
            CliValueKind.ManagedReference => [new RootSource(kind, index)],
            CliValueKind.ValueType =>
            [.. _layouts.GetValueLayout(type).ReferenceOffsets.Select(
                offset => new RootSource(kind, index, offset))],
            _ => [],
        };

    private static void AddStackRoots(
        ImmutableHashSet<RootSource>.Builder roots,
        ImmutableArray<CliValueKind> stack,
        int calleeRooted,
        ImmutableHashSet<int> nulls)
    {
        for (var index = 0; index < stack.Length; index++)
        {
            // The callee roots the object references it takes; addresses keep
            // their roots for the storage they point into.
            if (stack[index] == CliValueKind.ManagedReference && index < stack.Length - calleeRooted && !nulls.Contains(index))
            {
                roots.Add(new RootSource(RootSourceKind.EvaluationStack, index));
            }
            else if (stack[index] == CliValueKind.ManagedAddress)
            {
                roots.Add(new RootSource(
                    RootSourceKind.ManagedAddressEvaluationStack,
                    index));
            }
        }
    }

    private static RootSourceKind AddressKind(RootSourceKind kind) =>
        kind == RootSourceKind.Argument
            ? RootSourceKind.ManagedAddressArgument
            : RootSourceKind.ManagedAddressLocal;

    private static ImmutableArray<RootSource> Order(
        IEnumerable<RootSource> roots) => [
        ..roots
            .OrderBy(source => source.Kind)
            .ThenBy(source => source.Index)
            .ThenBy(source => source.ByteOffset)
    ];
}
