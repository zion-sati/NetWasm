// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal sealed class ReachableMethodAnalyzer(
    IMethodBodyReader methodBodies,
    ITypeRepository types,
    IFieldRepository fields,
    IMethodRepository methods,
    IMethodSpecializer specializer,
    IManagedMethodOptimizer optimizer,
    IMethodBodyProver proofs,
    IArrayStoreProver arrayStores,
    IImplicitExceptionDiscovery exceptionDiscovery,
    ITypedStackValidatorFactory stackValidators,
    IControlFlowGraphBuilder graphBuilder,
    IReachabilityInstructionAnalyzer instructionAnalyzer,
    TypeSwitches.ITypeSwitchPartitioner typeSwitches,
    IExecutionStackCheckClassifier? stackChecks = null) : IReachableMethodAnalyzer
{
    public ReachableMethodAnalysis Analyze(ReachableMethodRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        // The specializer's first rule validates the original method's stacks, so its folding
        // cannot conceal invalid ones.
        var body = request.RewrittenBody ?? specializer.Rewrite(methodBodies.ReadMethodBody(request.Method) with
        {
            MethodInstance = request.Method,
        });
        // A body a whole-program reduction rewrote plans its proofs again, for the instructions it now has.
        // A body whose virtual await a reduction turned back into reads of the task through its address
        // (VirtualDirectCallProgramReducer) is optimized again, so those reads inline and the task splits.
        // So is one whose GetType() a reduction named exactly (SoleAllocatedTypeProgramReducer): the branch it
        // decides goes, and struct locals and arguments that only that branch kept whole split. So is one a reduction
        // asks to be (OptimizesAgain), as an attribute query's answer, an empty array a foreach goes over.
        var optimizedAgain = request.RewrittenBody is not null &&
            (body.OptimizesAgain || ReadsAwaitedTaskAtAddress(body) || NamesObjectTypeExactly(body));
        // A body optimized again drops its first optimization's proofs: the rules that renumber instructions
        // (ConstantShuffleRewriter, ConditionalSelectRewriter and the others) run only on a body without them, and the
        // pipeline proves the final instructions again at its end.
        if (optimizedAgain)
        {
            body = body with { ArrayBoundsProof = null, IntegerCheckProof = null, ArrayStoreProof = null };
        }
        var graph = graphBuilder.Build(body);
        var validated = stackValidators.Create(types, fields, methods).Validate(graph);
        var managed = new ManagedMethodBody(request.Method, validated);
        var optimized = request.RewrittenBody is null || optimizedAgain
            ? optimizer.Optimize(managed)
            : proofs.Prove(body);
        var original = body;
        var originalGraph = graph;
        if (!ReferenceEquals(optimized, body))
        {
            body = optimized;
            graph = graphBuilder.Build(body);
            validated = stackValidators.Create(types, fields, methods).Validate(graph);
            managed = new(request.Method, validated);
        }
        // What only unreachable code names is not reached (UnreachableCodeEraser).
        var unoptimized = ReferenceEquals(original, body);
        var reachable = UnreachableCodeEraser.Erase(body, graph);
        if (!ReferenceEquals(reachable, body))
        {
            body = reachable;
            graph = graphBuilder.Build(body);
            validated = stackValidators.Create(types, fields, methods).Validate(graph);
            managed = new(request.Method, validated);
        }
        // A final body that checks the execution stack is counted as it runs (ExecutionStackCheckClassifier); the graph
        // is built again only for the few that change.
        if (stackChecks is not null && stackChecks.ChecksExecutionStack(request.Method, body) != body.ChecksExecutionStack)
        {
            body = body with { ChecksExecutionStack = !body.ChecksExecutionStack };
            graph = graphBuilder.Build(body);
            validated = stackValidators.Create(types, fields, methods).Validate(graph);
            managed = new(request.Method, validated);
        }
        // A comparison with typeof(X) holds back the facts of its typeof and of the code its equal edge guards until X's Type
        // object can exist (TypeSwitches.TypeSwitchPartition): each instruction's facts go to its group.
        var partition = typeSwitches.Partition(graph);
        var groupCount = partition?.Groups.Length ?? 0;
        // Erasure keeps the terminators that shape unreachable blocks; they never run, so they throw nothing. The stores
        // this final body makes into arrays of their exact element type are found on its own entry stacks, as emission
        // finds them; the proof is discovery's alone.
        var exceptions = Parts<ReachabilityExceptionRequirement>(groupCount);
        var proved = arrayStores.Prove(body, validated.InstructionEntryStacks);
        var indexes = partition is null ? null : new System.Collections.Generic.Dictionary<int, int>(body.Instructions.Length);
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var instruction = body.Instructions[index];
            indexes?.Add(instruction.Offset, index);
            if (!validated.InstructionEntryStacks.ContainsKey(instruction.Offset)) continue;
            exceptions[Group(partition, index)].AddRange(exceptionDiscovery.Discover(proved, instruction));
        }
        // A handler runs only when its try holds reachable code: the structurer lays out no other region.
        var regions = Parts<CilExceptionRegion>(groupCount);
        foreach (var region in body.ExceptionRegions)
        {
            if (!graph.ReachableBlocks.Contains(graph.GetBlockAtOffset(region.HandlerOffset).Index)) continue;
            regions[partition is null ? 0 : partition.Instructions[indexes![region.HandlerOffset]]].Add(region);
        }
        var catchTypes = regions[0]
            .Where(region => region.CatchType is not null)
            .Select(region => region.CatchType!.Value)
            .ToImmutableArray();
        var instructions = instructionAnalyzer.Analyze(partition is null
            ? new(request.Method, body)
            : new(request.Method, body) { Groups = partition.Instructions, GroupCount = groupCount });
        var (required, guardedRequired) = RemovedConstructions(
            request.Method,
            unoptimized ? body : UnreachableCodeEraser.Erase(original, originalGraph),
            body,
            instructions);
        var analysis = new ReachableMethodAnalysis(
            request.Method,
            managed,
            catchTypes,
            exceptions[0].ToImmutable(),
            instructions)
        {
            ReachableRegions = regions[0].ToImmutable(),
            OptimizedAgain = optimizedAgain,
            RequiredTypes = Unplaced(required, guardedRequired, partition),
            TypeSwitchGroups = partition is null ? [] : Groups(partition, instructions, exceptions, regions, guardedRequired),
            TypeSwitchOffsets = partition is null ? ImmutableDictionary<int, int>.Empty : Offsets(body, partition),
        };
        // Fingerprinted here, on the worker, rather than as the closure applies it.
        return analysis with { Contribution = MethodContributionFingerprint.Of(analysis) };
    }

    // Managed optimization may remove an allocation (an unused newobj); the types the original body's reachable code
    // constructed and the optimized one does not stay required. The original body is analyzed again only when a newobj
    // went. A type only a comparison's guarded code constructed is required once that comparison's type is (by type: the
    // original's comparisons are not the optimized body's), and with the unguarded ones where the optimized body no
    // longer compares with that type.
    private (ImmutableArray<CliTypeIdentity> Unguarded, ImmutableDictionary<CliTypeIdentity, ImmutableArray<CliTypeIdentity>> Guarded)
        RemovedConstructions(
        MethodInstanceModel method,
        CilMethodBody original,
        CilMethodBody optimized,
        ReachabilityInstructionAnalysis optimizedFacts)
    {
        var none = ImmutableDictionary<CliTypeIdentity, ImmutableArray<CliTypeIdentity>>.Empty;
        if (ReferenceEquals(original, optimized) || Count(optimized) >= Count(original))
        {
            return ([], none);
        }

        var partition = typeSwitches.Partition(graphBuilder.Build(original));
        var before = instructionAnalyzer.Analyze(partition is null
            ? new(method, original)
            : new(method, original) { Groups = partition.Instructions, GroupCount = partition.Groups.Length });
        var after = new System.Collections.Generic.HashSet<CliTypeIdentity>();
        foreach (var facts in optimizedFacts.Guarded.Prepend(optimizedFacts))
        {
            after.UnionWith(facts.ConstructedTypes);
            after.UnionWith(facts.AllocatedTypes);
        }
        var unguarded = Removed(before).ToHashSet();
        var guarded = new System.Collections.Generic.Dictionary<CliTypeIdentity, System.Collections.Generic.HashSet<CliTypeIdentity>>();
        for (var group = 0; group < before.Guarded.Length; group++)
        {
            var type = partition!.Groups[group].Site.Type;
            if (!guarded.TryGetValue(type, out var set)) guarded.Add(type, set = []);
            set.UnionWith(Removed(before.Guarded[group]).Where(removed => !unguarded.Contains(removed)));
        }
        return ([.. unguarded], guarded.Where(pair => pair.Value.Count > 0)
            .ToImmutableDictionary(pair => pair.Key, pair => pair.Value.ToImmutableArray()));

        System.Collections.Generic.IEnumerable<CliTypeIdentity> Removed(ReachabilityInstructionAnalysis facts) =>
            facts.ConstructedTypes.Concat(facts.AllocatedTypes).Where(type => !after.Contains(type)).Distinct();

        static int Count(CilMethodBody body) =>
            body.Instructions.Count(instruction => instruction.Operation == CilOperation.NewObject);
    }

    // The required types with those of guarded code whose type no comparison of the optimized body names.
    private static ImmutableArray<CliTypeIdentity> Unplaced(ImmutableArray<CliTypeIdentity> required,
        ImmutableDictionary<CliTypeIdentity, ImmutableArray<CliTypeIdentity>> guarded, TypeSwitches.TypeSwitchPartition? partition)
    {
        if (guarded.IsEmpty) return required;
        var compared = partition?.Groups.Select(group => group.Site.Type).ToHashSet() ?? [];
        return [.. required.Concat(guarded.Where(pair => !compared.Contains(pair.Key)).SelectMany(pair => pair.Value)).Distinct()];
    }

    private static int Group(TypeSwitches.TypeSwitchPartition? partition, int index) =>
        partition is null ? 0 : partition.Instructions[index];

    private static ImmutableArray<T>.Builder[] Parts<T>(int groups)
    {
        var parts = new ImmutableArray<T>.Builder[groups + 1];
        for (var part = 0; part < parts.Length; part++) parts[part] = ImmutableArray.CreateBuilder<T>();
        return parts;
    }

    // Each comparison's group with its facts. A type only a comparison's guarded code constructed before optimization
    // goes with the first group that compares with that type; with none, it is required with the unguarded ones.
    private static ImmutableArray<TypeSwitches.TypeSwitchGroup> Groups(TypeSwitches.TypeSwitchPartition partition,
        ReachabilityInstructionAnalysis instructions, ImmutableArray<ReachabilityExceptionRequirement>.Builder[] exceptions,
        ImmutableArray<CilExceptionRegion>.Builder[] regions,
        ImmutableDictionary<CliTypeIdentity, ImmutableArray<CliTypeIdentity>> required)
    {
        var groups = ImmutableArray.CreateBuilder<TypeSwitches.TypeSwitchGroup>(partition.Groups.Length);
        var placed = new System.Collections.Generic.HashSet<CliTypeIdentity>();
        for (var group = 0; group < partition.Groups.Length; group++)
        {
            var shape = partition.Groups[group];
            groups.Add(new(shape.Site, shape.Parent, instructions.Guarded[group], exceptions[group + 1].ToImmutable(),
                regions[group + 1].ToImmutable())
            {
                RequiredTypes = placed.Add(shape.Site.Type) && required.TryGetValue(shape.Site.Type, out var types) ? types : [],
            });
        }
        return groups.MoveToImmutable();
    }

    // The group of each instruction a comparison guards, by offset.
    private static ImmutableDictionary<int, int> Offsets(CilMethodBody body, TypeSwitches.TypeSwitchPartition partition)
    {
        var offsets = ImmutableDictionary.CreateBuilder<int, int>();
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            if (partition.Instructions[index] > 0) offsets.Add(body.Instructions[index].Offset, partition.Instructions[index] - 1);
        }
        return offsets.ToImmutable();
    }

    private static bool NamesObjectTypeExactly(CilMethodBody body) =>
        body.Instructions.Any(instruction => CilTypeMaterialization.IsExactObjectType(instruction));

    private static bool ReadsAwaitedTaskAtAddress(CilMethodBody body) => body.Instructions.Any(instruction =>
        instruction is { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance { Value: var method } } &&
        method.Definition.Name is "IsCompletedAt" or "GetResultAt");
}
