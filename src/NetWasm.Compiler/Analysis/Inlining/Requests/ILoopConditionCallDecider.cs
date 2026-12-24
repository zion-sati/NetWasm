// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Requests;

internal interface ILoopConditionCallDecider
{
    // Whether the call's result is the condition of a backward brtrue right after it, past nops: the loop goes round
    // again when the call returns true, as a foreach's MoveNext decides.
    bool ConditionsLoop(CilMethodBody body, int call);
}
