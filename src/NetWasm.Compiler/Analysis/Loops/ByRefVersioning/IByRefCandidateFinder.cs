// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

internal interface IByRefCandidateFinder
{
    // The loops to version, a loop holding loops in place of the ones it carries.
    List<ByRefCandidate> Find(CilMethodBody body, Dictionary<int, int> indices, HashSet<int> targets);
}
