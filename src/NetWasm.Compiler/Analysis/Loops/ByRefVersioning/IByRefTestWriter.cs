// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

internal interface IByRefTestWriter
{
    // Writes the tests of the loop's reads and of those it carries, their failures taken together into one branch.
    void Write(List<CilInstruction> list, CilMethodBody body, ByRefCandidate candidate, CilOperand failure);
}
