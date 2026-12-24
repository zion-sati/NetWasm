// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface ISequenceCounterIndexReader
{
    // The index that the instructions just before and at end compute when it is the counter, or the counter and a
    // constant k (above int.MinValue) added or subtracted, all from head on: its first instruction and the offset it
    // adds. Null for any other index.
    (int Start, int Offset)? Read(InstructionSequence sequence, int end, int head, int counter);
}
