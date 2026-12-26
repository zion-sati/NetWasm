// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Selects the instructions of a method that mean something to the whole program, which are kept without its body.</summary>
internal interface IKeptInstructionSelector
{
    bool Selects(CilInstruction instruction);
}
