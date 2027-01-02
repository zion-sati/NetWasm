// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

/// <summary>
/// A method that asks for the attributes of the type in such a field has the answer in its code
/// (Metadata.IReadonlyTypeFieldValueResolver), where every constructor of the class starts by storing that type and nothing else
/// writes the field. So a constructor that stores another type, none, or in another way is an edit of the asking method too.
/// </summary>
internal sealed class TypeFieldInitializerReader(ITypeRepository types, IFieldRepository fields, IHeldTypeFieldClassifier held) : ITypeFieldInitializerReader
{
    // ldarg.0; ldtoken; GetTypeFromHandle; stfld
    private const int InitializerLength = 4;

    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IHeldTypeFieldClassifier _held = held ?? throw new ArgumentNullException(nameof(held));

    public IEnumerable<string> Read(ReachableMethodAnalysis analysis)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        var body = analysis.Body.Body;
        var values = body.Method is { Name: ".ctor", IsStatic: false } constructor ? OfConstructor(constructor, body) : OfOther(body);
        return values.Select(value => $"{analysis.Method.DeclaringType.CanonicalName} {value.Field}={value.Type ?? "?"}");
    }

    private IEnumerable<(EntityKey Field, string? Type)> OfConstructor(MethodDefinitionModel constructor, CilMethodBody body)
    {
        var held = _types.GetTypeDefinition(constructor.DeclaringType).Fields.Where(HoldsType).ToArray();
        if (held.Length == 0) return [];
        var instructions = body.Instructions.Where(static instruction => instruction.Operation != CilOperation.Nop).ToImmutableArray();
        return held.Select(field => (field, Initial(instructions, field)));
    }

    private IEnumerable<(EntityKey Field, string? Type)> OfOther(CilMethodBody body) =>
        body.Instructions.Where(MayWrite).Select(static instruction => CilOperands.FieldKey(instruction.Operand)).Distinct()
            .Where(HoldsType).Select(static field => (field, (string?)null));

    private bool HoldsType(EntityKey field) => _held.Classify(_fields.GetField(field));

    private static string? Initial(ImmutableArray<CilInstruction> instructions, EntityKey field) =>
        instructions is [_, { Operation: CilOperation.LoadTypeToken, Operand: CilOperand.TypeIdentity type }, { Operation: CilOperation.MaterializeType }, var store, ..] &&
        store.Operation == CilOperation.StoreField && Writes(store, field) && !instructions.Skip(InitializerLength).Any(instruction => Writes(instruction, field))
            ? type.Value.CanonicalName
            : null;

    private static bool Writes(CilInstruction instruction, EntityKey field) =>
        MayWrite(instruction) && CilOperands.FieldKey(instruction.Operand) == field;

    private static bool MayWrite(CilInstruction instruction) =>
        instruction.Operation is CilOperation.StoreField or CilOperation.LoadFieldAddress;
}
