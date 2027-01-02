// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// Marks each element's index or address, so no later pass checks it, or tests the loop's bounds again to avoid that. The loop
// itself, which too few iterations for a vector go to, keeps its one entry with the counter's first value in sight.
internal sealed class RemainingIterationsEmitter(
    IVectorLoopMethodResolver methods,
    IElementIndexMarker marks,
    IValueStartFinder values) : IRemainingIterationsEmitter
{
    private readonly IVectorLoopMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IElementIndexMarker _marks = marks ?? throw new ArgumentNullException(nameof(marks));
    private readonly IValueStartFinder _values = values ?? throw new ArgumentNullException(nameof(values));

    public void Emit(ElementwiseVectorCode code, LoopRepetition loop, int readTo)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(loop);
        var instructions = loop.Instructions;
        var marks = instructions.Select((instruction, index) => instruction.Offset < readTo ? Mark(loop, index) : []).ToArray();
        var places = new Dictionary<int, int>();
        // After the branch to the test.
        var place = code.Code.Count + 1;
        for (var index = 0; index < instructions.Length; index++)
        {
            // A branch to an access finds its mark first.
            places.Add(instructions[index].Offset, place);
            place += marks[index].Length + 1;
        }
        code.Add(CilOperation.Branch, RenumberedInstructions.Local(places[instructions[loop.Test].Offset]));
        for (var index = 0; index < instructions.Length; index++)
        {
            var instruction = instructions[index];
            code.Code.AddRange(marks[index]);
            code.Code.Add(instruction with
            {
                // The copy reports its own line, not that of the jump it is put ahead of.
                SequencePointOffset = instruction.LineOffset,
                Operand = instruction.Operand is CilOperand.BranchTarget { Offset: var target } && places.TryGetValue(target, out var copied)
                    ? RenumberedInstructions.Local(copied)
                    : instruction.Operand,
            });
        }
        code.Add(CilOperation.Branch, new CilOperand.BranchTarget(instructions[^1].NextOffset));
    }

    // What goes ahead of the instruction: the body parser took it, so an array comes from a local or an argument just before its
    // index, and an address from its span's indexer.
    private ImmutableArray<CilInstruction> Mark(LoopRepetition loop, int index)
    {
        var instruction = loop.Instructions[index];
        if (instruction.Operand is not CilOperand.TypeIdentity { Value: var element }) return [];
        if (instruction.Operation == CilOperation.LoadObject)
        {
            return
            [
                new CilInstruction(0, 1, CilOperation.Call, new CilOperand.MethodInstance(_methods.Resolve(VectorLoopMethod.NonZeroAddress, element)))
                {
                    SequencePointOffset = instruction.LineOffset,
                },
            ];
        }
        var array = _values.Find(loop.Instructions, index - 1, 0)!.Value - 1;
        while (loop.Instructions[array].Operation == CilOperation.Nop) array--;
        return _marks.Mark(loop.Instructions[array], element);
    }
}
