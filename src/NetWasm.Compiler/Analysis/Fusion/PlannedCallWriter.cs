// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// The plan proved that each call's object is a new one of the exact type, so a virtual call on it reaches that method and
// its null check never fails. A call on anything else keeps its check (ObjectCall.ChecksReceiver).
internal sealed class PlannedCallWriter : IPlannedCallWriter
{
    public CilMethodBody Write(CilMethodBody body, ImmutableArray<ObjectCall> calls)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions.ToBuilder();
        foreach (var call in calls)
        {
            instructions[call.Call] = instructions[call.Call] with
            {
                Operation = call.Operation,
                Operand = new CilOperand.MethodInstance(call.Method),
            };
        }
        return body with { Instructions = instructions.ToImmutable() };
    }
}
