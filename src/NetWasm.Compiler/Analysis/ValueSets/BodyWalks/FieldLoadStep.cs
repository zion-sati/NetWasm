// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.ValueSets.FieldValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// A load of a field. That of an object of a class only running code makes ends once it has made one.
internal sealed class FieldLoadStep(IValueFieldReader fields, IFieldUseRecorder uses, IMembership<EntityKey> constructed) : IValueFlowStep
{
    private readonly IValueFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IFieldUseRecorder _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IMembership<EntityKey> _constructed = constructed ?? throw new ArgumentNullException(nameof(constructed));

    public IReadOnlyList<CilOperation> Operations { get; } =
        [CilOperation.LoadField, CilOperation.LoadStaticField];

    public bool Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        if (_fields.Read(instruction.Operand) is not { } field) return false;
        if (!field.Definition.IsStatic) walk.Take();
        walk.Push(_uses.Record(walk, field) ? ValueSource.Of(field.Node) : ValueSource.Unfollowed);
        if (!field.Definition.IsStatic && _constructed.Contains(field.Definition.DeclaringType))
        {
            walk.Parts.EndPart(new(instruction.Offset, ValueGate.Made(field.Definition.DeclaringType), LeavesValue: true)
            {
                Unmade = field.Definition.DeclaringType,
            });
        }
        return true;
    }
}
