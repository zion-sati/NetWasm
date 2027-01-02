// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.FreshObjects;

// A field gives back what was stored when it holds the value whole: a reference, a constant its type has room for, and a
// slot of the field's own kind. A narrow field truncates, so a slot stored to one is not what a read of it gives.
internal sealed class FreshFieldValueReader(
    ISlotDeclaredTypeReader slotTypes,
    IReferenceSlotClassifier references,
    ITypeDefinitionResolver typeDefinitions) : IFreshFieldValueReader
{
    private readonly ISlotDeclaredTypeReader _slotTypes = slotTypes ?? throw new ArgumentNullException(nameof(slotTypes));
    private readonly IReferenceSlotClassifier _references = references ?? throw new ArgumentNullException(nameof(references));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));

    public FreshValue? Read(CilMethodBody body, CliTypeIdentity type, FreshValue? value)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(type);
        return value switch
        {
            FreshValue.Object or FreshValue.Constant { Operation: CilOperation.LoadNull } when type.StackKind == CliValueKind.ManagedReference => value,
            FreshValue.Constant { Operation: CilOperation.LoadInt64 } when type.StackKind == CliValueKind.I8 => value,
            FreshValue.Constant { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var constant } }
                when type.StackKind == CliValueKind.I4 && NarrowIntegerType.Of(type, _typeDefinitions)?.Range.Contains(constant) != false => value,
            FreshValue.Copy { Slot: var slot } when type.StackKind == CliValueKind.ManagedReference =>
                _references.Classify(body, slot, type) ? value : null,
            FreshValue.Copy { Slot: var slot } when _slotTypes.Read(body, slot) is { } declared && Holds(type, declared) => value,
            _ => null,
        };
    }

    private bool Holds(CliTypeIdentity field, CliTypeIdentity slot) =>
        field.StackKind == slot.StackKind && (field.Equals(slot) || field.StackKind is CliValueKind.I4 or CliValueKind.I8 or CliValueKind.F4 or CliValueKind.F8) &&
        NarrowIntegerType.Of(field, _typeDefinitions) is null;
}
