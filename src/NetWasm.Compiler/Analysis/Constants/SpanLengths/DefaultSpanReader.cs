// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants.SpanParameters;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.SpanLengths;

// default(ReadOnlySpan<T>), as Roslyn writes it: a local initialized to default and loaded.
internal sealed class DefaultSpanReader : ISpanLengthSourceReader
{
    public SpanLengthSource? Read(ImmutableArray<CilInstruction> block, int position, MethodInstanceModel? target)
    {
        if (block[position] is not { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var loaded } }) return null;
        var sequence = new InstructionSequence(block);
        var initialize = sequence.Previous(position);
        var address = sequence.Previous(initialize);
        return address >= 0 &&
            block[initialize] is { Operation: CilOperation.InitializeObject, Operand: CilOperand.TypeIdentity { Value: var type } } &&
            SpanTypes.IsSpan(type) &&
            block[address] is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var initialized } } &&
            initialized == loaded
                ? new SpanLengthSource(0, 0)
                : null;
    }
}
