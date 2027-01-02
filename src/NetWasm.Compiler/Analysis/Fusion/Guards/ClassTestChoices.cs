// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Guards;

// The calls that a test of their receiver's class would help, and those of them that get it. The method analysis records the
// calls on every worker; the reduction chooses between closure builds (ClassTestProgramReducer), and the rounds of the next
// one read its choices. A call is chosen once: one whose test did not pay stays a call.
internal sealed class ClassTestChoices : IMembership<(string Method, long CallSite)>
{
    private readonly ConcurrentDictionary<(string Method, long CallSite), bool> _calls = new();

    // Notes a call of the method that a test of its receiver's class would help, by the call's key (CilInstruction.CallSite).
    internal void Record(string method, long callSite)
    {
        ArgumentNullException.ThrowIfNull(method);
        _calls.TryAdd((method, callSite), false);
    }

    // Allows a recorded call its test; false where the call was not recorded, or already has its choice.
    internal bool Choose(string method, long callSite)
    {
        ArgumentNullException.ThrowIfNull(method);
        return _calls.TryUpdate((method, callSite), true, false);
    }

    // Whether the call has its choice.
    public bool Contains((string Method, long CallSite) call) => _calls.TryGetValue(call, out var chosen) && chosen;
}
