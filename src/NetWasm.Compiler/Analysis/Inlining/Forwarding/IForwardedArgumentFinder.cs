// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Forwarding;

internal interface IForwardedArgumentFinder
{
    // The callee's arguments the inlined body reads from the caller's local or argument instead of a spilled copy, by the
    // load that pushed each. A bound receiver is not one of them; `instance` is the local a constructed value is built in.
    ImmutableDictionary<int, CilInstruction> Find(
        InliningCaller caller, int call, ManagedInliningPlan plan, bool isReceiverBound, int? instance);
}
