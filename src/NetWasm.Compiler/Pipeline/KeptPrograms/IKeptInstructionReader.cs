// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Reads what the instruction writer wrote.</summary>
internal interface IKeptInstructionReader
{
    CilInstruction Read(KeptProgramReader reader);
}
