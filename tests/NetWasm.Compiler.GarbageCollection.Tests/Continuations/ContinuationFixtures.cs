// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.GarbageCollection.Continuations;

namespace NetWasm.Compiler.GarbageCollection.Tests.Continuations;

// Methods with exception regions; block and region offsets count instructions, one byte each.
internal static class ContinuationFixtures
{
    private static readonly AssemblyIdentity Assembly = new("StorageContinuations");
    private static readonly EntityKey TypeKey = new(Assembly, 0x02000001);
    private static readonly EntityKey MethodKey = new(Assembly, 0x06000001);
    private static readonly EntityKey CallKey = new(Assembly, 0x06000002);
    private static readonly CliTypeIdentity Void = CliTypeIdentity.FromStackKind(CliValueKind.Void);

    internal static StackStorageFlowEdge Reset(ManagedMethodBody method, int offset) => new(Block(method, offset), true);

    internal static BasicBlock[] Blocks(ManagedMethodBody method, params int[] offsets) =>
        [.. offsets.Select(method.ControlFlow.Graph.GetBlockAtOffset)];

    // A flow over the method: what the caller gives, the graph's own edges, and nothing exceptional.
    internal static ExceptionFlow Flow(ManagedMethodBody method, IReadOnlyDictionary<int, int[]> chains,
        IReadOnlyDictionary<int, int[]>? cleanupChains = null, IReadOnlyDictionary<int, int[]>? cleanupEnds = null,
        IReadOnlyDictionary<int, int[]>? filterBlocks = null, params int[] throwing)
    {
        var graph = method.ControlFlow.Graph;
        var regions = method.Body.ExceptionRegions;
        return new(graph, regions, chains, cleanupChains ?? new Dictionary<int, int[]>(), PerRegion(cleanupEnds), PerRegion(filterBlocks),
            Blocks(method, throwing).Select(block => block.Index).ToHashSet(),
            graph.Blocks.ToDictionary(block => block.Index,
                block => graph.Successors[block.Index].Select(index => new StackStorageFlowEdge(index, false)).ToHashSet()),
            graph.Blocks.ToDictionary(block => block.Index, _ => new HashSet<StackStorageFlowEdge>()));

        IReadOnlyList<BasicBlock>[] PerRegion(IReadOnlyDictionary<int, int[]>? offsets) =>
            [.. regions.Select((_, index) => offsets?.GetValueOrDefault(index) is { } starts ? Blocks(method, starts) : [])];
    }

    // The offsets each block's edges lead to.
    internal static int[] Targets(ManagedMethodBody method, HashSet<StackStorageFlowEdge> edges) =>
        [.. edges.Select(edge => method.ControlFlow.Graph.GetBlock(edge.Block).StartOffset).Order()];

    internal static int Block(ManagedMethodBody method, int offset) =>
        method.ControlFlow.Graph.GetBlockAtOffset(offset).Index;

    internal static void AssertEdges(ManagedMethodBody method,
        ImmutableDictionary<int, ImmutableArray<StackStorageFlowEdge>> edges,
        int origin, bool reset, params int[] targets) =>
        Assert.Equal(targets.Select(offset => new StackStorageFlowEdge(Block(method, offset), reset))
            .OrderBy(edge => edge.Block).ToArray(), edges[Block(method, origin)].ToArray());

    internal static CilExceptionRegion Cleanup(CilExceptionRegionKind kind, int start, int length, int handler, int handlerLength) =>
        new(kind, start, length, handler, handlerLength, null, null);

    internal static CilExceptionRegion Filter(int start, int length, int filter, int handler, int handlerLength) =>
        new(CilExceptionRegionKind.Filter, start, length, handler, handlerLength, null, filter);

    internal static CilExceptionRegion Catch(int start, int length, int handler, int handlerLength) =>
        new(CilExceptionRegionKind.Catch, start, length, handler, handlerLength, TypeKey, null);

    internal static CilInstruction I(int offset, CilOperation operation, int? target = null) =>
        new(offset, offset + 1, operation, target is { } value ? new CilOperand.BranchTarget(value) : new CilOperand.None());

    internal static CilInstruction Call(int offset) => new(offset, offset + 1, CilOperation.Call, new CilOperand.Entity(CallKey));

    internal static CilInstruction Constant(int offset) => new(offset, offset + 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(1));

    internal static ManagedMethodBody Body(ImmutableArray<CilInstruction> instructions, ImmutableArray<CilExceptionRegion> regions = default)
    {
        var definition = new MethodDefinitionModel(MethodKey, TypeKey, "Entry", true, new(Void, []), 1);
        var type = CliTypeIdentity.Named(Assembly, "Tests", "Exception", false);
        var method = new MethodInstanceModel(definition, type, [], definition.Signature);
        var body = new CilMethodBody(definition, 2, [], instructions)
        {
            MethodInstance = method,
            ExceptionRegions = regions.IsDefault ? [] : regions,
        };
        var graph = ((IControlFlowGraphBuilderFactory)new ControlFlowGraphBuilderFactory()).Create().Build(body);
        var repository = new Repository();
        var validated = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(repository, repository, repository).Validate(graph);
        return new(method, validated);
    }

    private sealed class Repository : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => new(key, "Tests", "Exception", false, [], []);

        public FieldDefinitionModel GetField(EntityKey key) => throw new InvalidOperationException();

        public MethodDefinitionModel GetMethod(EntityKey key) => new(key, TypeKey, "Call", true, new(Void, []), 1);
    }
}
