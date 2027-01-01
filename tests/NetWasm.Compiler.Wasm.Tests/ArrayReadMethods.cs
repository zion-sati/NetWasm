// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Arrays;

namespace NetWasm.Compiler.Wasm.Tests;

// Structured methods whose blocks store and read arrays, for the rules about when a slot's array is read.
internal static class ArrayReadMethods
{
    public static readonly ArrayReferenceSlot Slot = new(false, 0);
    public static readonly ArrayReferenceSlot Other = new(false, 1);
    public static readonly ArrayReferenceSlot Argument = new(true, 0);

    public static CilInstruction Store(int offset, ArrayReferenceSlot slot) =>
        new(offset, offset + 1, slot.IsArgument ? CilOperation.StoreArgument : CilOperation.StoreLocal, new CilOperand.Index(slot.Index));

    public static CilInstruction Length(int offset) => new(offset, offset + 1, CilOperation.LoadArrayLength, new CilOperand.None());

    public static StructuredCode Code(int block) => new(new(new(block), StructuredBlockRole.Owner));

    public static StructuredLoop Loop(int? condition, params StructuredRegion[] body) =>
        new(condition is { } block ? new(new(block), StructuredBlockRole.Owner) : null, true, new([.. body]),
            StructuredSequence.Empty, StructuredSequence.Empty);

    public static StructuredMethod Method(StructuredRegion[] body, params CilInstruction[][] blocks)
    {
        var assembly = new AssemblyIdentity("array-reads");
        var definition = new MethodDefinitionModel(new(assembly, 0x06000001), new(assembly, 0x02000001), "Body", true,
            MethodSignatureModel.Create(CliValueKind.Void), 1);
        var array = CliTypeIdentity.SzArray(CliTypeIdentity.FromStackKind(CliValueKind.I4));
        var definitions = blocks.Select((block, index) => new StructuredBlockDefinition(
            new(index), block.Length == 0 ? 0 : block[0].Offset, [.. block], [], new StructuredFallthroughExit(null))
        {
            EndOffset = block.Length == 0 ? 0 : block[^1].NextOffset,
        });
        return new(
            new(definition, null, 1, [CliValueKind.ManagedReference, CliValueKind.ManagedReference], [array, array], [.. blocks.SelectMany(block => block)]),
            new(0), definitions.ToImmutableDictionary(block => block.Id), new([.. body]), [], [], ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty);
    }
}
