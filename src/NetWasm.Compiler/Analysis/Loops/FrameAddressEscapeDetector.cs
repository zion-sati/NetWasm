// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IFrameAddressEscapeDetector
{
    // Whether an address of an argument or a local is used other than to read through it, or, for a local's address, to
    // clear or write the local or a field of it.
    bool Detects(ValidatedControlFlowGraph validated);
}

// Follows each address of an argument or a local (ldarga, ldloca) to the instructions that take it on every path
// (StackValueOrigins), through its copies (dup) and the addresses of its fields (ldflda), as a struct's field access
// and a struct local's construction leave them (ldarga, dup, ldfld; ldloca, initobj; ldloca, ldflda, stfld), with
// whatever an inlined value puts between an address and its store, branches and joins among them. Such an address
// escapes when anything else takes it: a call, a store of it to a local, an argument or a field, a return; or when it
// meets another value at a join, past which its uses are not followed. A write through an argument's address escapes as
// well: the argument would change in place, which no store to it shows. Each address and each value made of it is
// followed once, and the origins are found only for a body that takes an address.
internal sealed class FrameAddressEscapeDetector(IStackValueOriginAnalysis origins, IFrameAddressUseClassifier uses) :
    IFrameAddressEscapeDetector
{
    private readonly IStackValueOriginAnalysis _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly IFrameAddressUseClassifier _uses = uses ?? throw new ArgumentNullException(nameof(uses));

    public bool Detects(ValidatedControlFlowGraph validated)
    {
        ArgumentNullException.ThrowIfNull(validated);
        var instructions = validated.Graph.MethodBody.Instructions;
        StackValueOrigins? origins = null;
        for (var index = 0; index < instructions.Length; index++)
        {
            var operation = instructions[index].Operation;
            if (operation is not (CilOperation.LoadArgumentAddress or CilOperation.LoadLocalAddress)) continue;
            origins ??= _origins.Analyze(validated);
            if (Escapes(instructions, origins, index, operation == CilOperation.LoadLocalAddress)) return true;
        }
        return false;
    }

    // Whether the address the instruction pushes, of a local or else of an argument, escapes.
    private bool Escapes(ImmutableArray<CilInstruction> instructions, StackValueOrigins origins, int address, bool local)
    {
        var pending = new Stack<int>();
        pending.Push(address);
        while (pending.TryPop(out var value))
        {
            if (origins.ConsumersOf(value) is not { } consumers) return true;
            foreach (var consumer in consumers)
            {
                switch (_uses.Classify(instructions[consumer], IsTargetOnly(origins, consumer, value) ? 2 : 1))
                {
                    case FrameAddressUse.Derives:
                        pending.Push(consumer);
                        break;
                    case FrameAddressUse.Reads or FrameAddressUse.Drops:
                        break;
                    case FrameAddressUse.Writes when local:
                        break;
                    default:
                        return true;
                }
            }
        }
        return false;
    }

    // Whether the value, which the consumer takes, is not the one on top of its stack (a store's target, not the value it
    // stores).
    private static bool IsTargetOnly(StackValueOrigins origins, int consumer, int value) =>
        origins.Producers[consumer].Length > 1 && origins.Producer(consumer, origins.Producers[consumer].Length - 1) != value;
}
