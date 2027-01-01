// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.Constants;

// Boxing a nullable gives null when it has no value. `default(T) is null` on a type parameter compiles to ldloca,
// initobj, ldloc and box, so for a nullable T its answer is known without the value.
internal sealed class BoxPresenceReader(
    INullableTypeResolver nullableTypes,
    ITypeDefinitionResolver typeDefinitions,
    IFieldRepository fields) : IBoxPresenceReader
{
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ?? throw new ArgumentNullException(nameof(nullableTypes));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public BoxPresence? Read(ImmutableArray<CilInstruction> operations, int box)
    {
        if (operations[box] is not { Operation: CilOperation.Box, Operand: CilOperand.TypeIdentity { Value: var type } } ||
            !type.IsValueType || type.ContainsGenericParameters)
        {
            return null;
        }
        if (_nullableTypes.Resolve(type) is null) return new BoxPresence.Always();
        // A nullable's only constructor takes its value.
        if (box >= 1 && operations[box - 1].Operation == CilOperation.NewObject) return new BoxPresence.Always();
        return IsDefault(operations, box) ? new BoxPresence.Never() : new BoxPresence.WhenSet(HasValue(type));
    }

    private static bool IsDefault(ImmutableArray<CilInstruction> operations, int box) =>
        box >= 3 &&
        operations[box - 1] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var read } } &&
        operations[box - 2].Operation == CilOperation.InitializeObject &&
        operations[box - 3] is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var cleared } } &&
        read == cleared;

    private FieldInstanceModel HasValue(CliTypeIdentity nullable)
    {
        var field = _typeDefinitions.ResolveTypeIdentity(nullable).Fields.Select(_fields.GetField)
            .Single(static candidate => candidate is { IsStatic: false, Name: "hasValue" });
        return new(field, nullable, field.SignatureType);
    }
}
