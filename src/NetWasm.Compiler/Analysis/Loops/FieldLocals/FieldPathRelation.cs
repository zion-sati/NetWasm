// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

internal enum FieldPathRelation
{
    // No byte of one is a byte of the other.
    Apart,
    // The same field, reached the same way.
    Same,
    // One holds the other, or they may share bytes.
    Overlapping,
}
