// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.FreshObjects;

// An object is pushed again from a slot that holds it and is declared as specifically as the field: the lowest, so the
// choice does not vary.
internal sealed class FreshValueLoadReader(
    IAccessedFieldReader fields,
    IReferenceSlotClassifier references) : IFreshValueLoadReader
{
    private readonly IAccessedFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IReferenceSlotClassifier _references = references ?? throw new ArgumentNullException(nameof(references));

    public FreshFieldLoad? Read(CilMethodBody body, FreshObjectState state, CilInstruction load, FreshValue? value)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(load);
        return value switch
        {
            FreshValue.Constant constant => new(constant.Operation, constant.Operand),
            FreshValue.Copy { Slot: var slot } => Load(slot),
            FreshValue.Object { Site: var site } when Holder(body, state, _fields.Read(load).Type, site) is { } holder => Load(holder),
            _ => null,
        };
    }

    private Slot? Holder(CilMethodBody body, FreshObjectState state, CliTypeIdentity type, int site) => state.Slots
        .Where(slot => slot.Value == site).Select(static slot => slot.Key).Order()
        .Where(slot => _references.Classify(body, slot, type)).Cast<Slot?>().FirstOrDefault();

    private static FreshFieldLoad Load(Slot slot) =>
        new(slot.IsArgument ? CilOperation.LoadArgument : CilOperation.LoadLocal, new CilOperand.Index(slot.Index));
}
