// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

internal sealed class FieldLoadReadFinder(IFieldRepository fields, IFieldContainers containers) : IFieldLoadReadFinder
{
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IFieldContainers _containers = containers ?? throw new ArgumentNullException(nameof(containers));

    public Dictionary<int, FieldLoadRead> Find(CilMethodBody body, FieldLoadScan scan)
    {
        var instructions = body.Instructions;
        var reads = new Dictionary<int, FieldLoadRead>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (!scan.FilterOffsets.Contains(instructions[index].Offset) &&
                Read(body, index, scan.BlockStarts) is { } read && !scan.AddressedFields.Contains(read.Key.Definition) &&
                !(read.Key.Owner is { } owner && scan.ExposedSlots.Contains(owner)) &&
                read.Type.StackKind is not (CliValueKind.ValueType or CliValueKind.Unknown))
            {
                reads[index] = read;
            }
        }
        return reads;
    }

    // A slot's field read, `ldloc s; ldfld f` within one block, or a static field read.
    private FieldLoadRead? Read(CilMethodBody body, int index, HashSet<int> starts)
    {
        var instructions = body.Instructions;
        var instruction = instructions[index];
        if (instruction.Operation is not (CilOperation.LoadField or CilOperation.LoadStaticField) ||
            FieldOperand.Describe(instruction.Operand, _fields) is not { } field)
        {
            return null;
        }
        if (instruction.Operation == CilOperation.LoadStaticField)
        {
            return index > 0 && instructions[index - 1].Operation == CilOperation.Volatile
                ? null
                : new(new FieldLoadKey(null, field.Field, field.Definition, field.DeclaringType, FieldContainer.Object), field.Type);
        }
        if (index == 0 || starts.Contains(instruction.Offset)) return null;
        return Owner(instructions[index - 1]) is { } owner
            ? new(new FieldLoadKey(owner, field.Field, field.Definition, field.DeclaringType,
                _containers.Of(body, owner, instruction.Operand)), field.Type)
            : null;
    }

    private static Slot? Owner(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } => new Slot(false, local),
        { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } => new Slot(true, argument),
        _ => null,
    };
}
