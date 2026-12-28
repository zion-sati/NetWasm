// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// The reading of a method that creates objects itself, for one walk. A creation (MethodInstanceModel.CreatesOnly) gives the
// object, with none of its type's fields set. An object made before it, by the same newobj or another, that a stack slot
// or a local still holds is seen there, so its fields not set yet fail, and from then on it only may be the object: a
// store through it sets nothing. A ret shows the object it returns; one that returns something else leaves the object to
// nobody, as a pop does. The method's own arguments are other objects. Everything else reads as in a constructor.
internal sealed class CreatedObjectStep(
    IConstructorInstructionStep constructor,
    IBaseConstructedFieldReader constructed,
    IConstructorEscapeRecorder escapes) : IConstructorInstructionStep
{
    private readonly IConstructorInstructionStep _constructor = constructor ?? throw new ArgumentNullException(nameof(constructor));
    private readonly IBaseConstructedFieldReader _constructed = constructed ?? throw new ArgumentNullException(nameof(constructed));
    private readonly IConstructorEscapeRecorder _escapes = escapes ?? throw new ArgumentNullException(nameof(escapes));

    public bool Read(CilInstruction instruction, MethodInstanceModel? callee, ConstructorBlockState state)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(state);
        switch (instruction.Operation)
        {
            case CilOperation.LoadArgument:
                state.Stack.Add(ConstructorValue.Other);
                return true;
            case CilOperation.NewObject when callee is { CreatesOnly: true }:
                Create(callee, state);
                return true;
            case CilOperation.Pop:
                state.Stack.RemoveAt(state.Stack.Count - 1);
                return true;
            case CilOperation.Return:
                if (state.Stack is [.., not ConstructorValue.Other]) _escapes.Record(state);
                return true;
            default:
                return _constructor.Read(instruction, callee, state);
        }
    }

    private void Create(MethodInstanceModel creation, ConstructorBlockState state)
    {
        if (state.Stack.Concat(state.Locals).Any(static held => held != ConstructorValue.Other)) _escapes.Record(state);
        for (var slot = 0; slot < state.Stack.Count; slot++) state.Stack[slot] = Older(state.Stack[slot]);
        for (var local = 0; local < state.Locals.Length; local++) state.Locals[local] = Older(state.Locals[local]);
        foreach (var field in _constructed.Read(creation, state.Fields.Keys)) state.Stored[state.Fields[field]] = false;
        state.Stack.Add(ConstructorValue.This);
    }

    private static ConstructorValue Older(ConstructorValue held) => held == ConstructorValue.This ? ConstructorValue.MaybeThis : held;
}
