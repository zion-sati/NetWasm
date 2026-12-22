// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IPushedValueCounter
{
    // How many values an instruction leaves on top of what it consumed; the stack heights around it then decide what it
    // consumed.
    int Count(CilInstruction instruction);
}
