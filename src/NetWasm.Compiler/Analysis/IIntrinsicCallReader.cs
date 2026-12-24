// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IIntrinsicCallReader
{
    // The intrinsic the instruction calls, or null for any other instruction.
    IntrinsicCall? Read(CilInstruction instruction);
}
