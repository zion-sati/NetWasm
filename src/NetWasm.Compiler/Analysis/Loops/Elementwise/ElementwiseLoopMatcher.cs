// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Elementwise;

internal sealed class ElementwiseLoopMatcher(
    IElementwiseLoopHeaderReader headers,
    IElementwiseBodyParser parser,
    IElementwiseLaneSelector lanes) : IElementwiseLoopMatcher
{
    private readonly IElementwiseLoopHeaderReader _headers = headers ?? throw new ArgumentNullException(nameof(headers));
    private readonly IElementwiseBodyParser _parser = parser ?? throw new ArgumentNullException(nameof(parser));
    private readonly IElementwiseLaneSelector _lanes = lanes ?? throw new ArgumentNullException(nameof(lanes));

    public ElementwiseLoop? Match(ImmutableArray<CilInstruction> instructions, int jump, int condition, ImmutableArray<CliValueKind> locals)
    {
        // A loop that only folds elements as they are is the reduction rewriter's,
        // which folds narrower elements and minimums and maximums too.
        if (_headers.Read(instructions, jump, condition) is not var (counter, body, end, written) ||
            _parser.Parse(body, counter, written) is not ElementwiseBody(var stores, var folds, var aliases, var copies,
                var checks, var values) parsed ||
            stores.Count + folds.Count == 0 ||
            stores.Count == 0 && folds.All(static fold => fold.Value is Element))
        {
            return null;
        }
        return _lanes.Select(parsed, locals) is { } kind
            ? new ElementwiseLoop(counter, end, stores, folds, aliases, copies, kind, checks, values)
            : null;
    }
}
