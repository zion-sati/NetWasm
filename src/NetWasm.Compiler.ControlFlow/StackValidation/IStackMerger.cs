// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// The stack a join takes from two that meet there, or null when they may not meet.
internal interface IStackMerger
{
    ImmutableArray<CliValueKind>? Merge(ImmutableArray<CliValueKind> existing, ImmutableArray<CliValueKind> incoming);
}
