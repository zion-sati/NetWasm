// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;

namespace NetWasm.Compiler.Wasm.Tests.FieldArguments;

// Pair passes as its two int fields, A at offset 0 and B at offset 4; a field named C is at offset 8, which names no lane.
internal static class FieldArgumentFixtures
{
    public static readonly AssemblyIdentity Assembly = new("FieldArgumentUnitTests");
    public static readonly CliTypeIdentity IntType = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    public static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Test", "Pair", isValueType: true);
    public static readonly CliTypeIdentity Other = CliTypeIdentity.Named(Assembly, "Test", "Other", isValueType: true);
    public static readonly StructResultShape PairShape =
        new(Pair, [new(0, 4, IntType, CliValueKind.I4), new(4, 4, IntType, CliValueKind.I4)], 8);

    // Pair's argument, with its fields in the parameters from the third.
    public static readonly FieldArgument PairArgument = new(PairShape, 3);

    public static FieldInstanceModel Field(string name) =>
        new(new(new(Assembly, 0x04000001), new(Assembly, 0x02000001), name, CliValueKind.I4, false), Pair, IntType);

    public static CilInstruction At(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());

    public static CilInstruction Arg(int offset, CilOperation operation, int index = 0) =>
        At(offset, operation, new CilOperand.Index(index));

    public static CilInstruction LoadField(int offset, string name) =>
        At(offset, CilOperation.LoadField, new CilOperand.FieldInstance(Field(name)));

    public static MethodDefinitionModel Definition(string name, MethodSignatureModel signature, bool isStatic = true) =>
        new(new(Assembly, 0x06000001), new(Assembly, 0x02000002), name, isStatic, signature, 1);

    public static MethodInstanceModel Instance(MethodSignatureModel signature, bool isStatic = true) =>
        new(Definition("Called", signature, isStatic), Pair, [], signature);

    public static StructuredBlockExit Return(int offset) => new StructuredTerminalExit(At(offset, CilOperation.Return));

    public static StructuredBlockDefinition Block(int id, StructuredBlockExit exit, params CilInstruction[] instructions) =>
        new(new(id), instructions.Length == 0 ? 0 : instructions[0].Offset, [.. instructions], [], exit)
        {
            EndOffset = instructions.Length + 1,
        };

    public static StructuredMethod Method(ImmutableArray<CliTypeIdentity> locals, params StructuredBlockDefinition[] blocks)
    {
        var definition = Definition("Method", new MethodSignatureModel(IntType, [Pair]));
        return new(
            new StructuredMethodHeader(definition, null, 1, [.. locals.Select(type => type.StackKind)], locals,
                [.. blocks.SelectMany(block => block.Instructions)]),
            blocks[0].Id,
            blocks.ToImmutableDictionary(block => block.Id),
            new StructuredSequence([.. blocks.Select(block => new StructuredCode(new(block.Id, StructuredBlockRole.Owner)))]),
            [],
            ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty);
    }

    // The method with an exception group whose one clause is of the kind; a filter's has its filter offset.
    public static StructuredMethod WithGroup(StructuredMethod method, CilExceptionRegionKind kind)
    {
        var group = new StructuredExceptionGroup(new(0), null, 0, 1, [], [new StructuredExceptionClause(
            kind, 1, 1, null, kind == CilExceptionRegionKind.Filter ? 1 : null, StructuredSequence.Empty, StructuredSequence.Empty)
        {
            HandlerBlock = new(0),
        }], [], null, null);
        return method with { ExceptionGroups = method.ExceptionGroups.Add(group.Id, group) };
    }
}

// Pair passes as its fields; no other type does.
internal sealed class PairShapes : IStructResultClassifier
{
    public StructResultShape? Classify(CliTypeIdentity type) => type == Pair ? PairShape : null;
}

internal sealed class FieldPlaces : IInstanceFieldPlaceReader
{
    public InstanceFieldPlace? Read(CilInstruction instruction) =>
        instruction.Operand is CilOperand.FieldInstance { Value.Definition.Name: var name }
            ? name switch
            {
                "A" => new(0, 4, IntType),
                "B" => new(4, 4, IntType),
                "C" => new(8, 4, IntType),
                _ => null,
            }
            : null;
}

internal sealed class CallsThatHaveBodies(bool hasBody) : IStructConventionCallClassifier
{
    public bool CallsBody(MethodInstanceModel called) => hasBody;
}
