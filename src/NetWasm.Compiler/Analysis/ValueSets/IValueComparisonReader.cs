// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets;

internal interface IValueComparisonReader
{
    // What a comparison, or a conditional branch, says of a value it compares to the constant (a branch on one value
    // compares it to zero): the values that pass it, or take the branch, and those that do not. Null for another
    // instruction.
    ValueTest? Read(CilOperation operation, int constant, bool constantIsFirst = false);
}
