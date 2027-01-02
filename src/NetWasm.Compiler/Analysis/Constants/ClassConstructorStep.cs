// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.Constants;

// A class constructor's own reading: an access to another type's static runs that type's class constructor first,
// which may read these statics, so it shows them; the type's own statics run nothing when accessed. A stored static is
// set; a loaded one not set yet fails. Another instantiation of a generic type is another type, whose fields have the same
// definitions. Any call runs other code first. The rest is left to the walk.
internal sealed class ClassConstructorStep(
    IOwnStaticFieldClassifier ownStatics,
    IConstructorFieldAccessRecorder accesses,
    IConstructorEscapeRecorder escapes,
    IConstructorCallReader calls) : IConstructorInstructionStep
{
    private readonly IOwnStaticFieldClassifier _ownStatics = ownStatics ?? throw new ArgumentNullException(nameof(ownStatics));
    private readonly IConstructorFieldAccessRecorder _accesses = accesses ?? throw new ArgumentNullException(nameof(accesses));
    private readonly IConstructorEscapeRecorder _escapes = escapes ?? throw new ArgumentNullException(nameof(escapes));
    private readonly IConstructorCallReader _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    public bool Read(CilInstruction instruction, MethodInstanceModel? callee, ConstructorBlockState state)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(state);
        switch (instruction.Operation)
        {
            case CilOperation.StoreStaticField or CilOperation.LoadStaticField or CilOperation.LoadStaticFieldAddress:
                {
                    var isStore = instruction.Operation == CilOperation.StoreStaticField;
                    if (_ownStatics.Classify(state.Constructor.Definition, state.Constructor.DeclaringType, instruction))
                    {
                        _accesses.Record(CilOperands.FieldKey(instruction.Operand), isStore, state);
                    }
                    else
                    {
                        _escapes.Record(state);
                    }
                    if (isStore) state.Stack.RemoveAt(state.Stack.Count - 1);
                    else state.Stack.Add(ConstructorValue.Other);
                    return true;
                }
            case CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject when callee is not null:
                _calls.Read(instruction, callee, state);
                _escapes.Record(state);
                return true;
        }
        return false;
    }
}
