// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// An instance constructor's own reading, for one call: its object (argument 0) followed through the stack, dup and
// locals; a field stored through it is set; storing what may be it anywhere, taking the address of a local that may
// hold it, loading a field through it before the field is set, or passing it to any call but its own constructor
// call shows it. Its base or chained constructor call (a call, not callvirt, on its object) shows it for the fields not
// set yet unless that constructor keeps its object (keeps; System.Object's does): one that calls a virtual method a
// derived type overrides could read a field the derived constructor has not stored yet. A chained constructor of the
// same type sets what chained gives; a base constructor sets the fields a base type declares. Static-field
// instructions are left to the walk's stack-effect rule.
internal sealed class InstanceConstructorStep(
    IFieldRepository fields,
    Func<MethodInstanceModel, ImmutableHashSet<EntityKey>?> chained,
    Func<MethodInstanceModel, bool> keeps) : IConstructorInstructionStep
{
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly Func<MethodInstanceModel, ImmutableHashSet<EntityKey>?> _chained = chained ?? throw new ArgumentNullException(nameof(chained));
    private readonly Func<MethodInstanceModel, bool> _keeps = keeps ?? throw new ArgumentNullException(nameof(keeps));
    // The followed fields a base type declares, found on the first base constructor call.
    private EntityKey[]? _inherited;

    public bool Read(CilInstruction instruction, MethodInstanceModel? callee, ConstructorBlockReading reading)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(reading);
        var stack = reading.Stack;
        switch (instruction.Operation)
        {
            case CilOperation.LoadArgument:
                stack.Add(((CilOperand.Index)instruction.Operand).Value == 0 ? ConstructorValue.This : ConstructorValue.Other);
                return true;
            case CilOperation.LoadLocal:
                stack.Add(reading.Locals[((CilOperand.Index)instruction.Operand).Value]);
                return true;
            case CilOperation.StoreLocal:
                reading.StoreLocal(((CilOperand.Index)instruction.Operand).Value);
                return true;
            case CilOperation.LoadLocalAddress:
                if (reading.Locals[((CilOperand.Index)instruction.Operand).Value] != ConstructorValue.Other) reading.Escape();
                stack.Add(ConstructorValue.Other);
                return true;
            case CilOperation.StoreField:
                {
                    var value = stack[^1];
                    var target = stack[^2];
                    stack.RemoveRange(stack.Count - 2, 2);
                    if (value != ConstructorValue.Other) reading.Escape();
                    if (target == ConstructorValue.This) reading.Store(CilOperands.FieldKey(instruction.Operand));
                    return true;
                }
            case CilOperation.LoadField:
                if (stack[^1] != ConstructorValue.Other) reading.Load(CilOperands.FieldKey(instruction.Operand));
                stack[^1] = ConstructorValue.Other;
                return true;
            case CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject when callee is not null:
                {
                    var (receiver, passesObject) = reading.Pass(instruction, callee);
                    if (instruction.Operation == CilOperation.Call && receiver == ConstructorValue.This &&
                        !callee.Definition.IsStatic && callee.Definition.Name == ".ctor")
                    {
                        Construct(callee, reading);
                    }
                    else if (passesObject)
                    {
                        reading.Escape();
                    }
                    return true;
                }
        }
        return false;
    }

    private void Construct(MethodInstanceModel callee, ConstructorBlockReading reading)
    {
        if (callee.Definition.DeclaringType == reading.Owner)
        {
            foreach (var field in _chained(callee) ?? []) reading.Store(field);
            if (!_keeps(callee)) reading.Escape();
            return;
        }
        _inherited ??= [.. reading.Fields.Where(field => _fields.GetField(field).DeclaringType != reading.Owner)];
        foreach (var field in _inherited) reading.Store(field);
        if (!IsObject(callee) && !_keeps(callee)) reading.Escape();
    }

    private static bool IsObject(MethodInstanceModel constructor) => constructor.DeclaringType.CanonicalName == "primitive:object";
}
