// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// Each answer depends only on the callee, the argument, the type and the compile's metadata, so it is kept for the compile.
// A callee that reaches itself, or one that does, is refused: its calls would never all be inlined, whoever calls it, so
// that refusal is kept as well. So is one that passes the object to a method that may return it: what the callee does with
// that result is not followed.
internal sealed class ParameterUseSummarizer(IObjectArgumentUseReader uses) : IParameterUseSummarizer
{
    private readonly IObjectArgumentUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly ConcurrentDictionary<(string Callee, int Argument, string Type), ParameterUseSummary?> _answers = new();

    public ParameterUseSummary? Summarize(MethodInstanceModel callee, int argument, CliTypeIdentity exactType)
    {
        ArgumentNullException.ThrowIfNull(callee);
        ArgumentNullException.ThrowIfNull(exactType);
        return Summarize(callee, argument, exactType, []);
    }

    private ParameterUseSummary? Summarize(
        MethodInstanceModel callee, int argument, CliTypeIdentity exactType, HashSet<(string, int, string)> visiting)
    {
        var key = (callee.CanonicalName, argument, exactType.CanonicalName);
        if (_answers.TryGetValue(key, out var known)) return known;
        if (!visiting.Add(key)) return null;
        var uses = _uses.Read(callee, argument, exactType);
        var summary = uses.IsDefault || !uses.All(use => use.Kind != ObjectArgumentUseKind.Passed ||
            Summarize(use.Call.Method, use.Call.Argument, exactType, visiting) is { Returns: false })
            ? null
            : new ParameterUseSummary(
                uses.Any(static use => use.Kind == ObjectArgumentUseKind.Returned),
                [.. uses.Where(static use => use.Kind == ObjectArgumentUseKind.Passed).Select(static use => use.Call)]);
        visiting.Remove(key);
        _answers.TryAdd(key, summary);
        return summary;
    }
}
