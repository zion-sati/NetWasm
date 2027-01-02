// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Inlining.ProtectedCallees;

internal interface IProtectedCallSiteReader
{
    // What the call at the index holds on the stack below its arguments; null where a callee with exception regions
    // cannot replace the call.
    ProtectedCallSite? Read(InliningCaller caller, int call, ManagedInliningPlan plan);
}
