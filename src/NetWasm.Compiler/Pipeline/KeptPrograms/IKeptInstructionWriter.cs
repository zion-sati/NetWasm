// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Writes an instruction and its operand, without where the instruction came from.</summary>
internal interface IKeptInstructionWriter
{
    void Write(CilInstruction instruction, KeptProgramWriter writer);
}
