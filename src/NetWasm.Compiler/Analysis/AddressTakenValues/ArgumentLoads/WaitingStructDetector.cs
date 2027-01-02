// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;

// One walk over the instructions without a graph, as most bodies have none. It forgets what it holds where it cannot tell.
internal sealed class WaitingStructDetector(ISlotDeclaredTypeReader slotTypes) : IWaitingStructDetector
{
    private readonly ISlotDeclaredTypeReader _slotTypes = slotTypes ?? throw new ArgumentNullException(nameof(slotTypes));

    public bool Detect(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // How many values are above each struct, as heights over the first one's.
        var structs = new Stack<int>();
        var height = 0;
        foreach (var instruction in body.Instructions)
        {
            if (IsStruct(body, instruction))
            {
                structs.Push(height++);
                continue;
            }
            if (structs.Count == 0) continue;
            var isCall = instruction.Operation is CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject;
            if ((isCall && instruction.Operand is CilOperand.MethodInstance { Value: var callee }
                ? callee.CallStackEffect(instruction.Operation)
                : CilStackEffects.Of(instruction) ?? CilStackEffects.OfControlTransfer(instruction)) is not { } effect)
            {
                structs.Clear();
                height = 0;
                continue;
            }
            height -= effect.Pops;
            while (structs.TryPeek(out var held) && held >= height) structs.Pop();
            if (structs.Count != 0 && (isCall || instruction.Operand is CilOperand.BranchTarget)) return true;
            height = structs.Count == 0 ? 0 : height + effect.Pushes;
        }
        return false;
    }

    private bool IsStruct(CilMethodBody body, CilInstruction instruction) =>
        instruction is { Operation: CilOperation.LoadLocal or CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var index } } &&
        _slotTypes.Read(body, (instruction.Operation == CilOperation.LoadArgument, index)) is { StackKind: CliValueKind.ValueType };
}
