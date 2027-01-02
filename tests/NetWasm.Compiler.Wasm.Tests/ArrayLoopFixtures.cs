// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Arrays;

namespace NetWasm.Compiler.Wasm.Tests;

// Methods of a few blocks with their edges, for the planning of array metadata reads. An access names its array in its
// operand: 0 and 1 for the locals First and Second, 2 for the argument.
internal static class ArrayLoopFixtures
{
    public static ArrayReferenceSlot First { get; } = new(false, 0);

    public static ArrayReferenceSlot Second { get; } = new(false, 1);

    public static ArrayReferenceSlot Argument { get; } = new(true, 0);

    public static ArrayMetadataCachingPlan Arrays(StructuredMethod method) => new(
        [First, Second, Argument],
        method.Header.Instructions.Where(instruction => instruction.Operation == CilOperation.LoadArrayLength)
            .ToImmutableDictionary(instruction => instruction.Offset, instruction => ((CilOperand.Index)instruction.Operand).Value switch
            {
                0 => First,
                1 => Second,
                _ => Argument,
            }));

    // Block 0 is the entry; each block goes to the blocks it names, none, one or two. The regions follow block 0.
    public static StructuredMethod Method(
        StructuredRegion[] regions, params (int[] Next, CilInstruction[] Instructions)[] blocks)
    {
        var assembly = new AssemblyIdentity("array-loops");
        var definition = new MethodDefinitionModel(new(assembly, 0x06000001), new(assembly, 0x02000001),
            "Body", true, MethodSignatureModel.Create(CliValueKind.I4), 1);
        var placed = blocks.Select((block, index) => block.Instructions.Select((instruction, position) => instruction with
        {
            Offset = index * 100 + position,
            NextOffset = index * 100 + position + 1,
        }).ToImmutableArray()).ToArray();
        return new(new(definition, null, 8, [], [], [.. placed.SelectMany(block => block)]), new(0),
            placed.Select((block, index) => new StructuredBlockDefinition(
                    new(index), index * 100, block, [], Exit(blocks[index].Next, index * 100 + block.Length))
            { EndOffset = index * 100 + block.Length })
                .ToImmutableDictionary(block => block.Id),
            new([new StructuredCode(Owner(0)), .. regions]), [], [], []);
    }

    public static StructuredLoop Loop(int condition, int body) =>
        new(Owner(condition), true, Code(body), StructuredSequence.Empty, StructuredSequence.Empty);

    public static StructuredSequence Code(params int[] blocks) =>
        new([.. blocks.Select(block => new StructuredCode(Owner(block)))]);

    public static StructuredBlockOccurrence Owner(int block) => new(new(block), StructuredBlockRole.Owner);

    public static CilInstruction Store(int local) => new(0, 1, CilOperation.StoreLocal, new CilOperand.Index(local));

    public static CilInstruction StoreArgument(int argument) =>
        new(0, 1, CilOperation.StoreArgument, new CilOperand.Index(argument));

    public static CilInstruction Call() => new(0, 1, CilOperation.Call, new CilOperand.None());

    public static CilInstruction Access(ArrayReferenceSlot slot) =>
        new(0, 1, CilOperation.LoadArrayLength, new CilOperand.Index(slot.IsArgument ? 2 : slot.Index));

    private static StructuredBlockExit Exit(int[] next, int offset) => next.Length switch
    {
        0 => new StructuredFallthroughExit(null),
        1 => new StructuredFallthroughExit(new(next[0])),
        _ => new StructuredConditionalExit(
            new(offset, CilOperation.BranchIfTrue, 0, CliValueKind.I4, null), new(next[0]), new(next[1])),
    };
}
