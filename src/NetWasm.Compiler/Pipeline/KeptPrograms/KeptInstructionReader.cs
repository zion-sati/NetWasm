// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal sealed class KeptInstructionReader : IKeptInstructionReader
{
    public CilInstruction Read(KeptProgramReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return new(reader.Int(), reader.Int(), (CilOperation)reader.Int(), (KeptOperandKind)reader.Int() switch
        {
            KeptOperandKind.None => new CilOperand.None(),
            KeptOperandKind.Entity => new CilOperand.Entity(reader.Entity()),
            KeptOperandKind.Method => new CilOperand.MethodInstance(reader.Method()),
            KeptOperandKind.Type => new CilOperand.TypeIdentity(reader.Type()),
            KeptOperandKind.ExactType => new CilOperand.ExactType(reader.Type()),
            KeptOperandKind.Text => new CilOperand.UserString(reader.String()),
            KeptOperandKind.CallSite => new CilOperand.CallSite(reader.Signature(), reader.Bool()),
            KeptOperandKind.SpanData => new CilOperand.ReadOnlySpanData(reader.Field(), reader.Type(), reader.Type(), reader.Int()),
            KeptOperandKind.Int32 => new CilOperand.ConstantI4(reader.Int()),
            KeptOperandKind.Int64 => new CilOperand.ConstantI8(reader.Long()),
            KeptOperandKind.Float32 => new CilOperand.ConstantF4(BitConverter.Int32BitsToSingle(reader.Int())),
            KeptOperandKind.Float64 => new CilOperand.ConstantF8(BitConverter.Int64BitsToDouble(reader.Long())),
            KeptOperandKind.Index => new CilOperand.Index(reader.Int()),
            KeptOperandKind.Branch => new CilOperand.BranchTarget(reader.Int()),
            KeptOperandKind.Field => new CilOperand.FieldInstance(reader.Field()),
            KeptOperandKind.NeverRuns => new CilOperand.NeverRuns { RuledOut = reader.Bool(), Unmade = reader.OptionalEntity() },
            KeptOperandKind.Conversion => new CilOperand.NumericConversion(reader.Int(), reader.Bool(), reader.Bool(), reader.Bool(), reader.Bool()),
            KeptOperandKind.ArrayData => new CilOperand.ArrayInitializerData(reader.Field()),
            KeptOperandKind.Vector => new CilOperand.VectorBytes(reader.Long(), reader.Long()),
            var kind => throw new InvalidDataException($"A kept instruction has an unknown operand kind {kind}."),
        });
    }
}
