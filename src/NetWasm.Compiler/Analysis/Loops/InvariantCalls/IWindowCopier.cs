// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantCalls;

internal interface IWindowCopier
{
    // A window's instructions into the prefix ahead of the loop, each replaced by nothing where it was.
    void Copy(CallHoistingState state, int first, int call, List<CilInstruction> prefix);
}
