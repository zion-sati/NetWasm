// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Whether a structured sequence routes any of its transfers through a dispatcher's program counter.
// An exception region is not searched: the reducible structurer takes no method or range that holds one.
internal static class StructuredDispatcherDrafts
{
    // A loop, not a query: this recurses once per nesting level (a dispatcher nests one per exit), and the
    // browser compiler runs on the engine's stack, which a query's extra frames per level run out of.
    public static bool Contains(StructuredSequenceDraft sequence)
    {
        foreach (var region in sequence.Regions)
        {
            var routes = region switch
            {
                StructuredDispatcherDraft => true,
                StructuredSequenceDraft nested => Contains(nested),
                StructuredLabeledBlockDraft labeled => Contains(labeled.Body),
                StructuredLabeledLoopDraft labeled => Contains(labeled.Body),
                StructuredIfDraft conditional => Contains(conditional.WhenTrue) || Contains(conditional.WhenFalse),
                StructuredLoopDraft loop =>
                    Contains(loop.Body) || Contains(loop.ContinueBody) || Contains(loop.ExitBody),
                StructuredPostTestLoopDraft loop =>
                    Contains(loop.Body) || Contains(loop.ContinueBody) || Contains(loop.ExitBody),
                _ => false,
            };
            if (routes)
            {
                return true;
            }
        }

        return false;
    }
}
