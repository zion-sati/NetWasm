// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

internal interface IPartAccessDecider
{
    // Whether the instruction, given the address of a value of the part's type as the operand, reaches that value alone.
    bool StaysWithin(CilInstruction instruction, int operand, CliTypeIdentity part);
}
