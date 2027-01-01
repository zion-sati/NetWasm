// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// One closure build's type switch fold: the comparisons the program makes with typeof(X), the methods they are in, the
// types whose Type object it cannot make, whose comparisons it folds, the types it can make, whose comparisons stay,
// whether a table scan keeps every type, and the bodies it folded; and the folded and kept types by name.
internal readonly record struct TypeSwitchFoldRound(
    int Round,
    int Sites,
    int Methods,
    int Folded,
    int Kept,
    bool Scans,
    int Rewritten)
{
    public ImmutableArray<string> FoldedTypes { get; init; } = [];

    public ImmutableArray<string> KeptTypes { get; init; } = [];

    // The bodies with comparisons that stay, without those it folded.
    public ImmutableArray<ManagedMethodBody> Compared { get; init; } = [];
}

internal interface ITypeSwitchFoldObserver
{
    void Observe(TypeSwitchFoldRound round);
}
