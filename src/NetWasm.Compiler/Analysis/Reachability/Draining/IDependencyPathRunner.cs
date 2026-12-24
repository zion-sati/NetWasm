// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.Draining;

internal interface IDependencyPathRunner
{
    // Runs one step for a method with the method's dependency path current.
    void Run<TState>(ReachabilitySession session, MethodInstanceModel method, TState state, Action<ReachabilitySession, TState> step);
}
