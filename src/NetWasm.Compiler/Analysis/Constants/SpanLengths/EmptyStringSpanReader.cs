// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants.SpanParameters;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.SpanLengths;

// "" converted to ReadOnlySpan<char>, where the conversion is not inlined.
internal sealed class EmptyStringSpanReader : ISpanLengthSourceReader
{
    public SpanLengthSource? Read(ImmutableArray<CilInstruction> block, int position, MethodInstanceModel? target)
    {
        if (block[position].Operation != CilOperation.Call || target is not { Definition.Name: "op_Implicit" } ||
            !SpanTypes.IsSpan(target.DeclaringType)) return null;
        var literal = new InstructionSequence(block).Previous(position);
        return literal >= 0 &&
            block[literal] is { Operation: CilOperation.LoadString, Operand: CilOperand.UserString { Value: "" } }
                ? new SpanLengthSource(1, 0)
                : null;
    }
}
