// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// The calls the one-method rewrite renamed (OneMethodCallProgramReducer), by caller and offset: each call's site, the
// declaration the first build saw it name and the method it names now. A rename keeps the call's offset, so the
// receiver flow's later builds match a method's calls to the first build's through them
// (ClosureReceiverFlow.SiteAdmissions): a renamed call is the first build's call at its offset, and keeps that call's
// admission.
internal sealed class RenamedCalls
{
    private readonly Dictionary<string, Dictionary<int, RenamedCall>> _callers = new(StringComparer.Ordinal);

    // The first rename of a call stands: a call is renamed to the one method its receivers run, which a later round
    // names already.
    internal void Record(string caller, int offset, RenamedCall call)
    {
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(call);
        if (!_callers.TryGetValue(caller, out var calls)) _callers.Add(caller, calls = []);
        calls.TryAdd(offset, call);
    }

    // A flow that runs again sees each call under the name it has by then, so no rename before it is one it must know of.
    internal void Forget() => _callers.Clear();

    // The caller's renamed calls by offset, or null where it has none.
    internal IReadOnlyDictionary<int, RenamedCall>? Of(string caller) => _callers.GetValueOrDefault(caller);

    // Every renamed call, for the receiver flow's later builds to admit what reached each at the slot use it names now.
    internal IEnumerable<RenamedCall> All => _callers.Values.SelectMany(static calls => calls.Values);
}

internal sealed record RenamedCall(string Site, string Declaration, string Method);
