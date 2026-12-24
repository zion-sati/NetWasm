// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

namespace NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;

internal sealed class ForwardedCallFinder(IStructConventionCallClassifier calls, ILanePreservationClassifier preservation)
    : IForwardedCallFinder
{
    private readonly IStructConventionCallClassifier _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly ILanePreservationClassifier _preservation = preservation ?? throw new ArgumentNullException(nameof(preservation));

    public ForwardedCall? Find(ImmutableArray<CilInstruction> instructions, int index)
    {
        var above = 0;
        for (var next = index + 1; next < instructions.Length; next++)
        {
            var instruction = instructions[next];
            if (instruction.Operation is CilOperation.Call or CilOperation.CallVirtual)
            {
                if (instruction.Operand is not CilOperand.MethodInstance { Value: var called } ||
                    !_calls.CallsBody(called))
                {
                    return null;
                }
                var pops = called.ArgumentCount;
                if (pops <= above)
                {
                    return null;
                }
                // The struct fills a parameter of its own type, so one passed by its fields as this argument is: never
                // the receiver, which takes an address.
                return new ForwardedCall(instruction.Offset, pops - 1 - above);
            }
            if (!_preservation.Preserves(instruction.Operation) || CilStackEffects.Of(instruction) is not { } effect ||
                effect.Pops > above)
            {
                return null;
            }
            above += effect.Pushes - effect.Pops;
        }
        return null;
    }
}
