// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// A method's exception groups by nesting: every group, the top-level ones in try order, each group's children in try order,
// and where each group that is not top-level nests.
internal sealed record ExceptionGroupTree(
    IReadOnlyList<ExceptionGroupSource> Groups,
    IReadOnlyList<ExceptionGroupSource> TopLevel,
    IReadOnlyDictionary<ExceptionGroupSource, ExceptionGroupSource[]> Children,
    IReadOnlyDictionary<ExceptionGroupSource, ExceptionGroupPlacement> Placements);
