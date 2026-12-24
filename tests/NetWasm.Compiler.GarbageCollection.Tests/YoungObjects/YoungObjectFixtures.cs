// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.YoungObjects;

namespace NetWasm.Compiler.GarbageCollection.Tests.YoungObjects;

// What the young object tests share: in-memory bodies with their stacks stated, and a stack written as letters.
internal static class YoungObjectFixtures
{
    public const CliValueKind Reference = CliValueKind.ManagedReference;
    public const CliValueKind Integer = CliValueKind.I4;

    private static readonly AssemblyIdentity Assembly = new("YoungObjectActors");
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "Tests", "Owner", false);

    public static readonly CilOperand None = new CilOperand.None();
    public static readonly CilOperand Field = new CilOperand.Entity(new EntityKey(Assembly, 0x04000001));

    public static CilInstruction Instruction(CilOperation operation, CilOperand? operand = null, int offset = 0) =>
        new(offset, offset + 1, operation, operand ?? None);

    public static CilOperand.Index Idx(int value) => new(value);

    public static CilOperand.BranchTarget Tgt(int offset) => new(offset);

    // A body of the given instructions, whose offsets are their indices, and the stack each starts with.
    public static ManagedMethodBody Body(
        (CilOperation Operation, CilOperand Operand)[] code,
        ImmutableArray<CliValueKind>[]? stacks = null,
        bool youngThis = false,
        ImmutableArray<CilExceptionRegion> regions = default,
        params int[] withoutStacks)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void);
        var definition = new MethodDefinitionModel(new EntityKey(Assembly, 0x06000001), new EntityKey(Assembly, 0x02000001),
            ".ctor", false, signature, 1);
        var instance = new MethodInstanceModel(definition, Owner, [], signature);
        var body = new CilMethodBody(definition, 4, [],
            [.. code.Select((instruction, offset) => new CilInstruction(offset, offset + 1, instruction.Operation, instruction.Operand))])
        {
            MethodInstance = instance,
            YoungThisAtEntry = youngThis,
            ExceptionRegions = regions.IsDefault ? [] : regions,
        };
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        var table = stacks ?? [.. code.Select(static _ => ImmutableArray<CliValueKind>.Empty)];
        return new ManagedMethodBody(instance, new ValidatedControlFlowGraph(graph,
            graph.Blocks.ToImmutableDictionary(block => block.Index, _ => ImmutableArray<CliValueKind>.Empty),
            table.Select((stack, offset) => (stack, offset)).Where(entry => !withoutStacks.Contains(entry.offset))
                .ToImmutableDictionary(entry => entry.offset, entry => entry.stack)));
    }

    public static SafepointRootMap Safepoint(int offset, bool collectingConstructor = false) => new(offset, [],
        collectingConstructor ? [new RootSource(RootSourceKind.AllocationTemporary, 0)] : []);

    public static ImmutableDictionary<int, SafepointRootMap> Safepoints(params int[] offsets) =>
        offsets.ToImmutableDictionary(offset => offset, offset => Safepoint(offset));

    // Y young, N null, O anything else: "YO" is a young object under another value.
    public static List<YoungValue> Stack(string letters) => [.. letters.Select(letter => letter switch
    {
        'Y' => YoungValue.Young,
        'N' => YoungValue.Null,
        _ => YoungValue.Other,
    })];

    public static string Letters(IEnumerable<YoungValue> stack) => string.Concat(stack.Select(value => value switch
    {
        YoungValue.Young => 'Y',
        YoungValue.Null => 'N',
        _ => 'O',
    }));

    public static ImmutableArray<CliValueKind> Depth(int depth, CliValueKind top = Reference) =>
        [.. Enumerable.Repeat(Integer, Math.Max(depth - 1, 0)), .. depth == 0 ? [] : new[] { top }];
}
