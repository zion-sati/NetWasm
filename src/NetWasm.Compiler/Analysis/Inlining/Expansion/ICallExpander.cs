// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

internal interface ICallExpander
{
    // Replaces the call by its callee's body, or writes nothing and returns null when the body cannot take what the call
    // passes it.
    CallExpansion? Expand(InliningCaller caller, int call, ManagedInliningPlan plan, InliningOutput output);
}
