// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.IdempotentLoops;

internal interface IBlockWriteEffectReader
{
    // What the loop's body does, or null when it has an effect other than writing temporaries and blocks of locals, or an
    // instruction the reader does not know.
    BlockWriteEffects? Read(StackSlotProducers producers, ConstantCountedLoop loop);
}
