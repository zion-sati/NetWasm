// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;

// A struct a call takes by its fields from lanes (a temporary built in lanes of its own, or an argument read in
// place and forwarded whole) is on the evaluation stack with no temporary behind its slot, whose local holds
// whatever it last held. Its reference fields are in those lanes, which the call publishes where it may collect
// before its callee runs (a type initializer, say).
internal sealed class CallArgumentLaneFinder : ICallArgumentLaneFinder
{
    public int? Find(InstructionEmissionRequest request, RootSource source)
    {
        if (source is not { Kind: RootSourceKind.EvaluationStack, IsIndirect: true } ||
            request.Instruction is not
            {
                Operation: CilOperation.Call or CilOperation.CallVirtual,
                Operand: CilOperand.MethodInstance { Value: var called },
            })
        {
            return null;
        }
        var context = request.Context;
        var call = request.Instruction.Offset;
        // The arguments are the top of the stack the call finds, the receiver first.
        var position = source.Index - (request.Stack.Count - called.ArgumentCount);
        StructResultShape shape;
        var temporaryLanes = default(ImmutableArray<int>);
        var firstParameter = -1;
        if (context.ArgumentLanes.Arguments.TryGetValue((call, position), out var temporary))
        {
            shape = context.ArgumentLanes.Locals[temporary];
            temporaryLanes = context.ArgumentLaneLocals[temporary];
        }
        else if (context.ForwardedFieldArguments.TryGetValue((call, position), out var forwarded))
        {
            var inPlace = context.InPlaceFieldArguments[forwarded];
            shape = inPlace.Shape;
            firstParameter = inPlace.FirstParameter;
        }
        else
        {
            return null;
        }
        for (var lane = 0; lane < shape.Fields.Length; lane++)
        {
            if (shape.Fields[lane].Offset != source.ByteOffset) continue;
            return temporaryLanes.IsDefault ? firstParameter + lane : temporaryLanes[lane];
        }
        throw new InvalidOperationException(
            $"Argument {position} of the call at {call} is passed from lanes with no field at {source.ByteOffset}.");
    }
}
