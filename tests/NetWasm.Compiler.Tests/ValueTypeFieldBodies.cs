// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// Bodies that load a value type's field: a local or an argument of a value type, then its field.
internal static class ValueTypeFieldBodies
{
    internal static readonly AssemblyIdentity Assembly = new("ValueTypeFieldRead.Tests");
    internal static readonly CliTypeIdentity Value =
        CliTypeIdentity.Named(Assembly, "Fixtures", "Value", isValueType: true);
    internal static readonly CliTypeIdentity GenericValue =
        CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(Assembly, "Fixtures", "Value`1", isValueType: true),
            [CliTypeIdentity.FromStackKind(CliValueKind.I4)]);

    internal static CilMethodBody Body(
        MethodDefinitionModel method,
        ImmutableArray<CliTypeIdentity> locals,
        params CilInstruction[] instructions) => new(
        method,
        2,
        [.. locals.Select(type => type.StackKind)],
        [.. instructions])
        {
            LocalSignatureTypes = locals,
        };

    internal static MethodDefinitionModel Method(
        bool isStatic,
        params CliTypeIdentity[] parameters) => new(
        new EntityKey(Assembly, 0x06000001),
        new EntityKey(Assembly, 0x02000001),
        "Run",
        isStatic,
        MethodSignatureModel.Create(
            CliTypeIdentity.FromStackKind(CliValueKind.I4),
            parameters),
        1);

    internal static CilInstruction Load(
        int offset,
        CilOperation operation,
        int index) => new(
        offset,
        offset + 1,
        operation,
        new CilOperand.Index(index));

    internal static CilInstruction FieldLoad(
        int offset,
        CliTypeIdentity? declaringType = null,
        CliTypeIdentity? fieldType = null) => new(
        offset,
        offset + 1,
        CilOperation.LoadField,
        FieldOperand(declaringType, fieldType));

    internal static CilOperand.FieldInstance FieldOperand(
        CliTypeIdentity? declaringType = null,
        CliTypeIdentity? fieldType = null)
    {
        declaringType ??= Value;
        fieldType ??= CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var field = new FieldDefinitionModel(
            new EntityKey(Assembly, 0x04000001),
            new EntityKey(Assembly, 0x02000003),
            "Field",
            fieldType,
            false);
        return new CilOperand.FieldInstance(new FieldInstanceModel(field, declaringType,
            field.SignatureType));
    }
}
