// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A class constructor's own reading: an access to another type's static runs that type's class constructor first,
// which may read these statics, so it shows them; the type's own statics run nothing when accessed. A stored static is
// set; a loaded one not set yet fails. Any call runs other code first. The rest is left to the walk.
internal sealed class ClassConstructorStep(IFieldRepository fields) : IConstructorInstructionStep
{
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public bool Read(CilInstruction instruction, MethodInstanceModel? callee, ConstructorBlockReading reading)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(reading);
        switch (instruction.Operation)
        {
            case CilOperation.StoreStaticField or CilOperation.LoadStaticField or CilOperation.LoadStaticFieldAddress:
                {
                    var key = CilOperands.FieldKey(instruction.Operand);
                    if (_fields.GetField(key).DeclaringType != reading.Owner) reading.Escape();
                    if (instruction.Operation == CilOperation.StoreStaticField)
                    {
                        reading.Stack.RemoveAt(reading.Stack.Count - 1);
                        reading.Store(key);
                        return true;
                    }
                    reading.Load(key);
                    reading.Stack.Add(ConstructorValue.Other);
                    return true;
                }
            case CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject when callee is not null:
                reading.Pass(instruction, callee);
                reading.Escape();
                return true;
        }
        return false;
    }
}
