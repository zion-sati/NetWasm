// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.FreshObjects;

// A slot declared as the field's type or one always assignable to it. An object can sit in a slot declared as its interface or as
// object too, and Unsafe.As, inlined, stores such a slot to a field of the class without a cast.
internal sealed class ReferenceSlotClassifier(
    ISlotDeclaredTypeReader slotTypes,
    ITypeRelationshipClassifier relationships) : IReferenceSlotClassifier
{
    private readonly ISlotDeclaredTypeReader _slotTypes = slotTypes ?? throw new ArgumentNullException(nameof(slotTypes));
    private readonly ITypeRelationshipClassifier _relationships = relationships ?? throw new ArgumentNullException(nameof(relationships));

    public bool Classify(CilMethodBody body, Slot slot, CliTypeIdentity field)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(field);
        return _slotTypes.Read(body, slot) is { StackKind: CliValueKind.ManagedReference } declared &&
            (declared.Equals(field) || !declared.ContainsGenericParameters && !field.ContainsGenericParameters &&
                _relationships.Classify(declared, field) is { IsAssignmentCompatible: true, RequiresElementCheck: false });
    }
}
