// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Threading;
using NetWasm.FastEdits.Edits;

namespace NetWasm.FastEdits.Checks;

/// <summary>One check after the other. Side by side they would take the cores of the next edit.</summary>
internal sealed class EveryChecker(ImmutableArray<IEditChecker> checkers) : IEditChecker
{
    public void Check(SessionState state, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(state);
        foreach (var checker in checkers) checker.Check(state, cancellationToken);
    }
}
