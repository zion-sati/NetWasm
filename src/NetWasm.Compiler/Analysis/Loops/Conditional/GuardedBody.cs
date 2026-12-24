// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// A loop body with one condition: the comparison that holds in the iterations that match; the folds those make, none when the
// first match leaves the loop; the copies of elements, the copies of the counter times one number plus another, and the span
// index checks every iteration makes; and the elements' lane kind. All that is of the instructions ahead of the offset ReadTo:
// those a first match leaves the loop by are the loop's own affair, and nothing is known of what they read.
internal sealed record GuardedBody(
    LaneComparison Condition,
    List<GuardedFold> Folds,
    Dictionary<int, Element> Copies,
    Dictionary<int, Linear> Aliases,
    List<Check> Checks,
    CliValueKind Kind,
    int ReadTo);
