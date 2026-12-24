// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Loops.InvariantCalls;

internal interface ICallWindowFinder
{
    // The first instruction of the call's arguments, when they are computed from scratch by constants, unwritten
    // locals and arguments, arithmetic that cannot throw and other pure calls; null otherwise.
    int? Find(CallHoistingState state, int start, int call, int count, HashSet<(bool Argument, int Index)> written, Dictionary<int, int?> windows);
}
