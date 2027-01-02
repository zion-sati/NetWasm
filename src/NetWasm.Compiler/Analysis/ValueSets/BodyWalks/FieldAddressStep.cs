// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.ValueSets.FieldValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// The address of a field, which the walk follows to where it goes.
internal sealed class FieldAddressStep(IValueFieldReader fields, IFieldUseRecorder uses) : IValueFlowStep
{
    private readonly IValueFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IFieldUseRecorder _uses = uses ?? throw new ArgumentNullException(nameof(uses));

    public IReadOnlyList<CilOperation> Operations { get; } =
        [CilOperation.LoadFieldAddress, CilOperation.LoadStaticFieldAddress];

    public bool Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        if (_fields.Read(instruction.Operand) is not { } field) return false;
        if (!field.Definition.IsStatic) walk.Take();
        walk.Push(walk.New(ValueSource.Unfollowed) with { Address = _uses.Record(walk, field) ? field.Node : null });
        return true;
    }
}
