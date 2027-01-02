// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

internal interface IStructLoopBodyWriter
{
    // A loop's statements over the struct `p` at the counter `i`, with the running total `t`.
    string Write(DeterministicFuzzRandom random, StructLoopShape shape);
}
