// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal sealed class KeptInstructionWriter : IKeptInstructionWriter
{
    public void Write(CilInstruction instruction, KeptProgramWriter writer)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(writer);
        writer.Int(instruction.Offset);
        writer.Int(instruction.NextOffset);
        writer.Int((int)instruction.Operation);
        switch (instruction.Operand)
        {
            case CilOperand.None:
                writer.Int((int)KeptOperandKind.None);
                break;
            case CilOperand.Entity entity:
                writer.Int((int)KeptOperandKind.Entity);
                writer.Entity(entity.Key);
                break;
            case CilOperand.MethodInstance method:
                writer.Int((int)KeptOperandKind.Method);
                writer.Method(method.Value);
                break;
            case CilOperand.TypeIdentity type:
                writer.Int((int)KeptOperandKind.Type);
                writer.Type(type.Value);
                break;
            case CilOperand.ExactType type:
                writer.Int((int)KeptOperandKind.ExactType);
                writer.Type(type.Value);
                break;
            case CilOperand.UserString text:
                writer.Int((int)KeptOperandKind.Text);
                writer.String(text.Value);
                break;
            case CilOperand.CallSite site:
                writer.Int((int)KeptOperandKind.CallSite);
                writer.Signature(site.Signature);
                writer.Bool(site.Unmanaged);
                break;
            case CilOperand.ReadOnlySpanData span:
                writer.Int((int)KeptOperandKind.SpanData);
                writer.Field(span.Field);
                writer.Type(span.SpanType);
                writer.Type(span.ElementType);
                writer.Int(span.ElementCount);
                break;
            case CilOperand.ConstantI4 constant:
                writer.Int((int)KeptOperandKind.Int32);
                writer.Int(constant.Value);
                break;
            case CilOperand.ConstantI8 constant:
                writer.Int((int)KeptOperandKind.Int64);
                writer.Long(constant.Value);
                break;
            case CilOperand.ConstantF4 constant:
                writer.Int((int)KeptOperandKind.Float32);
                writer.Int(BitConverter.SingleToInt32Bits(constant.Value));
                break;
            case CilOperand.ConstantF8 constant:
                writer.Int((int)KeptOperandKind.Float64);
                writer.Long(BitConverter.DoubleToInt64Bits(constant.Value));
                break;
            case CilOperand.Index index:
                writer.Int((int)KeptOperandKind.Index);
                writer.Int(index.Value);
                break;
            case CilOperand.BranchTarget target:
                writer.Int((int)KeptOperandKind.Branch);
                writer.Int(target.Offset);
                break;
            case CilOperand.FieldInstance field:
                writer.Int((int)KeptOperandKind.Field);
                writer.Field(field.Value);
                break;
            case CilOperand.NeverRuns never:
                writer.Int((int)KeptOperandKind.NeverRuns);
                writer.Bool(never.RuledOut);
                writer.OptionalEntity(never.Unmade);
                break;
            case CilOperand.NumericConversion conversion:
                writer.Int((int)KeptOperandKind.Conversion);
                writer.Int(conversion.BitWidth);
                writer.Bool(conversion.DestinationUnsigned);
                writer.Bool(conversion.Checked);
                writer.Bool(conversion.SourceUnsigned);
                writer.Bool(conversion.Native);
                break;
            case CilOperand.ArrayInitializerData data:
                writer.Int((int)KeptOperandKind.ArrayData);
                writer.Field(data.Field);
                break;
            case CilOperand.VectorBytes vector:
                writer.Int((int)KeptOperandKind.Vector);
                writer.Long(vector.Low);
                writer.Long(vector.High);
                break;
            default:
                throw new InvalidOperationException($"A kept {instruction.Operation} has an operand of kind {instruction.Operand.GetType().Name}, which nothing writes.");
        }
    }
}
