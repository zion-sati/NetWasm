// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

internal interface IFieldLoadKeyReader
{
    // The key of the field the operand names, read or stored through the slot, or of a static when owner is null.
    FieldLoadKey Read(CilMethodBody body, Slot? owner, CilOperand operand, FieldOperand field);
}

internal sealed class FieldLoadKeyReader(IFieldContainers containers, IFieldStorageClassifier storage) : IFieldLoadKeyReader
{
    private readonly IFieldContainers _containers = containers ?? throw new ArgumentNullException(nameof(containers));
    private readonly IFieldStorageClassifier _storage = storage ?? throw new ArgumentNullException(nameof(storage));

    public FieldLoadKey Read(CilMethodBody body, Slot? owner, CilOperand operand, FieldOperand field) =>
        new(owner, field.Field, field.Definition, field.DeclaringType, field.DeclaringDefinition,
            owner is { } slot ? _containers.Of(body, slot, operand) : FieldContainer.Object, _storage.Classify(field.Type));
}
