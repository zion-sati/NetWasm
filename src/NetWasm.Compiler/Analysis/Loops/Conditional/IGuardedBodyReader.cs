// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal interface IGuardedBodyReader
{
    // The loop's body as at most one condition over its elements; null when it is anything else, or could throw or store.
    GuardedBody? Read(ElementwiseLoopHeader loop, ImmutableArray<CliValueKind> locals);
}
