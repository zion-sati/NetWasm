// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

internal interface IContinuationBodyVerifier
{
    // Whether each running continuation can be laid out up to the join, with the code from there on once after the group.
    bool Verify(ExceptionGroupInputs inputs, ExceptionGroupSource group, RunningContinuations running, int join);
}
