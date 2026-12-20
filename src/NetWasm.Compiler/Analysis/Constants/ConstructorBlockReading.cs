// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// What a stack value or local of a constructor is known to hold: not its object, its object, or its object on some
// edge.
internal enum ConstructorValue : byte
{
    Other,
    This,
    MaybeThis,
}

// One block of a constructor as the walk and its step read it: the fields set so far, what each stack value and local
// holds, and what the step reports (a store, a load, the object seen, a local given it). Without failures (the walk's
// first pass) nothing fails and nothing is seen; with them, a field fails where it is loaded before it is set, and
// every field not set yet fails where the object is seen and at a ret.
internal sealed class ConstructorBlockReading(
    EntityKey owner,
    IReadOnlyDictionary<EntityKey, int> fields,
    bool[] stored,
    List<ConstructorValue> stack,
    ConstructorValue[] locals,
    bool[]? failures,
    Action<int> spill)
{
    // The constructor's own type.
    internal EntityKey Owner { get; } = owner;

    // The fields the walk follows.
    internal IEnumerable<EntityKey> Fields => fields.Keys;

    // Which fields are set so far, by the walk's index.
    internal bool[] Stored { get; } = stored;

    internal List<ConstructorValue> Stack { get; } = stack;

    internal ConstructorValue[] Locals { get; } = locals;

    // Whether something else saw the object while the walk marked failures.
    internal bool Escaped { get; private set; }

    // The field, where the walk follows it, is set from here on.
    internal void Store(EntityKey field)
    {
        if (fields.TryGetValue(field, out var index)) Stored[index] = true;
    }

    // A load of the field before it is set reads what no store put there.
    internal void Load(EntityKey field)
    {
        if (failures is not null && fields.TryGetValue(field, out var index) && !Stored[index]) failures[index] = true;
    }

    // Something else may see the object, or other code runs before the statics are set: every field not set yet fails.
    internal void Escape()
    {
        if (failures is not null) Escaped = true;
        Fail();
    }

    // At a ret, every field not set yet fails.
    internal void Fail()
    {
        if (failures is null) return;
        for (var field = 0; field < Stored.Length; field++) failures[field] |= !Stored[field];
    }

    // The local takes the value on top of the stack; a local given what may be the object is one every handler may
    // find it in.
    internal void StoreLocal(int local)
    {
        Locals[local] = Stack[^1];
        Stack.RemoveAt(Stack.Count - 1);
        if (Locals[local] != ConstructorValue.Other) spill(local);
    }

    // A call's arguments leave the stack and its result, if it has one, joins it: its receiver (Other where it has no
    // arguments) and whether any argument may be the object.
    internal (ConstructorValue Receiver, bool PassesObject) Pass(CilInstruction instruction, MethodInstanceModel callee)
    {
        var arguments = callee.Signature.ParameterTypes.Length +
            (callee.Definition.IsStatic || instruction.Operation == CilOperation.NewObject ? 0 : 1);
        var receiver = arguments > 0 ? Stack[^arguments] : ConstructorValue.Other;
        var passesObject = Stack.Skip(Stack.Count - arguments).Any(static held => held != ConstructorValue.Other);
        Stack.RemoveRange(Stack.Count - arguments, arguments);
        if (instruction.Operation == CilOperation.NewObject || callee.Signature.ReturnType != CliValueKind.Void)
        {
            Stack.Add(ConstructorValue.Other);
        }
        return (receiver, passesObject);
    }
}
