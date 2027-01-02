// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

internal sealed class ComparedCodeLedger(ITypeSwitchFoldObserver inner) : ITypeSwitchFoldObserver, IComparedCodeLedger
{
    private readonly ITypeSwitchFoldObserver _inner = inner ?? throw new ArgumentNullException(nameof(inner));

    public ImmutableArray<ManagedMethodBody> Bodies { get; private set; } = [];

    public void Observe(TypeSwitchFoldRound round)
    {
        Bodies = round.Compared;
        _inner.Observe(round);
    }
}
