// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Reachability.Draining;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Draining;

// Runs every step at once, recording the methods it ran them for.
internal sealed class Paths : IDependencyPathRunner
{
    public System.Collections.Generic.List<MethodInstanceModel> Methods { get; } = [];

    public void Run<TState>(ReachabilitySession session, MethodInstanceModel method, TState state, Action<ReachabilitySession, TState> step)
    {
        Methods.Add(method);
        step(session, state);
    }
}
