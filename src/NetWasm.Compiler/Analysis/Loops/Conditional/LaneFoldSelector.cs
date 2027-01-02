// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseCil;
using static NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseNodes;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal sealed class LaneFoldSelector(IElementwiseLaneSupportDecider lanes) : ILaneFoldSelector
{
    private readonly IElementwiseLaneSupportDecider _lanes = lanes ?? throw new ArgumentNullException(nameof(lanes));

    public LaneFolds? Select(
        ElementwiseBody body,
        IReadOnlyList<Fold> folds,
        IReadOnlyList<ElementwiseNode> others,
        IReadOnlyDictionary<int, MarkedAddition> additions,
        ImmutableArray<CliValueKind> locals)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(folds);
        ArgumentNullException.ThrowIfNull(others);
        ArgumentNullException.ThrowIfNull(additions);
        // Only a fold says what its marked addition really does. The body would compute any other local, a value read later or an
        // index, without the check, the factor or the sign extension. Each local has one fold.
        if (folds.Count(fold => additions.ContainsKey(fold.Local)) != additions.Count) return null;
        var values = folds.Select(static fold => fold.Value).Concat(others).Concat(body.Values.Values).ToArray();
        if (values.SelectMany(Elements).Select(static element => Lane(element.Type)).Concat(body.Copies.Values.Select(static copy => Lane(copy.Type)))
                .Distinct().ToArray() is not [var kind] ||
            kind == CliValueKind.Unknown || !values.All(value => _lanes.Decide(value, kind)))
        {
            return null;
        }
        var selected = folds.Select(fold => additions.TryGetValue(fold.Local, out var addition)
            ? new GuardedFold(fold, addition.Checked, addition.Widens, addition.Factor)
            : new GuardedFold(fold, Checked: false, Widens: false, Factor: 1)).ToList();
        return selected.All(fold => Folds(fold, kind, locals)) ? new(kind, selected) : null;
    }

    // Integer lanes fold into a local as wide as they are, or 32-bit ones by an addition of their sign extension into a long. A
    // lane that does not match folds 0, which an and does not leave as it was.
    private static bool Folds(GuardedFold guarded, CliValueKind kind, ImmutableArray<CliValueKind> locals) =>
        guarded.Fold.Operation != CilOperation.BitwiseAnd &&
        (guarded.Widens
            ? kind == CliValueKind.I4 && locals[guarded.Fold.Local] == CliValueKind.I8
            : kind is CliValueKind.I4 or CliValueKind.I8 && locals[guarded.Fold.Local] == kind);
}
