// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.ArrayIndexBounds;

// One instruction of a body and the stack it starts with; offsets are the instructions' indices.
internal readonly record struct Step(CilOperation Operation, CilOperand Operand, ImmutableArray<CliValueKind> Stack);

// What the array index bound tests share: bodies over a method with two arguments and four locals.
internal static class ArrayIndexBoundsFixtures
{
    public const CliValueKind Address = CliValueKind.ManagedAddress;
    public const CliValueKind Reference = CliValueKind.ManagedReference;
    public const CliValueKind Integer = CliValueKind.I4;
    public const CliValueKind Native = CliValueKind.NativeInt;
    public const CliValueKind Long = CliValueKind.I8;

    private static readonly AssemblyIdentity Assembly = new("ArrayIndexBoundsActorTests");
    private static readonly CliTypeIdentity Type = CliTypeIdentity.Named(Assembly, "Test", "Owner", isValueType: false);
    private static readonly MethodInstanceModel Owner = Method();

    public static readonly CilOperand None = new CilOperand.None();

    // The index in argument 1 below the length of the array in argument 0.
    public static readonly ArrayIndexBound ArgumentBound = new((true, 0), (true, 1));

    public static Step Op(CilOperation operation, CilOperand? operand = null, params CliValueKind[] stack) =>
        new(operation, operand ?? None, [.. stack]);

    public static CilOperand.Index Idx(int value) => new(value);

    public static CilOperand.BranchTarget Tgt(int offset) => new(offset);

    public static ValidatedControlFlowGraph Flow(Step[] code, ImmutableArray<CilExceptionRegion> regions = default)
    {
        var body = new CilMethodBody(Owner.Definition, 4, [Address, Integer],
            [.. code.Select((step, offset) => new CilInstruction(offset, offset + 1, step.Operation, step.Operand))])
        {
            MethodInstance = Owner,
            ExceptionRegions = regions.IsDefault ? [] : regions,
        };
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        return new ValidatedControlFlowGraph(graph,
            graph.Blocks.ToImmutableDictionary(block => block.Index, _ => ImmutableArray<CliValueKind>.Empty),
            code.Select((step, offset) => (step.Stack, offset)).ToImmutableDictionary(entry => entry.offset, entry => entry.Stack));
    }

    // 0 ldarg.1; 1 ldarg.0; 2 ldlen; 3 conv.i4; 4 the branch to the given offset, over the given operand kinds; 5 nop; 6 ret
    public static ValidatedControlFlowGraph Guarded(CilOperation branch, int target, params CliValueKind[] compared) =>
        Flow(
        [
            Op(CilOperation.LoadArgument, Idx(1)), Op(CilOperation.LoadArgument, Idx(0), Integer),
            Op(CilOperation.LoadArrayLength, None, Integer, Reference), Op(CilOperation.ConvertInt32, None, Integer, Native),
            Op(branch, Tgt(target), compared.Length == 0 ? [Integer, Integer] : compared), Op(CilOperation.Nop),
            Op(CilOperation.Return),
        ]);

    // The block holding the instruction at the offset, which need not start it.
    public static BasicBlock Block(ValidatedControlFlowGraph flow, int offset) =>
        flow.Graph.Blocks.Single(block => block.Instructions.Any(instruction => instruction.Offset == offset));

    public static int BlockAt(ValidatedControlFlowGraph flow, int offset) => Block(flow, offset).Index;

    public static ImmutableHashSet<ArrayIndexBound> Bounds(params ArrayIndexBound[] bounds) => [.. bounds];

    private static MethodInstanceModel Method()
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void);
        return new(new MethodDefinitionModel(new EntityKey(Assembly, 0x06000001), new EntityKey(Assembly, 0x02000001), "Run",
            true, signature, 1), Type, [], signature);
    }
}

// The slot each given instruction offset stores, whatever the instruction is.
internal sealed class OffsetStores(IReadOnlyDictionary<int, Slot> stores) : IStoredSlotReader
{
    public Slot? Read(CilInstruction instruction) => stores.TryGetValue(instruction.Offset, out var slot) ? slot : null;
}
