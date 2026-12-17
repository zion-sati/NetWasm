// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal interface INormalLeaveTargetFinder
{
    // From the group's nested groups, every one of them: the group's own code and each of theirs is read.
    int[] Find(ControlFlowStructuringState state, IEnumerable<CilExceptionRegion> regions, IReadOnlyCollection<ExceptionGroupSource> excluded, IReadOnlyCollection<ExceptionGroupSource> handlerExcluded);

    // From the group's children, each with the targets already found for it: only the group's own code is read.
    int[] Find(ControlFlowStructuringState state, IEnumerable<CilExceptionRegion> regions, IReadOnlyCollection<NestedLeaveTargets> children);
}

// A group's child, whether it lies in one of the group's handlers (else in its try), and the child's own targets.
internal sealed record NestedLeaveTargets(ExceptionGroupSource Group, bool InHandler, int[] Targets);
