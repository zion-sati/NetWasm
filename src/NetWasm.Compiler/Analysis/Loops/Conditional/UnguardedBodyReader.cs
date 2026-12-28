// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// A body without a condition, whose every iteration matches. One without a checked addition is ElementwiseLoopVectorizer's or
// ReductionLoopRewriter's.
internal sealed class UnguardedBodyReader(IAdditionMarker additions, IElementwiseBodyParser parser, IUncertainReadFinder reads, ILaneFoldSelector lanes) : IGuardedBodyReader
{
    private readonly IAdditionMarker _additions = additions ?? throw new ArgumentNullException(nameof(additions));
    private readonly IElementwiseBodyParser _parser = parser ?? throw new ArgumentNullException(nameof(parser));
    private readonly IUncertainReadFinder _reads = reads ?? throw new ArgumentNullException(nameof(reads));
    private readonly ILaneFoldSelector _lanes = lanes ?? throw new ArgumentNullException(nameof(lanes));

    public GuardedBody? Read(ElementwiseLoopHeader loop, ImmutableArray<CliValueKind> locals)
    {
        ArgumentNullException.ThrowIfNull(loop);
        var marked = _additions.Mark(loop.Body.AsSpan());
        return marked.Additions.Values.Any(static addition => addition.Checked) &&
            _parser.Parse([.. marked.Statements], loop.Counter, loop.Written) is { Stores.Count: 0 } parsed &&
            _lanes.Select(parsed, parsed.Folds, [], marked.Additions, locals) is var (kind, folds)
            ? new GuardedBody(null, folds, parsed.Copies, parsed.Aliases, parsed.Checks, kind, loop.Body[^1].NextOffset, parsed.Values)
            {
                // An overflow leaves before the iterations behind it.
                Uncertain = _reads.Find(parsed.Folds.Select(static fold => fold.Value).Concat(parsed.Copies.Values).Concat(parsed.Values.Values), [], true),
            }
            : null;
    }
}
