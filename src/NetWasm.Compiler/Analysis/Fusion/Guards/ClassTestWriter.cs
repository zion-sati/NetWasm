// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Guards;

// `receiver.GetType() == typeof(C) ? C's own method : the call as it was`. The receiver is read once, into a local, and a
// null one throws where the call would have. An object of a class that extends C is not of type C, so it takes the call.
internal sealed class ClassTestWriter : IClassTestWriter
{
    public CilMethodBody Write(CilMethodBody body, DeclaredClassCall call)
    {
        ArgumentNullException.ThrowIfNull(body);
        var made = body.Instructions[call.Index];
        var receiver = new CilOperand.Index(body.Locals.Length);
        var other = RenumberedInstructions.Local(10);
        var end = RenumberedInstructions.Local(12);
        List<CilInstruction> tested =
        [
            Written(CilOperation.StoreLocal, receiver),
            Written(CilOperation.LoadLocal, receiver),
            Written(CilOperation.GetObjectType),
            Written(CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(call.Class)),
            Written(CilOperation.MaterializeType),
            Written(CilOperation.CompareEqual),
            Written(CilOperation.BranchIfFalse, other),
            Written(CilOperation.LoadLocal, receiver),
            Written(CilOperation.Call, new CilOperand.MethodInstance(call.Own)),
            Written(CilOperation.Branch, end),
            Written(CilOperation.LoadLocal, receiver),
            made,
            Written(CilOperation.Nop),
        ];
        List<CilInstruction>[] replacements = [.. body.Instructions.Select((instruction, index) => index == call.Index ? tested : [instruction])];
        return RenumberedInstructions.Splice(body, replacements) with
        {
            Locals = body.Locals.Add(call.Class.StackKind),
            LocalSignatureTypes = body.LocalSignatureTypes.Add(call.Class),
            // The test holds two values where the call may have taken the receiver alone.
            MaxStack = body.MaxStack + 1,
        };

        CilInstruction Written(CilOperation operation, CilOperand? operand = null) =>
            made with { Operation = operation, Operand = operand ?? new CilOperand.None() };
    }
}
