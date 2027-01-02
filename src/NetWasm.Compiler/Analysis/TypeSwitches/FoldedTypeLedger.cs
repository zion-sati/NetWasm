// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

internal sealed class FoldedTypeLedger(ITypeSwitchFoldObserver inner) : ITypeSwitchFoldObserver, IFoldedTypeLedger
{
    private readonly ITypeSwitchFoldObserver _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly HashSet<string> _types = new(StringComparer.Ordinal);

    public IReadOnlyCollection<string> Types => _types;

    public void Observe(TypeSwitchFoldRound round)
    {
        _types.UnionWith(round.FoldedTypes);
        _inner.Observe(round);
    }
}
