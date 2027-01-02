// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.FallingIndexes;

// The local an index starts below: the length n of `i = n - k`, k at least 1, stored just before the loop's jump to its test
// and left alone up to it; null for any other start.
internal interface IFallingIndexStartReader
{
    int? Read(MethodBranchLayout layout, int jump, int index);
}
