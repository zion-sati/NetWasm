// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers.Binary;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal sealed class Int32OperandReader : IInt32OperandReader
{
    public int Read(MethodCode code, RawCilInstruction instruction) =>
        BinaryPrimitives.ReadInt32LittleEndian(code.Bytes.AsSpan(instruction.Offset + instruction.OpCode.Size));
}
