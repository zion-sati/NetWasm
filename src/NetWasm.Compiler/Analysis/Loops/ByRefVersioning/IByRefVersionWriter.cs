// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

internal interface IByRefVersionWriter
{
    // What takes the place of the jump into a loop: the tests, the copy and the original jump.
    List<CilInstruction> Write(
        CilMethodBody body,
        ByRefCandidate candidate,
        int copyCounter,
        HashSet<int> live,
        Dictionary<int, int> indices,
        HashSet<int> targets);
}
