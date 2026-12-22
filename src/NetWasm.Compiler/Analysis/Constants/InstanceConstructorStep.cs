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
    IConstructorFieldAccessRecorder accesses,
    IConstructorEscapeRecorder escapes,
    IConstructorCallReader calls,
    Func<MethodInstanceModel, ImmutableHashSet<EntityKey>?> chained,
    Func<MethodInstanceModel, bool> keeps) : IConstructorInstructionStep
{
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IConstructorFieldAccessRecorder _accesses = accesses ?? throw new ArgumentNullException(nameof(accesses));
    private readonly IConstructorEscapeRecorder _escapes = escapes ?? throw new ArgumentNullException(nameof(escapes));
    private readonly IConstructorCallReader _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly Func<MethodInstanceModel, ImmutableHashSet<EntityKey>?> _chained = chained ?? throw new ArgumentNullException(nameof(chained));
    private readonly Func<MethodInstanceModel, bool> _keeps = keeps ?? throw new ArgumentNullException(nameof(keeps));
    // The followed fields a base type declares, found on the first base constructor call.
    private EntityKey[]? _inherited;

    public bool Read(CilInstruction instruction, MethodInstanceModel? callee, ConstructorBlockState state)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(state);
        var stack = state.Stack;
        switch (instruction.Operation)
        {
            case CilOperation.LoadArgument:
                stack.Add(((CilOperand.Index)instruction.Operand).Value == 0 ? ConstructorValue.This : ConstructorValue.Other);
                return true;
            case CilOperation.LoadLocal:
                stack.Add(state.Locals[((CilOperand.Index)instruction.Operand).Value]);
                return true;
            case CilOperation.StoreLocal:
                {
                    var local = ((CilOperand.Index)instruction.Operand).Value;
                    state.Locals[local] = stack[^1];
                    stack.RemoveAt(stack.Count - 1);
                    if (state.Locals[local] != ConstructorValue.Other) state.SpilledLocals.Add(local);
                    return true;
                }
            case CilOperation.LoadLocalAddress:
                if (state.Locals[((CilOperand.Index)instruction.Operand).Value] != ConstructorValue.Other) _escapes.Record(state);
                stack.Add(ConstructorValue.Other);
                return true;
            case CilOperation.StoreField:
                {
                    var value = stack[^1];
                    var target = stack[^2];
                    stack.RemoveRange(stack.Count - 2, 2);
                    if (value != ConstructorValue.Other) _escapes.Record(state);
                    if (target == ConstructorValue.This) _accesses.Record(CilOperands.FieldKey(instruction.Operand), isStore: true, state);
                    return true;
                }
            case CilOperation.LoadField:
                if (stack[^1] != ConstructorValue.Other) _accesses.Record(CilOperands.FieldKey(instruction.Operand), isStore: false, state);
                stack[^1] = ConstructorValue.Other;
                return true;
            case CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject when callee is not null:
                {
                    var (receiver, passesObject) = _calls.Read(instruction, callee, state);
                    if (instruction.Operation == CilOperation.Call && receiver == ConstructorValue.This &&
                        !callee.Definition.IsStatic && callee.Definition.Name == ".ctor")
                    {
                        Construct(callee, state);
                    }
                    else if (passesObject)
                    {
                        _escapes.Record(state);
                    }
                    return true;
                }
        }
        return false;
    }

    private void Construct(MethodInstanceModel callee, ConstructorBlockState state)
    {
        if (callee.Definition.DeclaringType == state.Owner)
        {
            foreach (var field in _chained(callee) ?? []) _accesses.Record(field, isStore: true, state);
            if (!_keeps(callee)) _escapes.Record(state);
            return;
        }
        _inherited ??= [.. state.Fields.Keys.Where(field => _fields.GetField(field).DeclaringType != state.Owner)];
        foreach (var field in _inherited) _accesses.Record(field, isStore: true, state);
        if (!IsObject(callee) && !_keeps(callee)) _escapes.Record(state);
    }

    private static bool IsObject(MethodInstanceModel constructor) => constructor.DeclaringType.CanonicalName == "primitive:object";
}
