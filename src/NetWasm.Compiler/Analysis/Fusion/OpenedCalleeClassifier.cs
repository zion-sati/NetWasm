// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// The object's own method that returns an object may return it: an iterator's GetEnumerator gives the iterator itself the
// first time and a copy after that. Only the caller knows that the object is new, so only there is the copy's path gone.
// A method that passes the object to such a one, as Sum does to GetEnumerator, opens too: the call shows in the caller.
internal sealed class OpenedCalleeClassifier(IObjectArgumentUseReader uses, IParameterUseSummarizer summarizer) : IOpenedCalleeClassifier
{
    private readonly IObjectArgumentUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IParameterUseSummarizer _summarizer = summarizer ?? throw new ArgumentNullException(nameof(summarizer));
    private readonly ConcurrentDictionary<(string Callee, int Argument, string Type), bool> _answers = new();

    public bool Opens(ObjectCall call, CliTypeIdentity exactType)
    {
        ArgumentNullException.ThrowIfNull(exactType);
        return Opens(call, exactType, []);
    }

    private bool Opens(ObjectCall call, CliTypeIdentity exactType, HashSet<(string, int, string)> visiting)
    {
        if (call.Argument == 0 && !call.Method.Definition.IsStatic && call.Method.Signature.ReturnType == CliValueKind.ManagedReference) return true;
        var key = (call.Method.CanonicalName, call.Argument, exactType.CanonicalName);
        if (_answers.TryGetValue(key, out var known)) return known;
        if (!visiting.Add(key)) return false;
        var uses = _uses.Read(call.Method, call.Argument, exactType);
        var opens = !uses.IsDefault && uses.All(use => use.Kind != ObjectArgumentUseKind.Passed ||
            _summarizer.Summarize(use.Call.Method, use.Call.Argument, exactType) is not null ||
            Opens(use.Call, exactType, visiting));
        visiting.Remove(key);
        _answers.TryAdd(key, opens);
        return opens;
    }
}
