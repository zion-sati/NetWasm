// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants.SpanParameters;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.SpanLengths;

// A span whose inlined constructor stored a constant length in a local that is loaded next: what a collection expression,
// a UTF-8 literal, a stackalloc and an array of a known length all become. Nothing runs between the store and the load,
// so the loaded copy has that length whatever the local held before and whatever is stored to it later.
internal sealed class AssembledSpanReader : ISpanLengthSourceReader
{
    public SpanLengthSource? Read(ImmutableArray<CilInstruction> block, int position, MethodInstanceModel? target)
    {
        if (block[position] is not { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var loaded } }) return null;
        var sequence = new InstructionSequence(block);
        var store = sequence.Previous(position);
        var length = sequence.Previous(store);
        var address = sequence.Previous(length);
        return address >= 0 &&
            block[store] is { Operation: CilOperation.StoreField, Operand: CilOperand.FieldInstance { Value: var field } } &&
            field.Definition.Name == SpanTypes.LengthField && SpanTypes.IsSpan(field.DeclaringType) &&
            block[length] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var value } } &&
            block[address] is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var written } } &&
            written == loaded
                ? new SpanLengthSource(0, value)
                : null;
    }
}
