// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RvaSpans;

internal sealed class RvaSpanFieldReader : IRvaSpanFieldReader
{
    public string? Read(CilInstruction instruction, CilOperand.ReadOnlySpanData view)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(view);
        return instruction is { Operation: CilOperation.LoadField, Operand: CilOperand.FieldInstance { Value: var field } } &&
               field.DeclaringType.Equals(view.SpanType)
            ? field.Definition.Name
            : null;
    }
}
