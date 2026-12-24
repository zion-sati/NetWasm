// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

// Methods for the emitter's stack walks: the listed blocks run in order, each falling through to the next, with their
// instructions numbered from 0 across them; each instruction's entry stack is as deep as the instructions before it
// leave it (CilStackEffects, a call's and a newobj's by the method it names).
internal static class StackWalkMethods
{
    private static readonly AssemblyIdentity Assembly = new("Program");

    public static StructuredMethod Method(params ImmutableArray<CilInstruction>[] listed)
    {
        var offset = 0;
        var blocks = listed.Select(block => block.Select(instruction => I(offset++, instruction.Operation, instruction.Operand))
            .ToImmutableArray()).ToArray();
        var entries = ImmutableDictionary.CreateBuilder<int, ImmutableArray<CliValueKind>>();
        var depth = 0;
        foreach (var instruction in blocks.SelectMany(static block => block))
        {
            entries[instruction.Offset] = [.. Enumerable.Repeat(CliValueKind.I4, depth)];
            var (pops, pushes) = Effect(instruction);
            depth += pushes - pops;
        }
        var definitions = ImmutableDictionary.CreateBuilder<StructuredBlockId, StructuredBlockDefinition>();
        var regions = ImmutableArray.CreateBuilder<StructuredRegion>();
        for (var index = 0; index < blocks.Length; index++)
        {
            var id = new StructuredBlockId(index);
            definitions[id] = new StructuredBlockDefinition(id, blocks[index][0].Offset, blocks[index], [],
                new StructuredFallthroughExit(index + 1 < blocks.Length ? new StructuredBlockId(index + 1) : null))
            {
                EndOffset = blocks[index][^1].NextOffset,
            };
            regions.Add(new StructuredCode(new(id, StructuredBlockRole.Owner)));
        }
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000009), new(Assembly, 0x02000002), "Run", true,
            new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), []), 1);
        return new(
            Header(new CilMethodBody(definition, 4, [], [.. blocks.SelectMany(static block => block)])),
            new StructuredBlockId(0),
            definitions.ToImmutable(),
            new StructuredSequence(regions.ToImmutable()),
            [],
            ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty,
            entries.ToImmutable());
    }

    private static (int Pops, int Pushes) Effect(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.Call or CilOperation.CallVirtual, Operand: CilOperand.MethodInstance { Value: var called } } =>
            (called.Signature.ParameterTypes.Length + (called.Definition.IsStatic ? 0 : 1),
                called.Signature.ReturnType == CliValueKind.Void ? 0 : 1),
        { Operation: CilOperation.NewObject, Operand: CilOperand.MethodInstance { Value: var made } } =>
            (made.Signature.ParameterTypes.Length, 1),
        // A return ends the method; what it leaves is not counted.
        { Operation: CilOperation.Return } => (0, 0),
        _ => CilStackEffects.Of(instruction) ?? throw new InvalidOperationException(instruction.Operation.ToString()),
    };
}
