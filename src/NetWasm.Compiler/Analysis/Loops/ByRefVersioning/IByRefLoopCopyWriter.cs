// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

internal interface IByRefLoopCopyWriter
{
    // Writes the copy of the loop, its reads marked, and its ways out to the exits that read the counter.
    void Write(
        List<CilInstruction> list,
        CilMethodBody body,
        ByRefCandidate candidate,
        int copyCounter,
        HashSet<int> live,
        Dictionary<int, int> indices);
}
