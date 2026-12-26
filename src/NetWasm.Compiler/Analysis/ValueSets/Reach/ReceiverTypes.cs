// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

// The class types running code has made objects of, and what waits for one. A type no body makes was made some other way,
// so nothing waits for it.
internal sealed class ReceiverTypes(IReadOnlySet<CliTypeIdentity> makeable)
{
    private readonly HashSet<CliTypeIdentity> _made = [];
    private readonly Dictionary<CliTypeIdentity, List<Action>> _waiting = [];

    internal void Make(CliTypeIdentity type)
    {
        if (!_made.Add(type) || !_waiting.Remove(type, out var actions)) return;
        foreach (var action in actions) action();
    }

    internal void WhenMade(CliTypeIdentity type, Action action)
    {
        if (!makeable.Contains(type) || _made.Contains(type)) action();
        else if (_waiting.TryGetValue(type, out var actions)) actions.Add(action);
        else _waiting.Add(type, [action]);
    }
}
