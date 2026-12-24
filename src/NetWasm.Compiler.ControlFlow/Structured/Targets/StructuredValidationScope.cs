// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structured.Targets;

// What a region's code sees: the exception group whose code it is, how many loops and dispatchers enclose it, and
// the labels it may branch to.
internal sealed record StructuredValidationScope(
    StructuredExceptionGroupId? ActiveGroup,
    int LoopDepth,
    int DispatcherDepth,
    ImmutableHashSet<StructuredBlockId> Labels);
