// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Elementwise;

internal interface IElementwiseLaneSupportDecider
{
    // Whether every operation has an exact lane-wise vector form for the kind.
    bool Decide(ElementwiseNode node, CliValueKind kind);
}
