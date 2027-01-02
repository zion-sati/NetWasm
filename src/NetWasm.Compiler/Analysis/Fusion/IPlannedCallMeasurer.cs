// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IPlannedCallMeasurer
{
    // The instructions that inlining the call into the method brings there, with those of every call its callee passes the
    // object on to; null where the inliner keeps one of them a call, or they are more than the limit.
    // The chain is the call's own (CilInstruction.InlinedFrom).
    int? Measure(MethodInstanceModel method, ObjectCall call, InlineChain? chain, CliTypeIdentity exactType, int limit);
}
