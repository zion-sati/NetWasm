// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.ValueSets.FieldValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// A store to a field.
internal sealed class FieldStoreStep(IValueFieldReader fields, IFieldUseRecorder uses, ITypedValueFlow values) : IValueFlowStep
{
    private readonly IValueFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IFieldUseRecorder _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly ITypedValueFlow _values = values ?? throw new ArgumentNullException(nameof(values));

    public IReadOnlyList<CilOperation> Operations { get; } =
        [CilOperation.StoreField, CilOperation.StoreStaticField];

    public bool Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        if (_fields.Read(instruction.Operand) is not { } field) return false;
        var stored = walk.Pop();
        if (!field.Definition.IsStatic) walk.Take();
        _uses.Record(walk, field);
        _values.Flow(walk, stored, field.Node, field.Definition.SignatureType);
        return true;
    }
}
