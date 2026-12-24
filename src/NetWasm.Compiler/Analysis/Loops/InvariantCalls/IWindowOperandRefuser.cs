// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Loops.InvariantCalls;

internal interface IWindowOperandRefuser
{
    // A read of a local or argument the loop writes, or a division that may throw.
    bool Refuses(CallHoistingState state, int index, HashSet<(bool Argument, int Index)> written);
}
