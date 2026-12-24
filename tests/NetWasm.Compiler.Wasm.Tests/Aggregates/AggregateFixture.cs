// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;
using static NetWasm.Compiler.Wasm.Tests.Aggregates.AggregateFixture;

namespace NetWasm.Compiler.Wasm.Tests.Aggregates;

// An 8-byte aggregate of two ints (or one long), and structured methods over it.
internal sealed class AggregateFixture : IFieldRepository, ITypeDefinitionResolver, IValueLayoutProvider, IInstanceFieldLayoutProvider
{
    private static readonly AssemblyIdentity Assembly = new("aggregate-actor-tests");
    public static readonly EntityKey TypeKey = new(Assembly, 0x02000001);
    public static readonly CliTypeIdentity IntType = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    public static readonly CliTypeIdentity LongType = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    public static readonly CliTypeIdentity Aggregate = CliTypeIdentity.Named(Assembly, "Tests", "Buffer", true);
    public static readonly ManagedMethodIdentity Caller = new("Tests.Body");

    public int Size { get; set; } = 8;
    public int Alignment { get; set; } = 4;
    public FieldLayout Layout { get; set; } = new(4);
    public FieldDefinitionModel Definition { get; set; } = Field(TypeKey, CliValueKind.I4, false);

    public static FieldDefinitionModel Field(EntityKey declaring, CliValueKind kind, bool isStatic) =>
        new(new(Assembly, 0x04000001), declaring, "value", kind, isStatic);

    public static CilOperand Instance(CliValueKind kind, bool isStatic = false, CliTypeIdentity? declaring = null) =>
        new CilOperand.FieldInstance(new(Field(TypeKey, kind, isStatic), declaring ?? Aggregate,
            CliTypeIdentity.FromStackKind(kind)));

    public FieldDefinitionModel GetField(EntityKey key) => Definition;

    public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
        new(TypeKey, "Tests", "Buffer", IsValueType: true, [Definition.Key], []);

    public ValueLayout GetValueLayout(CliTypeIdentity type) => new(type, type.Equals(Aggregate) ? Size : 4, Alignment, []);

    public FieldLayout GetFieldLayout(FieldInstanceModel field) => Layout;

    public FieldLayout GetFieldLayout(EntityKey field) => Layout;

    public static CilInstruction I(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());

    public static CilInstruction I(int offset, CilOperation operation, int index) =>
        I(offset, operation, new CilOperand.Index(index));

    // One block a list of instructions, each with its entry depth; blocks fall through to the successors given.
    public static StructuredMethod Method(ImmutableArray<CliTypeIdentity> locals,
        params (CilInstruction Instruction, int Depth)[][] blocks) =>
        Method(locals, [.. blocks.Select((_, index) => (StructuredBlockExit)(index + 1 < blocks.Length
            ? new StructuredBranchExit(-1, new(index + 1))
            : new StructuredFallthroughExit(null)))], blocks);

    public static StructuredMethod Method(ImmutableArray<CliTypeIdentity> locals, ImmutableArray<StructuredBlockExit> exits,
        (CilInstruction Instruction, int Depth)[][] blocks)
    {
        var definitions = blocks.Select((steps, index) => new StructuredBlockDefinition(
            new(index), steps[0].Instruction.Offset, [.. steps.Select(step => step.Instruction)], Stack(steps[0].Depth), exits[index])
        {
            EndOffset = steps[^1].Instruction.NextOffset,
        }).ToArray();
        var body = new MethodDefinitionModel(new(Assembly, 0x06000001), TypeKey, "Body", true,
            MethodSignatureModel.Create(CliValueKind.Void), 1);
        var all = blocks.SelectMany(steps => steps).ToArray();
        return new(
            new StructuredMethodHeader(body, null, 8, [.. locals.Select(type => type.StackKind)], locals,
                [.. all.Select(step => step.Instruction)]),
            new(0),
            definitions.ToImmutableDictionary(block => block.Id),
            new StructuredSequence([new StructuredCode(new(new(0), StructuredBlockRole.Owner))]),
            [],
            ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty,
            all.ToImmutableDictionary(step => step.Instruction.Offset, step => Stack(step.Depth)));
    }

    private static ImmutableArray<CliValueKind> Stack(int depth) => [.. Enumerable.Repeat(CliValueKind.ManagedAddress, depth)];

    public static List<ImmutableHashSet<T>> Addresses<T>(params T[][] sets) => [.. sets.Select(set => set.ToImmutableHashSet())];

    public static string Show(IEnumerable<ImmutableHashSet<int>> origins) =>
        string.Join(",", origins.Select(origin => "{" + string.Join(" ", origin.Order()) + "}"));
}
