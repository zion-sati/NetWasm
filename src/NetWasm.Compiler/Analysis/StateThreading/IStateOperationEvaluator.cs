// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal interface IStateOperationEvaluator
{
    // What an operation makes of two int32s, or null for one that is not computed. A comparison, or a branch on one, makes
    // 1 when it holds and 0 when not.
    int? Evaluate(CilOperation operation, int left, int right);
}
