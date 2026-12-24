// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.IdempotentLoops;

internal interface IRepeatedWriteDecider
{
    // Whether every iteration's block writes leave what the first's did: they write only value type locals whose blocks the
    // loop's body neither reads nor stores, and the body takes no address for anything else.
    bool WritesTheSame(CilMethodBody body, ConstantCountedLoop loop, BlockWriteEffects effects);
}
