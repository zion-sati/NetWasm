// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal sealed class OrderedChainNestingPolicy : IOrderedChainNestingPolicy
{
    // The longest else-if chain, in links, whose ordering comparisons may each hold the arm where they hold: each
    // nests what follows it in the chain a level, so longer chains stay flat behind the negation, as deep nesting
    // costs Binaryen and engines more than the negations do.
    internal const int MaximumChainLinks = 8;

    public bool Nests(int links) => links <= MaximumChainLinks;
}
