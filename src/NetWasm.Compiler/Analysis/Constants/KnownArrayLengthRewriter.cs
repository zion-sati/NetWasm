// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// The length of an array made with a constant length is that constant wherever the array itself is known, in a local or as
// loaded: `new T[0]`, or a static field that holds one (IStaticArrayLengthReader), as Array.Empty<T>()'s does. An inlined
// callee's test for an empty array then folds. A length other than 0 is only read as its constant by a test against another
// constant: elsewhere, as in `i < array.Length`, the length itself tells the loop rules that the index is inside the array.
internal sealed class KnownArrayLengthRewriter(
    IControlFlowGraphBuilder graphs,
    IConstantValueFlow flow,
    IStaticArrayLengthReader staticArrays,
    IComparisonOperationDecider<long> comparisons) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IConstantValueFlow _flow = flow ?? throw new ArgumentNullException(nameof(flow));
    private readonly IStaticArrayLengthReader _staticArrays = staticArrays ?? throw new ArgumentNullException(nameof(staticArrays));
    private readonly IComparisonOperationDecider<long> _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // Only a body that reads a length and has an array of a known one pays for the flow.
        if (!body.Instructions.Any(static instruction => instruction.Operation == CilOperation.LoadArrayLength) ||
            !body.Instructions.Any(HasLength)) return body;

        var facts = _flow.Solve(_graphs.Build(body));
        var sequence = new InstructionSequence(body.Instructions);
        List<CilInstruction>[]? replacements = null;
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var instruction = body.Instructions[index];
            if (instruction.Operation != CilOperation.LoadArrayLength || !facts.TryGetValue(instruction.Offset, out var length) ||
                length.Value != 0 && !DecidesATest(sequence, index, length.Value)) continue;
            replacements ??= [.. body.Instructions.Select(static original => new List<CilInstruction> { original })];
            replacements[index] =
            [
                instruction with { Operation = CilOperation.Pop },
                instruction with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(length.Value) },
            ];
        }

        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements);
    }

    private bool DecidesATest(InstructionSequence sequence, int index, long length)
    {
        var reader = sequence.Next(index);
        if (Operation(reader) == CilOperation.ConvertInt32) reader = sequence.Next(reader);
        return Operation(reader) switch
        {
            CilOperation.BranchIfTrue or CilOperation.BranchIfFalse => true,
            CilOperation.LoadInt32 => _comparisons.Decide(Operation(sequence.Next(reader)), length, 0) is not null,
            _ => false,
        };

        // A body ends in a return, a branch or a throw, so something follows each of these.
        CilOperation Operation(int at) => sequence.Instructions[at].Operation;
    }

    private bool HasLength(CilInstruction instruction) =>
        instruction.Operation == CilOperation.NewArray ||
        instruction.Operation == CilOperation.LoadStaticField && _staticArrays.Read(CilOperands.FieldKey(instruction.Operand)) is not null;
}
