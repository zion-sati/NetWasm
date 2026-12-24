// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.IdempotentLoops;

internal interface IRepeatedReadDecider
{
    // Whether every iteration reads what the first did: each local the loop's body reads is one it never writes or wrote
    // earlier in the same iteration.
    bool ReadsTheSame(CilMethodBody body, ConstantCountedLoop loop);
}
